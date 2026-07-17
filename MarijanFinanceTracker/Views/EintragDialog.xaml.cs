using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using MarijanFinanceTracker.Helpers;
using MarijanFinanceTracker.Models;

namespace MarijanFinanceTracker.Views;

public partial class EintragDialog : Window
{
    public Eintrag? Ergebnis { get; private set; }

    private readonly Eintrag? _bestehend;
    private readonly EintragTyp _typ;
    private readonly List<BezeichnungsVorschlag> _verlaufIndex;

    public EintragDialog(Eintrag? bestehend, EintragTyp typ, List<string> kategorien, List<Eintrag> verlauf)
    {
        InitializeComponent();
        _bestehend = bestehend;
        _typ = typ;

        bool istNeu = bestehend == null;
        string typName = typ == EintragTyp.Ausgabe ? "Ausgabe" : "Einnahme";
        TitelText.Text = istNeu ? $"Neue {typName}" : $"{typName} bearbeiten";

        // Kategorien befüllen: Präfix wird nur zur Farbgebung verwendet, nicht angezeigt
        var gruppenFarben = KategorieHelper.GruppenFarben(kategorien);
        var optionen = kategorien.Select(k => new KategorieOption
        {
            RohWert = k,
            AnzeigeName = KategorieHelper.AnzeigeName(k),
            Farbe = new SolidColorBrush(
                (Color)ColorConverter.ConvertFromString(KategorieHelper.Farbe(k, gruppenFarben)))
        }).ToList();

        KategorieBox.ItemsSource = optionen;
        KategorieBox.SelectedIndex = 0;

        // Verlauf für Autovorschläge indizieren: pro Bezeichnung die häufigste Kategorie merken
        _verlaufIndex = verlauf
            .Where(e => !string.IsNullOrWhiteSpace(e.Bezeichnung))
            .GroupBy(e => e.Bezeichnung.Trim(), StringComparer.OrdinalIgnoreCase)
            .Select(g => new BezeichnungsVorschlag
            {
                Text = g.OrderByDescending(e => e.Datum).First().Bezeichnung.Trim(),
                HaeufigsteKategorie = g.GroupBy(e => e.Kategorie)
                    .OrderByDescending(kg => kg.Count())
                    .First().Key,
                Anzahl = g.Count()
            })
            .ToList();

        // Uhrzeit als feste Auswahllisten (00-23 / 00-59), damit keine ungültige Zeit eingegeben werden kann
        StundeBox.ItemsSource = Enumerable.Range(0, 24).Select(h => h.ToString("D2")).ToList();
        MinuteBox.ItemsSource = Enumerable.Range(0, 60).Select(m => m.ToString("D2")).ToList();

        // Datum/Uhrzeit vorbefüllen: bestehender Zeitpunkt beim Bearbeiten, sonst jetzt
        DateTime datumWert = bestehend?.Datum ?? DateTime.Now;
        DatumBox.SelectedDate = datumWert.Date;
        StundeBox.SelectedItem = datumWert.ToString("HH");
        MinuteBox.SelectedItem = datumWert.ToString("mm");

        // Bestehenden Eintrag laden
        if (bestehend != null)
        {
            BezeichnungBox.Text = bestehend.Bezeichnung;
            BetragBox.Text = bestehend.Betrag.ToString("F2", CultureInfo.GetCultureInfo("de-DE"));
            KategorieBox.SelectedItem = optionen.FirstOrDefault(o => o.RohWert == bestehend.Kategorie);
        }

        // Farbe der Speichern-Schaltfläche
        SpeichernBtn.Background = typ == EintragTyp.Ausgabe
            ? (System.Windows.Media.SolidColorBrush)Application.Current.Resources["AusgabenBrush"]
            : (System.Windows.Media.SolidColorBrush)Application.Current.Resources["EinnahmenBrush"];

        BezeichnungBox.Focus();
    }

    private void BezeichnungBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        string eingabe = BezeichnungBox.Text.Trim();

        if (eingabe.Length < 2)
        {
            VorschlaegePopup.IsOpen = false;
            return;
        }

        // Exakter Treffer: Kategorie sofort automatisch übernehmen, auch ohne dass ein
        // Vorschlag aus der Liste angeklickt wird (nur bei neuen Einträgen, damit beim
        // Bearbeiten keine bewusst gewählte Kategorie überschrieben wird)
        if (_bestehend == null)
        {
            var exakterTreffer = _verlaufIndex.FirstOrDefault(v =>
                v.Text.Equals(eingabe, StringComparison.OrdinalIgnoreCase));
            if (exakterTreffer != null)
                WendeKategorieAn(exakterTreffer.HaeufigsteKategorie);
        }

