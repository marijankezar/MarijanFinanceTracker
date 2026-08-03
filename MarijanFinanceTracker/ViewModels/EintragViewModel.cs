using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows.Input;
using MarijanFinanceTracker.Helpers;
using MarijanFinanceTracker.Models;
using MarijanFinanceTracker.Services;

namespace MarijanFinanceTracker.ViewModels;

public class EintragViewModel : BaseViewModel
{
    private readonly IDataService _dataService;
    private readonly EintragTyp _typ;

    private ObservableCollection<Eintrag> _eintraege = [];
    private Eintrag? _ausgewaehlterEintrag;
    private int _anzahlAusgewaehlt;
    private string _suchtext = string.Empty;
    private string _bezeichnungFilter = string.Empty;
    private string _gesamtBetragText = "0,00 €";
    private DateTime? _datumVon;
    private DateTime? _datumBis;

    public ObservableCollection<Eintrag> Eintraege
    {
        get => _eintraege;
        set => SetProperty(ref _eintraege, value);
    }

    public Eintrag? AusgewaehlterEintrag
    {
        get => _ausgewaehlterEintrag;
        set
        {
            SetProperty(ref _ausgewaehlterEintrag, value);
            ((RelayCommand)BearbeitenCommand).RaiseCanExecuteChanged();
            ((RelayCommand)LoeschenCommand).RaiseCanExecuteChanged();
            ((RelayCommand)DuplizierenCommand).RaiseCanExecuteChanged();
        }
    }

    // Wird von der View bei Mehrfachauswahl (Strg/Umschalt+Klick) aktualisiert;
    // Bearbeiten/Löschen/Duplizieren sind nur bei genau einer markierten Zeile erlaubt
    public void AktualisiereAuswahlAnzahl(int anzahl)
    {
        _anzahlAusgewaehlt = anzahl;
        ((RelayCommand)BearbeitenCommand).RaiseCanExecuteChanged();
        ((RelayCommand)LoeschenCommand).RaiseCanExecuteChanged();
        ((RelayCommand)DuplizierenCommand).RaiseCanExecuteChanged();
    }

    public string Suchtext
    {
        get => _suchtext;
        set
        {
            SetProperty(ref _suchtext, value);
            AktualisiereAnsicht();
        }
    }

    // Eigenständiger Filter, der ausschließlich die Bezeichnung durchsucht (ab 1 Zeichen, live)
    public string BezeichnungFilter
    {
        get => _bezeichnungFilter;
        set
        {
            SetProperty(ref _bezeichnungFilter, value);
            AktualisiereAnsicht();
        }
    }

    public DateTime? DatumVon
    {
        get => _datumVon;
        set
        {
            SetProperty(ref _datumVon, value);
            AktualisiereAnsicht();
        }
    }

    public DateTime? DatumBis
    {
        get => _datumBis;
        set
        {
            SetProperty(ref _datumBis, value);
            AktualisiereAnsicht();
        }
    }

    public string GesamtBetragText
    {
        get => _gesamtBetragText;
        set => SetProperty(ref _gesamtBetragText, value);
    }

    public List<string> Kategorien { get; private set; } = [];

    public ICommand HinzufuegenCommand { get; }
    public ICommand BearbeitenCommand { get; }
    public ICommand LoeschenCommand { get; }
    public ICommand DuplizierenCommand { get; }
    public ICommand ExportierenCommand { get; }
    public ICommand UndoCommand { get; }
    public ICommand RedoCommand { get; }
    public ICommand AktuellerMonatCommand { get; }
    public ICommand AlleAnzeigenCommand { get; }

    // Events für die View, um Dialoge zu öffnen
    public event Action<Eintrag?, EintragTyp, List<string>, List<Eintrag>>? EintragDialogAngefordert;
    public event Action<List<Eintrag>>? ExportAngefordert;
    public event Action<Eintrag, string, Action>? LoeschenBestaetigungAngefordert;

    // Feuert nach jedem Speichern (Hinzufügen/Bearbeiten/Löschen/Duplizieren/Undo/Redo),
    // damit z.B. die Sidebar-Auswertung in MainViewModel neu berechnet werden kann
    public event Action? EintraegeGeaendert;

    private List<Eintrag> _alleEintraege = [];
    private readonly Stack<List<Eintrag>> _undoStack = new();
    private readonly Stack<List<Eintrag>> _redoStack = new();
    private const int MaxUndoSchritte = 20;

