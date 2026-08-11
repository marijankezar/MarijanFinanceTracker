using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO.Compression;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;
using MarijanFinanceTracker.Helpers;
using MarijanFinanceTracker.Models;

namespace MarijanFinanceTracker.Services;

// Ergebnis eines Excel-Imports: erfolgreich gelesene Zeilen sowie Hinweise zu
// Zeilen, die nicht gelesen werden konnten (z.B. fehlendes Datum) - gleiche
// Form wie CsvImportErgebnis, damit MainWindow beide Importe identisch behandeln kann
public class ExcelImportErgebnis
{
    public List<ImportZeile> Zeilen { get; } = [];
    public List<string> Fehler { get; } = [];
}

// Liest gezielt NUR das Tabellenblatt "Ausgaben" direkt aus der xlsx-Zip-Struktur
// (Streaming per XmlReader), statt die ganze Arbeitsmappe über ClosedXML zu laden.
// Grund: reale Buchhaltungsdateien haben hier 20+ Tabellenblätter, zehntausende
// Zeilen und über tausend verschiedene Zellformate - ClosedXMLs vollständiges
// Objektmodell für die gesamte Datei brauchte dafür mehrere Minuten und wirkte
// wie ein Einfrieren der App. Diese Variante liest ausschließlich die Rohdaten
// des einen benötigten Blatts und ignoriert alle anderen Blätter komplett.
public static class ExcelImportService
{
    private const string TabName = "Ausgaben";

    // In der Quelldatei gibt es keine Uhrzeitspalte; für neue Einträge wird wie
    // beim CSV-Import standardmäßig 06:00 Uhr angenommen
    private static readonly TimeSpan StandardUhrzeit = new(6, 0, 0);

    // Extrahiert aus einer bestehenden Kategorie-Zeichenkette ("1a Lebensmittel")
    // das volle Präfix inkl. Untergruppen-Buchstabe ("1a"). KategorieHelper.Praefix
    // liefert dafür nur die Zahl, daher hier lokal nachgebaut.
    private static readonly Regex VollPraefixRegex = new(@"^(\d+[a-zA-Z]?)\s", RegexOptions.Compiled);

    private static readonly XNamespace Haupt = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    private static readonly XNamespace Beziehung = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    private static readonly XNamespace Pakt = "http://schemas.openxmlformats.org/package/2006/relationships";

