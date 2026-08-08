using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows.Input;
using System.Windows.Media;
using LiveChartsCore;
using LiveChartsCore.SkiaSharpView;
using LiveChartsCore.SkiaSharpView.Painting;
using MarijanFinanceTracker.Helpers;
using MarijanFinanceTracker.Models;
using MarijanFinanceTracker.Services;
using SkiaSharp;

namespace MarijanFinanceTracker.ViewModels;

public class MainViewModel : BaseViewModel
{
    private readonly IDataService _dataService;
    private bool _isDarkMode;
    private string _statusText = "Bereit";
    private Bilanz? _aktuelleJahresbilanz;
    private ObservableCollection<ISeries> _kategorieVerteilung = [];
    private ObservableCollection<KategorieAnteil> _kategorieAnteile = [];
    private bool _hatKategorieDaten;

    public EintragViewModel AusgabenVM { get; }
    public EintragViewModel EinnahmenVM { get; }

    public bool IsDarkMode
    {
        get => _isDarkMode;
        set
        {
            SetProperty(ref _isDarkMode, value);
            ThemeWechseln(value);
        }
    }

    public string StatusText
    {
        get => _statusText;
        set => SetProperty(ref _statusText, value);
    }

    public Bilanz? AktuelleJahresbilanz
    {
        get => _aktuelleJahresbilanz;
        set => SetProperty(ref _aktuelleJahresbilanz, value);
    }

    // Kategorien-Kreisdiagramm in der Sidebar: Ausgaben des aktuellen Monats
    public ObservableCollection<ISeries> KategorieVerteilung
    {
        get => _kategorieVerteilung;
        set => SetProperty(ref _kategorieVerteilung, value);
    }

    public ObservableCollection<KategorieAnteil> KategorieAnteile
    {
        get => _kategorieAnteile;
        set => SetProperty(ref _kategorieAnteile, value);
    }

    public bool HatKategorieDaten
    {
        get => _hatKategorieDaten;
        set => SetProperty(ref _hatKategorieDaten, value);
    }

    public ICommand BackupCommand { get; }
    public ICommand BilanzBerechnenCommand { get; }
    public ICommand ImportCommand { get; }
    public ICommand ImportExcelCommand { get; }

    public event Action<bool>? ThemeGeaendert;
    public event Action<string>? ExportCsvAngefordert;
    public event Action? ImportAngefordert;
    public event Action? ImportExcelAngefordert;
    public event Action<string>? BackupErstellt;

    public MainViewModel(IDataService dataService)
    {
        _dataService = dataService;

        AusgabenVM = new EintragViewModel(dataService, EintragTyp.Ausgabe);
        EinnahmenVM = new EintragViewModel(dataService, EintragTyp.Einnahme);

        AusgabenVM.ExportAngefordert += eintraege =>
            ExportCsvAngefordert?.Invoke("ausgaben");
        EinnahmenVM.ExportAngefordert += eintraege =>
            ExportCsvAngefordert?.Invoke("einnahmen");

        AusgabenVM.EintraegeGeaendert += AktualisiereKategorieVerteilung;
        AusgabenVM.EintraegeGeaendert += BerechneBilanz;
        EinnahmenVM.EintraegeGeaendert += BerechneBilanz;

        BackupCommand = new RelayCommand(_ => ErstelleBackup());
        BilanzBerechnenCommand = new RelayCommand(_ => BerechneBilanz());
        ImportCommand = new RelayCommand(_ => ImportAngefordert?.Invoke());
        ImportExcelCommand = new RelayCommand(_ => ImportExcelAngefordert?.Invoke());

        var settings = dataService.LadeSettings();
        _isDarkMode = settings.Theme == "Dark";

        BerechneBilanz();
        AktualisiereKategorieVerteilung();
    }

    private void ThemeWechseln(bool isDark)
    {
        var settings = _dataService.LadeSettings();
        settings.Theme = isDark ? "Dark" : "Light";
        _dataService.SpeichereSettings(settings);
        ThemeGeaendert?.Invoke(isDark);
    }

    private void ErstelleBackup()
    {
        string pfad = _dataService.ErstelleBackup();
        StatusText = $"Backup erstellt: {DateTime.Now:dd.MM.yyyy HH:mm}";
        BackupErstellt?.Invoke(pfad);
    }

    private void BerechneBilanz()
    {
        int jahr = DateTime.Now.Year;
        var ausgaben = _dataService.LadeAusgaben();
        var einnahmen = _dataService.LadeEinnahmen();
        AktuelleJahresbilanz = ExportService.BerechneJahresbilanz(ausgaben, einnahmen, jahr);
    }

    public List<Bilanz> LadeMonatsbilanzen(int jahr)
    {
        var ausgaben = _dataService.LadeAusgaben();
        var einnahmen = _dataService.LadeEinnahmen();
        return ExportService.BerechneMonatsbilanzen(ausgaben, einnahmen, jahr);
    }

    // Gruppiert die Ausgaben des aktuellen Monats nach Kategorie-Hauptgruppe für
    // das Kreisdiagramm in der Sidebar (Farben konsistent mit dem Rest der App)
    private void AktualisiereKategorieVerteilung()
    {
        var heute = DateTime.Now;
        var monatsVon = new DateTime(heute.Year, heute.Month, 1);
        var monatsBis = monatsVon.AddMonths(1).AddDays(-1);

        var ausgaben = _dataService.LadeAusgaben()
            .Where(e => e.Datum.Date >= monatsVon && e.Datum.Date <= monatsBis)
            .ToList();

        var gruppenFarben = KategorieHelper.GruppenFarben(ausgaben.Select(e => e.Kategorie));

        var gruppiert = ausgaben
            .GroupBy(e => e.Kategorie)
            .Select(g => new
            {
                Name = KategorieHelper.AnzeigeName(g.Key),
                Betrag = g.Sum(e => e.Betrag),
                FarbHex = KategorieHelper.Farbe(g.Key, gruppenFarben)
            })
            .OrderByDescending(x => x.Betrag)
            .ToList();

        KategorieVerteilung = new ObservableCollection<ISeries>(gruppiert.Select(g =>
            new PieSeries<decimal>
            {
                Values = [g.Betrag],
                Name = g.Name,
                Fill = new SolidColorPaint(SKColor.Parse(g.FarbHex))
            }));

        KategorieAnteile = new ObservableCollection<KategorieAnteil>(gruppiert.Select(g =>
            new KategorieAnteil
            {
                Name = g.Name,
                Betrag = g.Betrag,
                Farbe = new SolidColorBrush((Color)ColorConverter.ConvertFromString(g.FarbHex))
            }));

        HatKategorieDaten = gruppiert.Count > 0;
    }
}
