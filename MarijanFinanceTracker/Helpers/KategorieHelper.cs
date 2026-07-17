using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace MarijanFinanceTracker.Helpers;

// Kategorien werden intern als "1a Lebensmittel" gespeichert. Das Präfix
// (Hauptgruppe + Untergruppen-Buchstabe) dient nur der Gruppierung/Farbgebung
// und wird in der UI nicht angezeigt.
public static class KategorieHelper
{
    private static readonly Regex PraefixRegex = new(@"^(\d+)[a-zA-Z]?\s+(.*)$", RegexOptions.Compiled);
    private static readonly Regex GruppenRegex = new(@"^(\d+)", RegexOptions.Compiled);

    // Bewusst ohne Gelb-, Rot- und Orangetöne (Rot ist in der App bereits fest
    // für "Ausgabe" reserviert) – nur Blau-, Grün-, Violett- und Pinktöne
    private static readonly string[] Palette =
    [
        "#6366F1", "#EC4899", "#06B6D4", "#10B981",
        "#8B5CF6", "#3B82F6", "#14B8A6", "#A855F7",
        "#0EA5E9", "#D946EF", "#22C55E", "#0891B2"
    ];

    public static string? Praefix(string kategorie)
    {
        var match = PraefixRegex.Match(kategorie);
        return match.Success ? match.Groups[1].Value : null;
    }

    public static string AnzeigeName(string kategorie)
    {
        var match = PraefixRegex.Match(kategorie);
        return match.Success ? match.Groups[2].Value : kategorie;
    }

    public static int Gruppe(string kategorie)
    {
        var match = GruppenRegex.Match(kategorie);
        return match.Success ? int.Parse(match.Groups[1].Value) : -1;
    }

    // Weist jeder vorkommenden Hauptgruppe eine eigene Farbe zu, in der Reihenfolge
    // des ersten Auftretens in der Liste, damit die Zuordnung stabil bleibt
    public static Dictionary<int, string> GruppenFarben(IEnumerable<string> kategorien)
    {
        var gruppen = kategorien.Select(Gruppe).Distinct().ToList();
        var ergebnis = new Dictionary<int, string>();
        for (int i = 0; i < gruppen.Count; i++)
            ergebnis[gruppen[i]] = gruppen[i] < 0 ? "#9CA3AF" : Palette[i % Palette.Length];
        return ergebnis;
    }

    public static string Farbe(string kategorie, Dictionary<int, string> gruppenFarben) =>
        gruppenFarben.TryGetValue(Gruppe(kategorie), out var farbe) ? farbe : "#9CA3AF";
}
