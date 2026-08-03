using System;
using System.IO;
using System.Linq;
using System.Windows;
using MarijanFinanceTracker.Models;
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

        _dataService = new SqliteDataService();
        _vm = new MainViewModel(_dataService);
        DataContext = _vm;

        // Datum in der Untertitelzeile
        DatumSubtitle.Text = DateTime.Now.ToString("dddd, dd. MMMM yyyy",
            new System.Globalization.CultureInfo("de-AT"));

        // ViewModels an die Views übergeben
        AusgabenView.SetViewModel(_vm.AusgabenVM);
        EinnahmenView.SetViewModel(_vm.EinnahmenVM);
        EinstellungenViewControl.Initialisieren(_dataService, () =>
        {
            _vm.AusgabenVM.Laden();
            _vm.EinnahmenVM.Laden();
        });

        // Events verdrahten
        _vm.ThemeGeaendert += isDark => App.WechsleTheme(isDark);

        _vm.ExportCsvAngefordert += typ => ExportiereCsv(typ);
        _vm.ImportAngefordert += ImportiereCsv;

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

    private void ImportiereCsv()
    {
        var dialog = new OpenFileDialog
        {
            Title = "Kontoauszug (CSV) importieren",
            Filter = "CSV-Dateien (*.csv)|*.csv|Alle Dateien (*.*)|*.*"
        };

        if (dialog.ShowDialog() != true) return;

        var settings = _dataService.LadeSettings();
        var bekannteEintraege = _dataService.LadeAusgaben()
            .Concat(_dataService.LadeEinnahmen())
            .ToList();

        CsvImportErgebnis gelesen;
        try
        {
            gelesen = CsvImportService.LeseCsv(dialog.FileName, bekannteEintraege, settings.Kategorien);
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Die Datei konnte nicht gelesen werden:\n{ex.Message}",
                "Import fehlgeschlagen", MessageBoxButton.OK, MessageBoxImage.Error);
            return;
        }

        if (gelesen.Zeilen.Count == 0)
        {
            string hinweis = gelesen.Fehler.Count > 0
                ? "Keine gültigen Zeilen gefunden:\n" + string.Join("\n", gelesen.Fehler)
                : "Die Datei enthält keine Datenzeilen.";
            MessageBox.Show(hinweis, "Import", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var importDialog = new ImportDialog(gelesen.Zeilen, gelesen.Fehler, settings.Kategorien)
        {
            Owner = this
        };

        if (importDialog.ShowDialog() != true || importDialog.Ergebnis == null) return;

        var neueAusgaben = importDialog.Ergebnis
            .Where(z => z.Typ == EintragTyp.Ausgabe)
            .Select(z => z.ZuEintrag())
            .ToList();
        var neueEinnahmen = importDialog.Ergebnis
            .Where(z => z.Typ == EintragTyp.Einnahme)
            .Select(z => z.ZuEintrag())
            .ToList();

        _vm.AusgabenVM.ImportEintraege(neueAusgaben);
        _vm.EinnahmenVM.ImportEintraege(neueEinnahmen);

        _vm.StatusText = $"Import: {neueAusgaben.Count} Ausgabe(n), {neueEinnahmen.Count} Einnahme(n) übernommen " +
                          $"({DateTime.Now:dd.MM.yyyy HH:mm})";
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
