using System.Windows;
using System.Windows.Input;
using MarijanFinanceTracker.Helpers;
using MarijanFinanceTracker.Models;

namespace MarijanFinanceTracker.Views;

public partial class LoeschenBestaetigenDialog : Window
{
    private readonly string _erwarteterHash;

    public LoeschenBestaetigenDialog(Eintrag eintrag, string erwarteterHash)
    {
        InitializeComponent();
        _erwarteterHash = erwarteterHash;

        string typName = eintrag.Typ == EintragTyp.Ausgabe ? "Ausgabe" : "Einnahme";
        EintragInfoText.Text =
            $"{typName}: {eintrag.Bezeichnung}\n{eintrag.BetragFormatiert}  ·  {eintrag.Kategorie}  ·  {eintrag.DatumFormatiert}";

        PasswortBox.Focus();
    }

    private void Loeschen_Click(object sender, RoutedEventArgs e) => PruefePasswortUndSchliessen();

    private void PasswortBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
            PruefePasswortUndSchliessen();
    }

    private void PruefePasswortUndSchliessen()
    {
        FehlerText.Visibility = Visibility.Collapsed;

        if (!PasswortHelper.Verify(PasswortBox.Password, _erwarteterHash))
        {
            FehlerText.Text = "Falsches Passwort.";
            FehlerText.Visibility = Visibility.Visible;
            PasswortBox.Clear();
            PasswortBox.Focus();
            return;
        }

        DialogResult = true;
    }

    private void Abbrechen_Click(object sender, RoutedEventArgs e) => DialogResult = false;
}