    public static ExcelImportErgebnis LeseExcel(
        string dateipfad,
        List<Eintrag> bekannteEintraege,
        List<string> verfuegbareKategorien)
    {
        var ergebnis = new ExcelImportErgebnis();

        // Vokabular für die Rechtschreibprüfung einmal pro Importvorgang aus den
        // eigenen Kategorienamen + bisherigen Bezeichnungen aufbauen. Die eigentliche
        // Prüfung läuft NICHT automatisch mit (kostet bei vielen Zeilen spürbar Zeit),
        // sondern erst, wenn der Nutzer sie im Import-Dialog explizit anstößt.
        RechtschreibPruefer.Vorbereiten(
            verfuegbareKategorien.Select(KategorieHelper.AnzeigeName)
                .Concat(bekannteEintraege.Select(e => e.Bezeichnung)));

        var vorhandeneSchluessel = bekannteEintraege
            .Select(DuplikatSchluessel)
            .ToHashSet();

        using var archiv = ZipFile.OpenRead(dateipfad);

        string? blattPfad = FindeAusgabenBlattPfad(archiv);
        if (blattPfad == null)
        {
            ergebnis.Fehler.Add($"Das Tabellenblatt \"{TabName}\" wurde in der Datei nicht gefunden.");
            return ergebnis;
        }

        var blattEintrag = archiv.GetEntry(blattPfad);
        if (blattEintrag == null)
        {
            ergebnis.Fehler.Add($"Das Tabellenblatt \"{TabName}\" wurde in der Datei nicht gefunden.");
            return ergebnis;
        }

        string[]? geteilteTexte = LeseGeteilteTexte(archiv);

        bool ersteZeileGeprueft = false;

        using var stream = blattEintrag.Open();
        using var xmlReader = XmlReader.Create(stream);
        xmlReader.MoveToContent();

        // XNode.ReadFrom positioniert den Reader nach dem Einlesen einer Zeile bereits
        // auf dem nächsten Knoten (i.d.R. die nächste <row>) - ein zusätzliches Read()
        // in der Schleifenbedingung würde daher jede zweite Zeile überspringen
        bool hatZeile = xmlReader.ReadToFollowing("row", Haupt.NamespaceName);
        while (hatZeile)
        {
            var zeilenElement = (XElement)XElement.ReadFrom(xmlReader);
            int zeilenNummer = (int?)zeilenElement.Attribute("r") ?? 0;
            var zellen = ZellenNachSpalte(zeilenElement);

            hatZeile = xmlReader.NodeType == XmlNodeType.Element && xmlReader.LocalName == "row";

            // Nicht jede Datei hat eine Kopfzeile (gewachsene Tabellen beginnen teils
            // direkt mit Daten in Zeile 1). Nur überspringen, wenn Spalte A der ersten
            // gelesenen Zeile kein gültiges Datum enthält - dann ist es eine Kopfzeile.
            if (!ersteZeileGeprueft)
            {
                ersteZeileGeprueft = true;
                if (!TryLeseDatum(zellen.GetValueOrDefault("A"), geteilteTexte, out _))
                    continue;
            }

            try
            {
                if (!TryLeseDatum(zellen.GetValueOrDefault("A"), geteilteTexte, out var datum))
                {
                    ergebnis.Fehler.Add($"Zeile {zeilenNummer}: Datum fehlt oder konnte nicht gelesen werden.");
                    continue;
                }

                string bezeichnung = (ZellWert(zellen.GetValueOrDefault("B"), geteilteTexte) ?? "").Trim();
                string zusatzInfo = (ZellWert(zellen.GetValueOrDefault("C"), geteilteTexte) ?? "").Trim();

                if (!TryLeseBetrag(zellen.GetValueOrDefault("D"), geteilteTexte, out var betrag))
                {
                    ergebnis.Fehler.Add($"Zeile {zeilenNummer}: Betrag fehlt oder konnte nicht gelesen werden.");
                    continue;
                }

                string zahlungsart = (ZellWert(zellen.GetValueOrDefault("E"), geteilteTexte) ?? "").Trim();
                string kategorieId = (ZellWert(zellen.GetValueOrDefault("F"), geteilteTexte) ?? "").Trim();
                string unterId = (ZellWert(zellen.GetValueOrDefault("G"), geteilteTexte) ?? "").Trim();
                string kategorieName = (ZellWert(zellen.GetValueOrDefault("H"), geteilteTexte) ?? "").Trim();

                if (string.IsNullOrWhiteSpace(bezeichnung))
                    bezeichnung = "(ohne Bezeichnung)";

                string kategorie = ErmittleKategorie(kategorieId, unterId, kategorieName,
                    verfuegbareKategorien, out bool kategorieEindeutig);

                var zeile = new ImportZeile
                {
                    Datum = datum.Date + StandardUhrzeit,
                    Bezeichnung = bezeichnung,
                    Typ = EintragTyp.Ausgabe,
                    Kategorie = kategorie,
                    Zahlungsart = zahlungsart,
                    ZusatzInfo = zusatzInfo,
                    IstAusgewaehlt = true,
                };
                zeile.SetzeBetrag(Math.Abs(betrag));

                if (!kategorieEindeutig)
                {
                    zeile.IstUngueltig = true;
                    string quelleBezeichnung = $"{kategorieId}{unterId} {kategorieName}".Trim();
                    zeile.UngueltigGrund = string.IsNullOrEmpty(quelleBezeichnung)
                        ? "Keine Kategorie-Angabe in der Excel-Datei - bitte Kategorie manuell wählen."
                        : $"Kategorie \"{quelleBezeichnung}\" aus der Excel-Datei wurde keiner vorhandenen " +
                          "Kategorie zugeordnet - bitte manuell wählen.";

                    // Bewusst nicht automatisch auf eine Standardkategorie raten (z.B. "1a
                    // Lebensmittel") - das würde bei vielen unklaren Zeilen (z.B. historische
                    // Daten ohne Kategorie-Spalten) massenhaft falsche Zuordnungen erzeugen.
                    // Zeile bleibt daher wie ein Duplikat standardmäßig abgewählt, bis die
                    // Kategorie im Dialog bewusst gesetzt wird.
                    zeile.IstAusgewaehlt = false;
                }

                zeile.IstDuplikat = vorhandeneSchluessel.Contains(DuplikatSchluessel(zeile));
                if (zeile.IstDuplikat)
                    zeile.IstAusgewaehlt = false;

                ergebnis.Zeilen.Add(zeile);
            }
            catch (Exception ex)
            {
                ergebnis.Fehler.Add($"Zeile {zeilenNummer}: {ex.Message}");
            }
        }

        return ergebnis;
    }

