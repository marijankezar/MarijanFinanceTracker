using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using WeCantSpell.Hunspell;

namespace MarijanFinanceTracker.Helpers;

// Rechtschreibprüfung der Bezeichnung beim Excel-Import: kombiniert ein
// vollständiges deutsches Hunspell-Wörterbuch (allgemeine Rechtschreibung, aus
// Assets/Dictionary/de_DE.* eingebettet) mit einem kleinen, hausgemachten
// Vokabular aus Kategorienamen + bisherigen Bezeichnungen. Hunspells eigene
// Vorschlagsheuristik findet bei manchen Tippfehlern nicht den naheliegendsten
// Treffer aus dem Alltag (z.B. "Tanksele" -> "Tanksee" statt "Tankstelle");
// das Vokabular wirkt hier als kleiner, hoch-relevanter Vorrang vor Hunspells
// allgemeinem Vorschlag. Rein hinweisend, blockiert den Import nie.
public static class RechtschreibPruefer
{
    private const int MinWortLaenge = 4;
    private const int MaxVokabularDistanz = 2;

    // Ergänzt Hunspell um häufige Alltagsbegriffe aus Haushalt/Finanzen, die in
    // der eigenen Kategorienliste nicht zwingend als eigenes Wort vorkommen
    private static readonly string[] EingebautesVokabular =
    [
        "Tankstelle", "Supermarkt", "Restaurant", "Apotheke", "Drogerie",
        "Bäckerei", "Metzgerei", "Friseur", "Werkstatt", "Versicherung",
        "Miete", "Möbel", "Baumarkt", "Elektronik", "Überweisung", "Gehalt",
        "Kindergarten", "Rechnung", "Zahnarzt", "Fitnesscenter",
        "Mitgliedsbeitrag", "Vignette", "Reparatur", "Wartung", "Anschaffung",
        "Getränke", "Parkgebühr", "Autobahn", "Wohnung", "Versandkosten"
    ];

    private static readonly Regex WortRegex = new(@"[\p{L}]+", RegexOptions.Compiled);

    private static readonly Lazy<WordList?> _woerterbuch = new(LadeWoerterbuch);

    // Cache pro eindeutigem Bezeichnungstext, damit bei tausenden Import-Zeilen
    // mit wiederkehrenden Bezeichnungen (gleicher Händler) nicht mehrfach geprüft wird
    private static readonly Dictionary<string, (bool Verdaechtig, string? Vorschlag)> _cache =
        new(StringComparer.Ordinal);

    private static HashSet<string> _vokabular =
        new(EingebautesVokabular, StringComparer.OrdinalIgnoreCase);

    // Einmal pro Importvorgang aufgerufen: erweitert das Vokabular um Wörter aus
    // den vorhandenen Kategorien und bisherigen Bezeichnungen, damit Vorschläge
    // mit der Zeit persönlicher/treffsicherer werden
    public static void Vorbereiten(IEnumerable<string> bekannteTexte)
    {
        var vokabular = new HashSet<string>(EingebautesVokabular, StringComparer.OrdinalIgnoreCase);
        foreach (var text in bekannteTexte)
        {
            if (string.IsNullOrWhiteSpace(text)) continue;
            foreach (Match m in WortRegex.Matches(text))
                if (m.Value.Length >= MinWortLaenge)
                    vokabular.Add(m.Value);
        }

        _vokabular = vokabular;
        _cache.Clear();
    }

    public static (bool Verdaechtig, string? Vorschlag) Pruefe(string bezeichnung)
    {
        if (string.IsNullOrWhiteSpace(bezeichnung)) return (false, null);

        if (_cache.TryGetValue(bezeichnung, out var cached)) return cached;

        var ergebnis = PruefeIntern(bezeichnung);
        _cache[bezeichnung] = ergebnis;
        return ergebnis;
    }