    public EintragViewModel(IDataService dataService, EintragTyp typ)
    {
        _dataService = dataService;
        _typ = typ;

        HinzufuegenCommand = new RelayCommand(_ => EintragHinzufuegen());
        BearbeitenCommand = new RelayCommand(_ => EintragBearbeiten(),
            _ => AusgewaehlterEintrag != null && _anzahlAusgewaehlt <= 1);
        LoeschenCommand = new RelayCommand(_ => EintragLoeschen(),
            _ => AusgewaehlterEintrag != null && _anzahlAusgewaehlt <= 1);
        DuplizierenCommand = new RelayCommand(_ => EintragDuplizieren(),
            _ => AusgewaehlterEintrag != null && _anzahlAusgewaehlt <= 1);
        ExportierenCommand = new RelayCommand(_ =>
            ExportAngefordert?.Invoke(_alleEintraege));
        UndoCommand = new RelayCommand(_ => Undo(), _ => _undoStack.Count > 0);
        RedoCommand = new RelayCommand(_ => Redo(), _ => _redoStack.Count > 0);
        AktuellerMonatCommand = new RelayCommand(_ => SetzeAktuellenMonat());
        AlleAnzeigenCommand = new RelayCommand(_ =>
        {
            _datumVon = null;
            _datumBis = null;
            OnPropertyChanged(nameof(DatumVon));
            OnPropertyChanged(nameof(DatumBis));
            AktualisiereAnsicht();
        });

        // Standardmäßig ist immer der aktuelle Monat sichtbar; ältere Einträge
        // lassen sich über die Von/Bis-Datumsfelder einblenden
        var heute = DateTime.Now;
        _datumVon = new DateTime(heute.Year, heute.Month, 1);
        _datumBis = _datumVon.Value.AddMonths(1).AddDays(-1);

        Laden();
    }

    private void SetzeAktuellenMonat()
    {
        var heute = DateTime.Now;
        _datumVon = new DateTime(heute.Year, heute.Month, 1);
        _datumBis = _datumVon.Value.AddMonths(1).AddDays(-1);
        OnPropertyChanged(nameof(DatumVon));
        OnPropertyChanged(nameof(DatumBis));
        AktualisiereAnsicht();
    }

    public void Laden()
    {
        var settings = _dataService.LadeSettings();
        Kategorien = settings.Kategorien;

        _alleEintraege = _typ == EintragTyp.Ausgabe
            ? _dataService.LadeAusgaben()
            : _dataService.LadeEinnahmen();

        AktualisiereAnsicht();
    }

    public void EintragSpeichern(Eintrag eintrag)
    {
        SpeichereUndoSnapshot();

        eintrag.Typ = _typ;
        var bestehend = _alleEintraege.Find(e => e.Id == eintrag.Id);
        if (bestehend == null)
            _alleEintraege.Add(eintrag);
        else
        {
            int idx = _alleEintraege.IndexOf(bestehend);
            _alleEintraege[idx] = eintrag;
        }
        Speichern();
        AktualisiereAnsicht();
    }

    // Fügt mehrere Einträge (z.B. aus einem CSV-Import) als einen einzigen
    // Undo-Schritt hinzu, statt für jede Zeile einzeln
    public void ImportEintraege(List<Eintrag> neueEintraege)
    {
        if (neueEintraege.Count == 0) return;

        SpeichereUndoSnapshot();

        foreach (var eintrag in neueEintraege)
        {
            eintrag.Typ = _typ;
            _alleEintraege.Add(eintrag);
        }

        Speichern();
        AktualisiereAnsicht();
    }

    private void EintragHinzufuegen() =>
        EintragDialogAngefordert?.Invoke(null, _typ, Kategorien, _alleEintraege);

    private void EintragBearbeiten()
    {
        if (AusgewaehlterEintrag != null)
            EintragDialogAngefordert?.Invoke(AusgewaehlterEintrag, _typ, Kategorien, _alleEintraege);
    }

    // Legt eine Kopie des ausgewählten Eintrags mit neuer Id an (gleiches Datum/Betrag/
    // Kategorie), damit man sie danach z.B. per Doppelklick individuell anpassen kann
    private void EintragDuplizieren()
    {
        if (AusgewaehlterEintrag == null) return;

        SpeichereUndoSnapshot();

        var kopie = new Eintrag
        {
            Datum = AusgewaehlterEintrag.Datum,
            Bezeichnung = AusgewaehlterEintrag.Bezeichnung,
            Betrag = AusgewaehlterEintrag.Betrag,
            Kategorie = AusgewaehlterEintrag.Kategorie,
            Typ = _typ
        };

        _alleEintraege.Add(kopie);
        Speichern();
        AktualisiereAnsicht();
        AusgewaehlterEintrag = Eintraege.FirstOrDefault(e => e.Id == kopie.Id);
    }

