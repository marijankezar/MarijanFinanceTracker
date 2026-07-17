using System.Windows.Media;

namespace MarijanFinanceTracker.Helpers;

// Anzeige-Wrapper für die Kategorie-ComboBox: zeigt nur den Namen an,
// das Präfix (RohWert) bleibt im Hintergrund für Speicherung/Zuordnung erhalten
public class KategorieOption
{
    public string RohWert { get; set; } = string.Empty;
    public string AnzeigeName { get; set; } = string.Empty;
    public Brush Farbe { get; set; } = Brushes.Gray;
}
