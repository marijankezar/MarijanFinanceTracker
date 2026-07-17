using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using MarijanFinanceTracker.Helpers;
using MarijanFinanceTracker.Services;

namespace MarijanFinanceTracker.Views;

public partial class EinstellungenView : UserControl
{
    private IDataService _dataService = null!;
    private Action _aufKategorienGeaendert = null!;
    private ObservableCollection<string> _kategorien = [];

    public EinstellungenView()
    {
        InitializeComponent();
    }

    public void Initialisieren(IDataService dataService, Action aufKategorienGeaendert)
    {
        _dataService = dataService;
        _aufKategorienGeaendert = aufKategorienGeaendert;
        Laden();
    }

    private void Laden()
    {
        var settings = _dataService.LadeSettings();
        _kategorien = new ObservableCollection<string>(settings.Kategorien);
        KategorienListe.ItemsSource = _kategorien;
    }

    private void KategorienListe_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (KategorienListe.SelectedItem is string ausgewaehlt)
            KategorieNameBox.Text = KategorieHelper.AnzeigeName(ausgewaehlt);
    }

    private void Hinzufuegen_Click(object sender, RoutedEventArgs e)
    {
        string neu = KategorieNameBox.Text.Trim();
        if (string.IsNullOrEmpty(neu) || _kategorien.Any(k => KategorieHelper.AnzeigeName(k) == neu)) return;

        _kategorien.Add(neu);
        SpeichereKategorien();
        KategorieNameBox.Clear();
    }

    private void Aktualisieren_Click(object sender, RoutedEventArgs e)
    {
        if (KategorienListe.SelectedItem is not string alt) return;

        string neuerName = KategorieNameBox.Text.Trim();
        if (string.IsNullOrEmpty(neuerName)) return;

        // Präfix (Gruppen-Code) bleibt beim Umbenennen erhalten, nur der Name ändert sich
        string? praefix = KategorieHelper.Praefix(alt);
        string neu = praefix != null ? $"{praefix} {neuerName}" : neuerName;

        if (neu == alt || _kategorien.Contains(neu)) return;

        int idx = _kategorien.IndexOf(alt);
        _kategorien[idx] = neu;
        SpeichereKategorien();
        UmbenenneKategorieInEintraegen(alt, neu);
        KategorieNameBox.Clear();
    }

    private void Entfernen_Click(object sender, RoutedEventArgs e)
    {
        if (KategorienListe.SelectedItem is not string ausgewaehlt) return;

        _kategorien.Remove(ausgewaehlt);
        SpeichereKategorien();
        KategorieNameBox.Clear();
    }

    private void SpeichereKategorien()
    {
        var settings = _dataService.LadeSettings();
        settings.Kategorien = [.. _kategorien];
        _dataService.SpeichereSettings(settings);
        _aufKategorienGeaendert();
    }

    private void UmbenenneKategorieInEintraegen(string alt, string neu)
    {
        var ausgaben = _dataService.LadeAusgaben();
        foreach (var eintrag in ausgaben.Where(e => e.Kategorie == alt))
            eintrag.Kategorie = neu;
        _dataService.SpeichereAusgaben(ausgaben);

        var einnahmen = _dataService.LadeEinnahmen();
        foreach (var eintrag in einnahmen.Where(e => e.Kategorie == alt))
            eintrag.Kategorie = neu;
        _dataService.SpeichereEinnahmen(einnahmen);

        _aufKategorienGeaendert();
    }

    private void PasswortSpeichern_Click(object sender, RoutedEventArgs e)
    {
        string neu = NeuesPasswortBox.Password;
        string bestaetigen = BestaetigenPasswortBox.Password;

        if (string.IsNullOrWhiteSpace(neu) || neu.Length < 4)
        {
            ZeigePasswortStatus("Passwort muss mindestens 4 Zeichen haben.", istFehler: true);
            return;
        }

        if (neu != bestaetigen)
        {
            ZeigePasswortStatus("Passwörter stimmen nicht überein.", istFehler: true);
            return;
        }

        var settings = _dataService.LadeSettings();
        settings.LoeschPasswortHash = PasswortHelper.Hash(neu);
        _dataService.SpeichereSettings(settings);

        NeuesPasswortBox.Clear();
        BestaetigenPasswortBox.Clear();
        ZeigePasswortStatus("Lösch-Passwort gespeichert.", istFehler: false);
    }

    private void ZeigePasswortStatus(string text, bool istFehler)
    {
        PasswortStatusText.Text = text;
        PasswortStatusText.Foreground = (Brush)Application.Current.Resources[
            istFehler ? "AusgabenBrush" : "EinnahmenBrush"];
    }
}