    private void EintragLoeschen()
    {
        if (AusgewaehlterEintrag == null) return;

        var zuLoeschen = AusgewaehlterEintrag;
        var settings = _dataService.LadeSettings();

        LoeschenBestaetigungAngefordert?.Invoke(zuLoeschen, settings.LoeschPasswortHash, () =>
        {
            SpeichereUndoSnapshot();
            _alleEintraege.Remove(zuLoeschen);
            Speichern();
            AktualisiereAnsicht();
        });
    }

    private void SpeichereUndoSnapshot()
    {
        _undoStack.Push(_alleEintraege.Select(KopiereEintrag).ToList());
        BegrenzeStack(_undoStack);

        // Eine neue Änderung verwirft die Redo-Historie (Standardverhalten wie in anderen Programmen)
        _redoStack.Clear();
        AktualisiereUndoRedoStatus();
    }

    private void Undo()
    {
        if (_undoStack.Count == 0) return;

        _redoStack.Push(_alleEintraege.Select(KopiereEintrag).ToList());
        BegrenzeStack(_redoStack);

        _alleEintraege = _undoStack.Pop();
        Speichern();
        AktualisiereAnsicht();
        AktualisiereUndoRedoStatus();
    }

    private void Redo()
    {
        if (_redoStack.Count == 0) return;

        _undoStack.Push(_alleEintraege.Select(KopiereEintrag).ToList());
        BegrenzeStack(_undoStack);

        _alleEintraege = _redoStack.Pop();
        Speichern();
        AktualisiereAnsicht();
        AktualisiereUndoRedoStatus();
    }

    private static void BegrenzeStack(Stack<List<Eintrag>> stack)
    {
        if (stack.Count <= MaxUndoSchritte) return;

        var behalten = stack.Take(MaxUndoSchritte).Reverse().ToList();
        stack.Clear();
        foreach (var snapshot in behalten)
            stack.Push(snapshot);
    }

    private void AktualisiereUndoRedoStatus()
    {
        ((RelayCommand)UndoCommand).RaiseCanExecuteChanged();
        ((RelayCommand)RedoCommand).RaiseCanExecuteChanged();
    }

    private static Eintrag KopiereEintrag(Eintrag e) => new()
    {
        Id = e.Id,
        Datum = e.Datum,
        Bezeichnung = e.Bezeichnung,
        Betrag = e.Betrag,
        Kategorie = e.Kategorie,
        Typ = e.Typ
    };

    private void Speichern()
    {
        if (_typ == EintragTyp.Ausgabe)
            _dataService.SpeichereAusgaben(_alleEintraege);
        else
            _dataService.SpeichereEinnahmen(_alleEintraege);

        EintraegeGeaendert?.Invoke();
    }

    // Vereint Text- und Zeitraum-Filter (Von/Bis) und aktualisiert die angezeigte Liste
    private void AktualisiereAnsicht()
    {
        IEnumerable<Eintrag> gefiltert = _alleEintraege;

        if (DatumVon != null)
            gefiltert = gefiltert.Where(e => e.Datum.Date >= DatumVon.Value.Date);
        if (DatumBis != null)
            gefiltert = gefiltert.Where(e => e.Datum.Date <= DatumBis.Value.Date);
        if (!string.IsNullOrWhiteSpace(Suchtext))
            gefiltert = gefiltert.Where(e => e.Bezeichnung.Contains(Suchtext, StringComparison.OrdinalIgnoreCase)
                                           || e.Kategorie.Contains(Suchtext, StringComparison.OrdinalIgnoreCase));
        if (!string.IsNullOrWhiteSpace(BezeichnungFilter))
            gefiltert = gefiltert.Where(e => e.Bezeichnung.Contains(BezeichnungFilter, StringComparison.OrdinalIgnoreCase));

        var sortiert = gefiltert.OrderByDescending(e => e.Datum).ToList();
        Eintraege = new ObservableCollection<Eintrag>(sortiert);
        BerechneGesamt();
    }

    private void BerechneGesamt()
    {
        decimal gesamt = Eintraege.Sum(e => e.Betrag);
        GesamtBetragText = $"{gesamt:F2} €";
    }
}
