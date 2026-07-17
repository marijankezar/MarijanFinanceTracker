namespace MarijanFinanceTracker.Helpers;

// Aus vergangenen Einträgen gelernter Vorschlag für das Bezeichnung-Feld
public class BezeichnungsVorschlag
{
    public string Text { get; set; } = string.Empty;
    public string? HaeufigsteKategorie { get; set; }
    public int Anzahl { get; set; }
}
