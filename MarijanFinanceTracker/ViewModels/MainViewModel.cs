using System;
using System.Collections.Generic;
using System.Windows.Input;
using MarijanFinanceTracker.Helpers;
using MarijanFinanceTracker.Models;
using MarijanFinanceTracker.Services;

namespace MarijanFinanceTracker.ViewModels;

public class MainViewModel : BaseViewModel
{
    private readonly IDataService _dataService;
    private bool _isDarkMode;
    private string _statusText = "Bereit";
    private Bilanz? _aktuelleJahresbilanz;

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

    public ICommand BackupCommand { get; }
    public ICommand BilanzBerechnenCommand { get; }
    public ICommand KategorienVerwaltenCommand { get; }

    public event Action<bool>? ThemeGeaendert;
    public event Action? KategorienDialogAngefordert;
    public event Action<string>? ExportCsvAngefordert;

    public MainViewModel(IDataService dataService)
    {
        _dataService = dataService;

        AusgabenVM = new EintragViewModel(dataService, EintragTyp.Ausgabe);
        EinnahmenVM = new EintragViewModel(dataService, EintragTyp.Einnahme);

        AusgabenVM.ExportAngefordert += eintraege =>
            ExportCsvAngefordert?.Invoke("ausgaben");
        EinnahmenVM.ExportAngefordert += eintraege =>
            ExportCsvAngefordert?.Invoke("einnahmen");

        BackupCommand = new RelayCommand(_ => ErstelleBackup());
        BilanzBerechnenCommand = new RelayCommand(_ => BerechneBilanz());
        KategorienVerwaltenCommand = new RelayCommand(_ =>
            KategorienDialogAngefordert?.Invoke());

        var settings = dataService.LadeSettings();
        _isDarkMode = settings.Theme == "Dark";

        BerechneBilanz();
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
        _dataService.ErstelleBackup();
        StatusText = $"Backup erstellt: {DateTime.Now:dd.MM.yyyy HH:mm}";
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
}
