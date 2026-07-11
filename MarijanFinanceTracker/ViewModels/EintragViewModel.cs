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
    private string _suchtext = string.Empty;
    private string _gesamtBetragText = "0,00 €";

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
        }
    }

    public string Suchtext
    {
        get => _suchtext;
        set
        {
            SetProperty(ref _suchtext, value);
            FilterEintraege();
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
    public ICommand ExportierenCommand { get; }

    // Events für die View, um Dialoge zu öffnen
    public event Action<Eintrag?, EintragTyp, List<string>>? EintragDialogAngefordert;
    public event Action<List<Eintrag>>? ExportAngefordert;

    private List<Eintrag> _alleEintraege = [];

    public EintragViewModel(IDataService dataService, EintragTyp typ)
    {
        _dataService = dataService;
        _typ = typ;

        HinzufuegenCommand = new RelayCommand(_ => EintragHinzufuegen());
        BearbeitenCommand = new RelayCommand(_ => EintragBearbeiten(),
            _ => AusgewaehlterEintrag != null);
        LoeschenCommand = new RelayCommand(_ => EintragLoeschen(),
            _ => AusgewaehlterEintrag != null);
        ExportierenCommand = new RelayCommand(_ =>
            ExportAngefordert?.Invoke(_alleEintraege));

        Laden();
    }

    public void Laden()
    {
        var settings = _dataService.LadeSettings();
        Kategorien = settings.Kategorien;

        _alleEintraege = _typ == EintragTyp.Ausgabe
            ? _dataService.LadeAusgaben()
            : _dataService.LadeEinnahmen();

        AktualisiereListe();
    }

    public void EintragSpeichern(Eintrag eintrag)
    {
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
        AktualisiereListe();
    }

    private void EintragHinzufuegen() =>
        EintragDialogAngefordert?.Invoke(null, _typ, Kategorien);

    private void EintragBearbeiten()
    {
        if (AusgewaehlterEintrag != null)
            EintragDialogAngefordert?.Invoke(AusgewaehlterEintrag, _typ, Kategorien);
    }

    private void EintragLoeschen()
    {
        if (AusgewaehlterEintrag == null) return;
        _alleEintraege.Remove(AusgewaehlterEintrag);
        Speichern();
        AktualisiereListe();
    }

    private void Speichern()
    {
        if (_typ == EintragTyp.Ausgabe)
            _dataService.SpeichereAusgaben(_alleEintraege);
        else
            _dataService.SpeichereEinnahmen(_alleEintraege);
    }

    private void FilterEintraege()
    {
        if (string.IsNullOrWhiteSpace(Suchtext))
            AktualisiereListe();
        else
        {
            var gefiltert = _alleEintraege
                .Where(e => e.Bezeichnung.Contains(Suchtext, StringComparison.OrdinalIgnoreCase)
                         || e.Kategorie.Contains(Suchtext, StringComparison.OrdinalIgnoreCase))
                .ToList();
            Eintraege = new ObservableCollection<Eintrag>(gefiltert);
        }
        BerechneGesamt();
    }

    private void AktualisiereListe()
    {
        var sortiert = _alleEintraege.OrderByDescending(e => e.Datum).ToList();
        Eintraege = new ObservableCollection<Eintrag>(sortiert);
        BerechneGesamt();
    }

    private void BerechneGesamt()
    {
        decimal gesamt = Eintraege.Sum(e => e.Betrag);
        GesamtBetragText = $"{gesamt:F2} €";
    }
}
