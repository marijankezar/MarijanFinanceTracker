using System;
using System.IO;
using System.Windows;
using MarijanFinanceTracker.Services;
using MarijanFinanceTracker.ViewModels;
using MarijanFinanceTracker.Views;
using Microsoft.Win32;

namespace MarijanFinanceTracker;

public partial class MainWindow : Window
{
    private readonly MainViewModel _vm;
    private readonly IDataService _dataService;

    public MainWindow()
    {
        InitializeComponent();

        _dataService = new JsonDataService();
        _vm = new MainViewModel(_dataService);
        DataContext = _vm;

        // Datum in der Untertitelzeile
        DatumSubtitle.Text = DateTime.Now.ToString("dddd, dd. MMMM yyyy",
            new System.Globalization.CultureInfo("de-AT"));

        // ViewModels an die Views übergeben
        AusgabenView.SetViewModel(_vm.AusgabenVM);
        EinnahmenView.SetViewModel(_vm.EinnahmenVM);

        // Events verdrahten
        _vm.ThemeGeaendert += isDark => App.WechsleTheme(isDark);

        _vm.KategorienDialogAngefordert += () =>
        {
            var dialog = new KategorienDialog(_dataService) { Owner = this };
            if (dialog.ShowDialog() == true)
            {
                _vm.AusgabenVM.Laden();
                _vm.EinnahmenVM.Laden();
            }
        };

        _vm.ExportCsvAngefordert += typ => ExportiereCsv(typ);

        // Bilanz-Anzeige aktualisieren
        _vm.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(MainViewModel.AktuelleJahresbilanz))
                AktualisiereBilanzAnzeige();
        };

        // Theme beim Start anwenden
        if (_vm.IsDarkMode)
            App.WechsleTheme(true);

        AktualisiereBilanzAnzeige();
    }

    private void AktualisiereBilanzAnzeige()
    {
        var b = _vm.AktuelleJahresbilanz;
        if (b == null) return;
        JahresEinnahmenText.Text = $"{b.GesamtEinnahmen:F2} €";
        JahresAusgabenText.Text = $"{b.GesamtAusgaben:F2} €";
        JahresSaldoText.Text = b.SaldoFormatiert;
        JahresSaldoText.Foreground = b.IsPositiv
            ? (System.Windows.Media.SolidColorBrush)Application.Current.Resources["PositivBrush"]
            : (System.Windows.Media.SolidColorBrush)Application.Current.Resources["NegativBrush"];
    }

    private void ExportiereCsv(string typ)
    {
        var dialog = new SaveFileDialog
        {
            Title = $"{typ} als CSV exportieren",
            FileName = $"{typ}_{DateTime.Now:yyyy-MM-dd}.csv",
            Filter = "CSV-Dateien (*.csv)|*.csv"
        };

        if (dialog.ShowDialog() == true)
        {
            var eintraege = typ == "ausgaben"
                ? _dataService.LadeAusgaben()
                : _dataService.LadeEinnahmen();
            ExportService.ExportiereCsv(eintraege, dialog.FileName);
            MessageBox.Show($"Export erfolgreich:\n{dialog.FileName}",
                "Export", MessageBoxButton.OK, MessageBoxImage.Information);
        }
    }
}
