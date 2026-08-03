using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Text;
using System.Windows;
using MarijanFinanceTracker.Helpers;
using MarijanFinanceTracker.Models;

namespace MarijanFinanceTracker.Views;

public partial class ImportDialog : Window
{
    public List<ImportZeile>? Ergebnis { get; private set; }

    private readonly ObservableCollection<ImportZeile> _zeilen;

    public ImportDialog(List<ImportZeile> zeilen, List<string> fehler, List<string> kategorien)
    {
        InitializeComponent();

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
            FehlerListe.ItemsSource = fehler;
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