    // Findet über workbook.xml + workbook.xml.rels den Zip-internen Pfad des
    // Tabellenblatts "Ausgaben", ohne die restlichen Blätter anzufassen
    private static string? FindeAusgabenBlattPfad(ZipArchive archiv)
    {
        var wbEintrag = archiv.GetEntry("xl/workbook.xml");
        if (wbEintrag == null) return null;

        XDocument wbDoc;
        using (var wbStream = wbEintrag.Open())
            wbDoc = XDocument.Load(wbStream);

        var blattElement = wbDoc.Root?.Element(Haupt + "sheets")?.Elements(Haupt + "sheet")
            .FirstOrDefault(s => string.Equals((string?)s.Attribute("name"), TabName,
                StringComparison.OrdinalIgnoreCase));
        string? rId = (string?)blattElement?.Attribute(Beziehung + "id");
        if (rId == null) return null;

        var relsEintrag = archiv.GetEntry("xl/_rels/workbook.xml.rels");
        if (relsEintrag == null) return null;

        XDocument relsDoc;
        using (var relsStream = relsEintrag.Open())
            relsDoc = XDocument.Load(relsStream);

        string? ziel = relsDoc.Root?.Elements(Pakt + "Relationship")
            .FirstOrDefault(r => (string?)r.Attribute("Id") == rId)
            ?.Attribute("Target")?.Value;
        if (ziel == null) return null;

        ziel = ziel.TrimStart('/');
        return ziel.StartsWith("xl/", StringComparison.OrdinalIgnoreCase) ? ziel : $"xl/{ziel}";
    }

    // sharedStrings.xml enthält alle Textwerte der Arbeitsmappe einmalig; Zellen
    // vom Typ "s" referenzieren nur den Index in dieser Liste
    private static string[]? LeseGeteilteTexte(ZipArchive archiv)
    {
        var eintrag = archiv.GetEntry("xl/sharedStrings.xml");
        if (eintrag == null) return null;

        using var stream = eintrag.Open();
        var doc = XDocument.Load(stream);
        return doc.Root?.Elements(Haupt + "si")
            .Select(si => string.Concat(si.Descendants(Haupt + "t").Select(t => t.Value)))
            .ToArray();
    }

    private static Dictionary<string, XElement> ZellenNachSpalte(XElement zeile)
    {
        var ergebnis = new Dictionary<string, XElement>();
        foreach (var zelle in zeile.Elements(Haupt + "c"))
        {
            string? zellbezug = (string?)zelle.Attribute("r");
            if (string.IsNullOrEmpty(zellbezug)) continue;

            string spalte = new(zellbezug.TakeWhile(char.IsLetter).ToArray());
            if (spalte.Length > 0)
                ergebnis[spalte] = zelle;
        }
        return ergebnis;
    }

    // Löst den Rohwert einer Zelle auf: geteilter Text (t="s"), Inline-String
    // (t="inlineStr") oder direkter Wert (Zahl/Text/Formel-Ergebnis)
    private static string? ZellWert(XElement? zelle, string[]? geteilteTexte)
    {
        if (zelle == null) return null;

        string? typ = (string?)zelle.Attribute("t");
        if (typ == "inlineStr")
            return zelle.Element(Haupt + "is")?.Element(Haupt + "t")?.Value;

        string? roh = zelle.Element(Haupt + "v")?.Value;
        if (roh == null) return null;

        if (typ == "s" && geteilteTexte != null &&
            int.TryParse(roh, NumberStyles.Any, CultureInfo.InvariantCulture, out int index) &&
            index >= 0 && index < geteilteTexte.Length)
            return geteilteTexte[index];

        return roh;
    }

