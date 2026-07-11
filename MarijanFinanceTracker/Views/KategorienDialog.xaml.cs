using System.Collections.ObjectModel;
using System.Windows;
using MarijanFinanceTracker.Models;
using MarijanFinanceTracker.Services;

namespace MarijanFinanceTracker.Views;

public partial class KategorienDialog : Window
{
    private readonly IDataService _dataService;
    private readonly ObservableCollection<string> _kategorien;

    public KategorienDialog(IDataService dataService)
    {
        InitializeComponent();
        _dataService = dataService;

        var settings = dataService.LadeSettings();
        _kategorien = new ObservableCollection<string>(settings.Kategorien);
        KategorienListe.ItemsSource = _kategorien;
    }

    private void Hinzufuegen_Click(object sender, RoutedEventArgs e)
    {
        string neu = NeueKategorieBox.Text.Trim();
        if (!string.IsNullOrEmpty(neu) && !_kategorien.Contains(neu))
        {
            _kategorien.Add(neu);
            NeueKategorieBox.Clear();
        }
    }

    private void Loeschen_Click(object sender, RoutedEventArgs e)
    {
        if (KategorienListe.SelectedItem is string selected)
            _kategorien.Remove(selected);
    }

    private void SpeichernUndSchliessen_Click(object sender, RoutedEventArgs e)
    {
        var settings = _dataService.LadeSettings();
        settings.Kategorien = [.. _kategorien];
        _dataService.SpeichereSettings(settings);
        DialogResult = true;
    }
}
