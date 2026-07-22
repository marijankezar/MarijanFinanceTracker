namespace MarijanFinanceTracker.Services;

// Persistenz-Entität für AppSettings: Kategorien werden als JSON-Text gespeichert,
// da eine einzelne Zeile mit einer kleinen Konfigurationsliste keine eigene
// Tabelle rechtfertigt (im Gegensatz zu den potenziell tausenden Eintraegen)
public class SettingsEntity
{
    public int Id { get; set; } = 1;
    public string Theme { get; set; } = "Light";
    public string KategorienJson { get; set; } = "[]";
    public string LoeschPasswortHash { get; set; } = string.Empty;
}