    private static bool TryLeseDatum(XElement? zelle, string[]? geteilteTexte, out DateTime datum)
    {
        datum = default;
        if (zelle == null) return false;

        string? typ = (string?)zelle.Attribute("t");
        string? wert = ZellWert(zelle, geteilteTexte);
        if (string.IsNullOrWhiteSpace(wert)) return false;

        // Numerische Zellen ohne Typangabe (Standardfall) bzw. t="n" enthalten die
        // Excel-Datumsseriennummer; FromOADate rechnet identisch zu Excels eigenem
        // 1900-Datumssystem inkl. dessen bekanntem Schaltjahresfehler um
        if (typ is null or "n" &&
            double.TryParse(wert, NumberStyles.Any, CultureInfo.InvariantCulture, out double seriell))
        {
            try
            {
                datum = DateTime.FromOADate(seriell);
                return true;
            }
            catch (ArgumentException)
            {
                // Fällt durch auf den Text-Parsing-Versuch unten
            }
        }

        return DateTime.TryParse(wert, CultureInfo.GetCultureInfo("de-DE"), DateTimeStyles.None, out datum);
    }

    private static bool TryLeseBetrag(XElement? zelle, string[]? geteilteTexte, out decimal betrag)
    {
        betrag = 0;
        string? wert = ZellWert(zelle, geteilteTexte);
        if (string.IsNullOrWhiteSpace(wert)) return false;

        return decimal.TryParse(wert.Replace(",", "."), NumberStyles.Any,
            CultureInfo.InvariantCulture, out betrag);
    }

    // Baut aus Kategorie-ID (Spalte F) + Unterkategorie-ID (Spalte G) das interne
    // Präfix ("<Zahl><Buchstabe>") und sucht die passende, bereits vorhandene
    // Kategorie - so bleiben Farbgebung/Gruppierung stabil. Ohne Treffer wird über
    // den Kategorienamen (Spalte H) versucht zuzuordnen. Gelingt auch das nicht,
    // wird bewusst KEINE Kategorie geraten (kein Rückfall auf eine Standardkategorie) -
    // die Zeile bleibt leer/unausgewählt und als klärungsbedürftig markiert (siehe
    // IstUngueltig/UngueltigGrund in LeseExcel), damit z.B. zwei Jahrzehnte an
    // unkategorisierten Altdaten nicht pauschal in einer falschen Kategorie landen.
    private static string ErmittleKategorie(
        string kategorieId, string unterId, string kategorieName,
        List<string> verfuegbareKategorien, out bool eindeutig)
    {
        string praefix = $"{kategorieId}{unterId}".Trim();

        if (!string.IsNullOrEmpty(praefix))
        {
            var exakt = verfuegbareKategorien.FirstOrDefault(k =>
                string.Equals(VollesPraefix(k), praefix, StringComparison.OrdinalIgnoreCase));
            if (exakt != null)
            {
                eindeutig = true;
                return exakt;
            }
        }

        if (!string.IsNullOrWhiteSpace(kategorieName))
        {
            var nachName = verfuegbareKategorien.FirstOrDefault(k =>
                KategorieHelper.AnzeigeName(k).Equals(kategorieName.Trim(), StringComparison.OrdinalIgnoreCase));
            if (nachName != null)
            {
                eindeutig = true;
                return nachName;
            }
        }

        eindeutig = false;
        return string.Empty;
    }

    private static string? VollesPraefix(string kategorie)
    {
        var match = VollPraefixRegex.Match(kategorie);
        return match.Success ? match.Groups[1].Value : null;
    }

    // Datum (ohne Uhrzeit) + Bezeichnung + Betrag identifizieren einen Eintrag
    // eindeutig genug, um wiederholte Importe derselben Datei zu erkennen (gleiche
    // Logik wie in CsvImportService, hier eigenständig gehalten, um diese Datei
    // nicht anzufassen)
    private static string DuplikatSchluessel(Eintrag e) =>
        $"{e.Datum:yyyy-MM-dd}|{e.Bezeichnung.Trim().ToUpperInvariant()}|{e.Betrag:F2}";

    private static string DuplikatSchluessel(ImportZeile z) =>
        $"{z.Datum:yyyy-MM-dd}|{z.Bezeichnung.Trim().ToUpperInvariant()}|{z.Betrag:F2}";
}
