using System.Collections.Generic;

namespace MarijanFinanceTracker.Models;

public class AppSettings
{
    public string Theme { get; set; } = "Light";
    public List<string> Kategorien { get; set; } =
    [
        "Essen & Nahrung",
        "Auto",
        "Versicherung",
        "Handy",
        "Miete",
        "Wellness",
        "Freizeit",
        "Sonstiges"
    ];
}
