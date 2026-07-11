using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using MarijanFinanceTracker.Models;

namespace MarijanFinanceTracker.Views;

public partial class EintragDialog : Window
{
    public Eintrag? Ergebnis { get; private set; }

    private readonly Eintrag? _bestehend;
    private readonly EintragTyp _typ;

    public EintragDialog(Eintrag? bestehend, EintragTyp typ, List<string> kategorien)
    {
        InitializeComponent();
        _bestehend = bestehend;
        _typ = typ;

        bool istNeu = bestehend == null;
        string typName = typ == EintragTyp.Ausgabe ? "Ausgabe" : "Einnahme";
        TitelText.Text = istNeu ? $"Neue {typName}" : $"{typName} bearbeiten";

        // Kategorien befüllen
        KategorieBox.ItemsSource = kategorien;
        KategorieBox.SelectedIndex = 0;

        // Bestehenden Eintrag laden
        if (bestehend != null)
        {
            BezeichnungBox.Text = bestehend.Bezeichnung;
            BetragBox.Text = bestehend.Betrag.ToString("F2", CultureInfo.GetCultureInfo("de-DE"));
            KategorieBox.SelectedItem = bestehend.Kategorie;
        }

        // Farbe der Speichern-Schaltfläche
        SpeichernBtn.Background = typ == EintragTyp.Ausgabe
            ? (System.Windows.Media.SolidColorBrush)Application.Current.Resources["AusgabenBrush"]
            : (System.Windows.Media.SolidColorBrush)Application.Current.Resources["EinnahmenBrush"];

        BezeichnungBox.Focus();
    }

    private void Speichern_Click(object sender, RoutedEventArgs e)
    {
        FehlerText.Visibility = Visibility.Collapsed;

        if (string.IsNullOrWhiteSpace(BezeichnungBox.Text))
        {
            FehlerText.Text = "Bitte eine Bezeichnung eingeben.";
            FehlerText.Visibility = Visibility.Visible;
            return;
        }

        if (!decimal.TryParse(BetragBox.Text.Replace(",", "."),
            NumberStyles.Decimal, CultureInfo.InvariantCulture, out decimal betrag) || betrag <= 0)
        {
            FehlerText.Text = "Bitte einen gültigen Betrag eingeben (z.B. 12,50).";
            FehlerText.Visibility = Visibility.Visible;
            return;
        }

        Ergebnis = _bestehend == null
            ? new Eintrag { Typ = _typ }
            : new Eintrag
            {
                Id = _bestehend.Id,
                Datum = _bestehend.Datum,
                Typ = _typ
            };

        Ergebnis.Bezeichnung = BezeichnungBox.Text.Trim();
        Ergebnis.Betrag = betrag;
        Ergebnis.Kategorie = KategorieBox.SelectedItem?.ToString() ?? string.Empty;

        DialogResult = true;
    }

    private void Abbrechen_Click(object sender, RoutedEventArgs e) =>
        DialogResult = false;
}