        var treffer = _verlaufIndex
            .Where(v => !v.Text.Equals(eingabe, StringComparison.OrdinalIgnoreCase)
                     && v.Text.Contains(eingabe, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(v => v.Text.StartsWith(eingabe, StringComparison.OrdinalIgnoreCase))
            .ThenByDescending(v => v.Anzahl)
            .ThenBy(v => v.Text)
            .Take(8)
            .ToList();

        if (treffer.Count == 0)
        {
            VorschlaegePopup.IsOpen = false;
            return;
        }

        VorschlaegeListe.ItemsSource = treffer;
        VorschlaegePopup.IsOpen = true;
    }

    private void BezeichnungBox_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (!VorschlaegePopup.IsOpen) return;

        if (e.Key == Key.Down && VorschlaegeListe.Items.Count > 0)
        {
            VorschlaegeListe.SelectedIndex = 0;
            (VorschlaegeListe.ItemContainerGenerator.ContainerFromIndex(0) as ListBoxItem)?.Focus();
            e.Handled = true;
        }
        else if (e.Key == Key.Escape)
        {
            VorschlaegePopup.IsOpen = false;
            e.Handled = true;
        }
        else if (e.Key == Key.Tab)
        {
            VorschlaegePopup.IsOpen = false;
        }
    }

    private void VorschlaegeListe_PreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (VorschlaegeListe.SelectedItem is BezeichnungsVorschlag vorschlag)
            UebernehmeVorschlag(vorschlag);
    }

    private void VorschlaegeListe_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && VorschlaegeListe.SelectedItem is BezeichnungsVorschlag vorschlag)
        {
            UebernehmeVorschlag(vorschlag);
            e.Handled = true;
        }
        else if (e.Key == Key.Escape)
        {
            VorschlaegePopup.IsOpen = false;
            BezeichnungBox.Focus();
            e.Handled = true;
        }
    }

    private void UebernehmeVorschlag(BezeichnungsVorschlag vorschlag)
    {
        BezeichnungBox.Text = vorschlag.Text;
        BezeichnungBox.CaretIndex = BezeichnungBox.Text.Length;
        VorschlaegePopup.IsOpen = false;

        WendeKategorieAn(vorschlag.HaeufigsteKategorie);

        BezeichnungBox.Focus();
    }

    private void WendeKategorieAn(string? kategorie)
    {
        if (string.IsNullOrWhiteSpace(kategorie)) return;

        var passende = (KategorieBox.ItemsSource as IEnumerable<KategorieOption>)?
            .FirstOrDefault(o => o.RohWert == kategorie);
        if (passende != null)
            KategorieBox.SelectedItem = passende;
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
            NumberStyles.Any, CultureInfo.InvariantCulture, out decimal betrag) || betrag <= 0)
        {
            FehlerText.Text = "Bitte einen gültigen Betrag eingeben (z.B. 12,50).";
            FehlerText.Visibility = Visibility.Visible;
            return;
        }

        if (DatumBox.SelectedDate == null)
        {
            FehlerText.Text = "Bitte ein Datum auswählen.";
            FehlerText.Visibility = Visibility.Visible;
            return;
        }

        if (StundeBox.SelectedItem is not string stundeText || MinuteBox.SelectedItem is not string minuteText)
        {
            FehlerText.Text = "Bitte eine Uhrzeit auswählen.";
            FehlerText.Visibility = Visibility.Visible;
            return;
        }

        var uhrzeit = new TimeSpan(int.Parse(stundeText), int.Parse(minuteText), 0);
        DateTime datum = DatumBox.SelectedDate.Value.Date + uhrzeit;

        Ergebnis = _bestehend == null
            ? new Eintrag { Typ = _typ }
            : new Eintrag { Id = _bestehend.Id, Typ = _typ };

        Ergebnis.Bezeichnung = BezeichnungBox.Text.Trim();
        Ergebnis.Betrag = betrag;
        Ergebnis.Kategorie = (KategorieBox.SelectedItem as KategorieOption)?.RohWert ?? string.Empty;
        Ergebnis.Datum = datum;

        DialogResult = true;
    }

    private void Abbrechen_Click(object sender, RoutedEventArgs e) =>
        DialogResult = false;
}
