using System.Windows.Media;

namespace MarijanFinanceTracker.Helpers;

// Anzeige-Wrapper für die Legende des Kategorien-Kreisdiagramms in der Sidebar
public class KategorieAnteil
{
    public string Name { get; set; } = string.Empty;
    public decimal Betrag { get; set; }
    public string BetragFormatiert => $"{Betrag:F2} €";
    public Brush Farbe { get; set; } = Brushes.Gray;
}
