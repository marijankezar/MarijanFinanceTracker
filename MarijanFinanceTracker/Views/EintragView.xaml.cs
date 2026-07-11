using System.Windows;
using System.Windows.Controls;
using MarijanFinanceTracker.ViewModels;

namespace MarijanFinanceTracker.Views;

public partial class EintragView : UserControl
{
    public EintragView()
    {
        InitializeComponent();
    }

    public void SetViewModel(EintragViewModel vm)
    {
        DataContext = vm;

        // Dialog-Event verdrahten
        vm.EintragDialogAngefordert += (eintrag, typ, kategorien) =>
        {
            var dialog = new EintragDialog(eintrag, typ, kategorien)
            {
                Owner = Window.GetWindow(this)
            };

            if (dialog.ShowDialog() == true && dialog.Ergebnis != null)
                vm.EintragSpeichern(dialog.Ergebnis);
        };
    }
}
