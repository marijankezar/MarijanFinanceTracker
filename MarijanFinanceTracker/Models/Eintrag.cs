using System;
using MarijanFinanceTracker.Helpers;

namespace MarijanFinanceTracker.Models;

public class Eintrag
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public DateTime Datum { get; set; } = DateTime.Now;
    public string Bezeichnung { get; set; } = string.Empty;
    public decimal Betrag { get; set; }
    public string Kategorie { get; set; } = string.Empty;
    public EintragTyp Typ { get; set; }

    // Hilfseigenschaften für die UI
    public string DatumFormatiert => Datum.ToString("dd.MM.yyyy");
    public string UhrzeitFormatiert => Datum.ToString("HH:mm");
    public string BetragFormatiert => $"{Betrag:F2} €";
    public string KategorieAnzeige => KategorieHelper.AnzeigeName(Kategorie);
}