    private static (bool, string?) PruefeIntern(string bezeichnung)
    {
        var woerterbuch = _woerterbuch.Value;
        if (woerterbuch == null) return (false, null); // Wörterbuch nicht ladbar -> Prüfung deaktiviert

        string? korrigiert = null;

        // Von hinten nach vorne ersetzen: so bleiben die (gegen den unveränderten
        // Originaltext berechneten) Indizes früherer Treffer gültig, auch wenn ein
        // Vorschlagswort eine andere Länge als das Originalwort hat
        foreach (Match m in WortRegex.Matches(bezeichnung).Reverse())
        {
            string wort = m.Value;
            if (wort.Length < MinWortLaenge) continue;
            if (_vokabular.Contains(wort)) continue; // bereits als bekannt/korrekt geführt

            bool istKorrekt;
            try
            {
                istKorrekt = woerterbuch.Check(wort);
            }
            catch
            {
                continue; // Rechtschreibprüfung darf den Import nie stören
            }

            if (istKorrekt) continue;

            string? vorschlagWort = FindeVorschlag(woerterbuch, wort);
            if (vorschlagWort == null || string.Equals(vorschlagWort, wort, StringComparison.OrdinalIgnoreCase))
                continue;

            korrigiert ??= bezeichnung;
            korrigiert = korrigiert[..m.Index] + vorschlagWort + korrigiert[(m.Index + m.Length)..];
        }

        return korrigiert != null ? (true, korrigiert) : (false, null);
    }

    // Bevorzugt einen nahen Treffer aus dem eigenen Vokabular (haushalts-/
    // finanznahe Begriffe); nur wenn keiner davon nah genug ist, wird Hunspells
    // eigener bester Vorschlag verwendet
    private static string? FindeVorschlag(WordList woerterbuch, string wort)
    {
        string? bester = null;
        int besteDistanz = MaxVokabularDistanz + 1;

        foreach (var kandidat in _vokabular)
        {
            if (Math.Abs(kandidat.Length - wort.Length) > MaxVokabularDistanz) continue;

            int distanz = LevenshteinDistanz(wort, kandidat);
            if (distanz < besteDistanz)
            {
                besteDistanz = distanz;
                bester = kandidat;
            }
        }

        if (bester != null && besteDistanz <= MaxVokabularDistanz)
            return bester;

        try
        {
            // Nur reine Einzelwort-Vorschläge übernehmen (kein Bindestrich/Leerzeichen);
            // Hunspell schlägt für kurze/unbekannte Wörter manchmal Kompositum-Fragmente
            // wie "Spar-" vor, die als Ersatz für ein einzelnes Wort keinen Sinn ergeben
            return woerterbuch.Suggest(wort).FirstOrDefault(s => s.Length > 0 && s.All(char.IsLetter));
        }
        catch
        {
            return null;
        }
    }

    private static int LevenshteinDistanz(string a, string b)
    {
        var vorherig = new int[b.Length + 1];
        var aktuell = new int[b.Length + 1];

        for (int j = 0; j <= b.Length; j++) vorherig[j] = j;

        for (int i = 1; i <= a.Length; i++)
        {
            aktuell[0] = i;
            for (int j = 1; j <= b.Length; j++)
            {
                int kosten = char.ToLowerInvariant(a[i - 1]) == char.ToLowerInvariant(b[j - 1]) ? 0 : 1;
                aktuell[j] = Math.Min(Math.Min(aktuell[j - 1] + 1, vorherig[j] + 1), vorherig[j - 1] + kosten);
            }
            (vorherig, aktuell) = (aktuell, vorherig);
        }

        return vorherig[b.Length];
    }

    // Deutsches Hunspell-Wörterbuch (igerman98, GPLv2/v3 - siehe
    // Assets/Dictionary/LICENSE.txt) aus eingebetteten Ressourcen laden.
    // Schlägt das fehl, bleibt die Rechtschreibprüfung einfach inaktiv.
    private static WordList? LadeWoerterbuch()
    {
        try
        {
            var assembly = Assembly.GetExecutingAssembly();
            var namen = assembly.GetManifestResourceNames();
            string? dicName = namen.FirstOrDefault(n => n.EndsWith("de_DE.dic", StringComparison.OrdinalIgnoreCase));
            string? affName = namen.FirstOrDefault(n => n.EndsWith("de_DE.aff", StringComparison.OrdinalIgnoreCase));
            if (dicName == null || affName == null) return null;

            using var dicStream = assembly.GetManifestResourceStream(dicName);
            using var affStream = assembly.GetManifestResourceStream(affName);
            if (dicStream == null || affStream == null) return null;

            return WordList.CreateFromStreams(dicStream, affStream);
        }
        catch
        {
            return null;
        }
    }
}
