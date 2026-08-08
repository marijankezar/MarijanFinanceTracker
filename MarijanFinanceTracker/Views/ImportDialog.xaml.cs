using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using MarijanFinanceTracker.Helpers;
using MarijanFinanceTracker.Models;

namespace MarijanFinanceTracker.Views;

public partial class ImportDialog : Window
{
    public List<ImportZeile>? Ergebnis { get; private set; }

    private readonly ObservableCollection<ImportZeile> _zeilen;

    // quelle steuert nur die Beschriftung (Titel/Fenstertitel); der Default "CSV"
    // reproduziert exakt den bisherigen Text, damit sich der CSV-Import nicht ändert
    public ImportDialog(List<ImportZeile> zeilen, List<string> fehler, List<string> kategorien, string quelle = "CSV")
    {
        InitializeComponent();

        Title = $"{quelle} importieren";
        TitelText.Text = $"{quelle}-Import prüfen";

        _zeilen = new ObservableCollection<ImportZeile>(zeilen);
        ZeilenGrid.ItemsSource = _zeilen;

        foreach (var zeile in _zeilen)
            zeile.PropertyChanged += (_, _) => AktualisiereZusammenfassung();

        var kategorieOptionen = kategorien.Select(k => new KategorieOption
        {
            RohWert = k,
            AnzeigeName = KategorieHelper.AnzeigeName(k)
        }).ToList();
        KategorieSpalte.ItemsSource = kategorieOptionen;

        TypSpalte.ItemsSource = new[] { EintragTyp.Ausgabe, EintragTyp.Einnahme };

        if (fehler.Count > 0)
        {
            FehlerPanel.Visibility = Visibility.Visible;

            const int maxAnzeige = 50;
            FehlerListe.ItemsSource = fehler.Count > maxAnzeige
                ? fehler.Take(maxAnzeige).Append($"... und {fehler.Count - maxAnzeige} weitere").ToList()
                : fehler;
        }

        AktualisiereZusammenfassung();
    }

    private void AktualisiereZusammenfassung()
    {
        var ausgewaehlt = _zeilen.Where(z => z.IstAusgewaehlt).ToList();
        decimal ausgaben = ausgewaehlt.Where(z => z.Typ == EintragTyp.Ausgabe).Sum(z => z.Betrag);
        decimal einnahmen = ausgewaehlt.Where(z => z.Typ == EintragTyp.Einnahme).Sum(z => z.Betrag);

        ZusammenfassungText.Text =
            $"{ausgewaehlt.Count} von {_zeilen.Count} Zeilen ausgewählt · " +
            $"Ausgaben: {ausgaben:F2} € · Einnahmen: {einnahmen:F2} €";

        ImportierenBtn.Content = $"Importieren ({ausgewaehlt.Count})";
        ImportierenBtn.IsEnabled = ausgewaehlt.Count > 0;
    }

    private void AlleAuswaehlen_Click(object sender, RoutedEventArgs e)
    {
        foreach (var zeile in _zeilen) zeile.IstAusgewaehlt = true;
        ZeilenGrid.Items.Refresh();
    }

    private void KeineAuswaehlen_Click(object sender, RoutedEventArgs e)
    {
        foreach (var zeile in _zeilen) zeile.IstAusgewaehlt = false;
        ZeilenGrid.Items.Refresh();
    }

    // Läuft nur, wenn der Nutzer hier klickt (keine automatische Prüfung beim
    // Einlesen). Ersetzt nirgends selbstständig eine Bezeichnung - das passiert
    // ausschließlich, wenn der Nutzer je Zeile den Vorschlag-Button anklickt.
    private async void RechtschreibpruefungStarten_Click(object sender, RoutedEventArgs e)
    {
        RechtschreibpruefungBtn.IsEnabled = false;
        Mouse.OverrideCursor = Cursors.Wait;

        var zeilenSnapshot = _zeilen.ToList();
        try
        {
            var ergebnisse = await Task.Run(() =>
                zeilenSnapshot.Select(z => (Zeile: z, Pruefung: RechtschreibPruefer.Pruefe(z.Bezeichnung))).ToList());

            foreach (var (zeile, pruefung) in ergebnisse)
            {
                zeile.IstBezeichnungVerdaechtig = pruefung.Verdaechtig;
                zeile.BezeichnungVorschlag = pruefung.Vorschlag;
            }
        }
        finally
        {
            Mouse.OverrideCursor = null;
            RechtschreibpruefungBtn.IsEnabled = true;
        }
    }

    private void Importieren_Click(object sender, RoutedEventArgs e)
    {
        ZeilenGrid.CommitEdit(System.Windows.Controls.DataGridEditingUnit.Row, true);
        FehlerText.Visibility = Visibility.Collapsed;

        var ausgewaehlt = _zeilen.Where(z => z.IstAusgewaehlt).ToList();
        var ungueltig = ausgewaehlt.Where(z =>
            string.IsNullOrWhiteSpace(z.Bezeichnung) ||
            z.Betrag <= 0 ||
            string.IsNullOrWhiteSpace(z.Kategorie)).ToList();

        if (ungueltig.Count > 0)
        {
            var sb = new StringBuilder();
            sb.AppendLine($"{ungueltig.Count} ausgewählte Zeile(n) sind unvollständig " +
                           "(Bezeichnung, Betrag > 0 und Kategorie sind Pflicht):");
            foreach (var zeile in ungueltig.Take(5))
                sb.AppendLine($" · {zeile.DatumText} \"{zeile.Bezeichnung}\"");

            FehlerText.Text = sb.ToString().TrimEnd();
            FehlerText.Visibility = Visibility.Visible;
            return;
        }

        Ergebnis = ausgewaehlt;
        DialogResult = true;
    }

    private void Abbrechen_Click(object sender, RoutedEventArgs e) =>
        DialogResult = false;
}
