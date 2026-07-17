using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using MarijanFinanceTracker.ViewModels;

namespace MarijanFinanceTracker.Views;

public partial class EintragView : UserControl
{
    private static readonly TimeSpan HoverVerzoegerung = TimeSpan.FromMilliseconds(1000);
    private DispatcherTimer? _hoverTimer;
    private DataGridRow? _hoverZeile;

    public EintragView()
    {
        InitializeComponent();
    }

    public void SetViewModel(EintragViewModel vm)
    {
        DataContext = vm;

        // Dialog-Event verdrahten
        vm.EintragDialogAngefordert += (eintrag, typ, kategorien, verlauf) =>
        {
            var dialog = new EintragDialog(eintrag, typ, kategorien, verlauf)
            {
                Owner = Window.GetWindow(this)
            };

            if (dialog.ShowDialog() == true && dialog.Ergebnis != null)
                vm.EintragSpeichern(dialog.Ergebnis);
        };

        // Lösch-Bestätigung mit Passwortabfrage
        vm.LoeschenBestaetigungAngefordert += (eintrag, erwarteterHash, aufBestaetigt) =>
        {
            var dialog = new LoeschenBestaetigenDialog(eintrag, erwarteterHash)
            {
                Owner = Window.GetWindow(this)
            };

            if (dialog.ShowDialog() == true)
                aufBestaetigt();
        };
    }

    private void EintragGrid_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (DataContext is EintragViewModel vm && vm.BearbeitenCommand.CanExecute(null))
            vm.BearbeitenCommand.Execute(null);
    }

    private void EintragGrid_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (DataContext is EintragViewModel vm && sender is DataGrid grid)
            vm.AktualisiereAuswahlAnzahl(grid.SelectedItems.Count);
    }

    private void DataGridRow_MouseEnter(object sender, MouseEventArgs e)
    {
        if (sender is not DataGridRow zeile) return;

        _hoverTimer?.Stop();
        _hoverZeile = zeile;

        _hoverTimer = new DispatcherTimer { Interval = HoverVerzoegerung };
        _hoverTimer.Tick += (_, _) =>
        {
            _hoverTimer!.Stop();
            if (_hoverZeile == zeile)
                zeile.Tag = "Hover";
        };
        _hoverTimer.Start();
    }

    private void DataGridRow_MouseLeave(object sender, MouseEventArgs e)
    {
        if (sender is not DataGridRow zeile) return;

        _hoverTimer?.Stop();
        if (_hoverZeile == zeile)
            _hoverZeile = null;

        zeile.Tag = null;
    }
}
