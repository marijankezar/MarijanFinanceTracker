using System;
using System.ComponentModel;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Windows.Input;
using MarijanFinanceTracker.Models;

namespace MarijanFinanceTracker.Helpers;

// Eine aus der CSV/Excel eingelesene, im Import-Dialog noch bearbeitbare Zeile,
// bevor sie als Eintrag übernommen wird
public class ImportZeile : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    // Wird von der Rechtschreibprüfung (nur beim Excel-Import) gesetzt: erlaubt,
    // den Vorschlag direkt im Grid zu übernehmen, ohne die Bezeichnung manuell abzutippen
    public ImportZeile()
    {
        UebernehmeVorschlagCommand = new RelayCommand(_ =>
        {
            if (string.IsNullOrEmpty(BezeichnungVorschlag)) return;
            Bezeichnung = BezeichnungVorschlag;
            IstBezeichnungVerdaechtig = false;
        });
    }

    private bool _istAusgewaehlt;
    private DateTime _datum;
    private string _bezeichnung = string.Empty;
    private string _betragText = "0,00";
    private EintragTyp _typ;
    private string _kategorie = string.Empty;
    private bool _istBezeichnungVerdaechtig;
    private string? _bezeichnungVorschlag;

    public bool IstAusgewaehlt
    {
        get => _istAusgewaehlt;
        set => SetProperty(ref _istAusgewaehlt, value);
    }

    public DateTime Datum
    {
        get => _datum;
        set => SetProperty(ref _datum, value);
    }

    // Getrennte Datum/Uhrzeit-Texte fürs Grid, damit sie einzeln editierbar sind
    public string DatumText
    {
        get => Datum.ToString("dd.MM.yyyy");
        set
        {
            if (DateTime.TryParseExact(value, "dd.MM.yyyy", CultureInfo.GetCultureInfo("de-DE"),
                DateTimeStyles.None, out var neuesDatum))
            {
                Datum = neuesDatum.Date + Datum.TimeOfDay;
                OnPropertyChanged(nameof(DatumText));
            }
            else
            {
                OnPropertyChanged(nameof(DatumText));
            }
        }
    }

    public string UhrzeitText
    {
        get => Datum.ToString("HH:mm");
        set
        {
            if (TimeSpan.TryParseExact(value, "hh\\:mm", CultureInfo.InvariantCulture, out var uhrzeit))
            {
                Datum = Datum.Date + uhrzeit;
                OnPropertyChanged(nameof(UhrzeitText));
            }
            else
            {
                OnPropertyChanged(nameof(UhrzeitText));
            }
        }
    }

    public string Bezeichnung
    {
        get => _bezeichnung;
        set => SetProperty(ref _bezeichnung, value);
    }

    // Freitext wie im restlichen Formular auch (Komma oder Punkt erlaubt);
    // bei ungültiger Eingabe bleibt der zuletzt gültige Wert erhalten
    public string BetragText
    {
        get => _betragText;
        set
        {
            if (decimal.TryParse(value.Replace(",", "."), NumberStyles.Any,
                CultureInfo.InvariantCulture, out decimal betrag) && betrag >= 0)
            {
                SetProperty(ref _betragText, value);
                Betrag = betrag;
            }
            else
            {
                OnPropertyChanged(nameof(BetragText));
            }
        }
    }

    public decimal Betrag { get; private set; }

    public EintragTyp Typ
    {
        get => _typ;
        set => SetProperty(ref _typ, value);
    }

    public string Kategorie
    {
        get => _kategorie;
        set => SetProperty(ref _kategorie, value);
    }

    // Herkunftsangaben aus der CSV, rein informativ im Dialog
    public string PartnerIban { get; set; } = string.Empty;
    public string ZahlungsreferenzOderTyp { get; set; } = string.Empty;

    // Herkunftsangaben aus dem Excel-Import (Spalte E bzw. C), rein informativ
    // im Dialog - werden nicht in Eintrag/DB übernommen (siehe ExcelImportService)
    public string Zahlungsart { get; set; } = string.Empty;
    public string ZusatzInfo { get; set; } = string.Empty;

    public bool IstDuplikat { get; set; }

    // Wird beim Excel-Import gesetzt, wenn Kategorie-ID/-Name aus der Datei zu
    // keiner vorhandenen Kategorie passen (siehe ExcelImportService); der CSV-
    // Import setzt dies nie
    public bool IstUngueltig { get; set; }
    public string UngueltigGrund { get; set; } = string.Empty;

    // Wird nur gesetzt, wenn der Nutzer die Rechtschreibprüfung im Import-Dialog
    // explizit anstößt (RechtschreibpruefungStarten_Click); vorher/beim CSV-Import
    // bleiben diese Felder immer false/null. Beide Properties sind reaktiv, damit
    // bereits sichtbare Tabellenzeilen (Button/Markierung) sich sofort aktualisieren,
    // auch wenn die Prüfung erst nachträglich läuft.
    public bool IstBezeichnungVerdaechtig
    {
        get => _istBezeichnungVerdaechtig;
        set => SetProperty(ref _istBezeichnungVerdaechtig, value);
    }

    public string? BezeichnungVorschlag
    {
        get => _bezeichnungVorschlag;
        set => SetProperty(ref _bezeichnungVorschlag, value);
    }

    public ICommand UebernehmeVorschlagCommand { get; }

    public void SetzeBetrag(decimal betrag)
    {
        Betrag = betrag;
        _betragText = betrag.ToString("F2", CultureInfo.GetCultureInfo("de-DE"));
        OnPropertyChanged(nameof(BetragText));
    }

    public Eintrag ZuEintrag() => new()
    {
        Datum = Datum,
        Bezeichnung = Bezeichnung.Trim(),
        Betrag = Betrag,
        Kategorie = Kategorie,
        Typ = Typ
    };

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));

    private bool SetProperty<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (Equals(field, value)) return false;
        field = value;
        OnPropertyChanged(propertyName);
        return true;
    }
}
