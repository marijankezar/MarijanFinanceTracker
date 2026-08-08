using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using ClosedXML.Excel;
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

        using var workbook = new XLWorkbook(dateipfad);
        var worksheet = workbook.Worksheets.FirstOrDefault(w =>
            w.Name.Equals(TabName, StringComparison.OrdinalIgnoreCase));

        if (worksheet == null)
        {
            ergebnis.Fehler.Add($"Das Tabellenblatt \"{TabName}\" wurde in der Datei nicht gefunden.");
            return ergebnis;
        }

        // Nicht jede Datei hat eine Kopfzeile (gewachsene Tabellen beginnen teils
        // direkt mit Daten in Zeile 1). Nur überspringen, wenn Spalte A der ersten
        // genutzten Zeile kein gültiges Datum enthält - dann ist es eine Kopfzeile.
        var alleZeilen = worksheet.RowsUsed().ToList();
        var datenzeilen = alleZeilen.Count > 0 && !TryLeseDatum(alleZeilen[0].Cell(1), out _)
            ? alleZeilen.Skip(1).ToList()
            : alleZeilen;

        foreach (var row in datenzeilen)
        {
            int zeilenNummer = row.RowNumber();
            try
            {
                if (!TryLeseDatum(row.Cell(1), out var datum))
                {
                    ergebnis.Fehler.Add($"Zeile {zeilenNummer}: Datum fehlt oder konnte nicht gelesen werden.");
                    continue;
                }

                string bezeichnung = row.Cell(2).GetString().Trim();
                string zusatzInfo = row.Cell(3).GetString().Trim();

                if (!TryLeseBetrag(row.Cell(4), out var betrag))
                {
                    ergebnis.Fehler.Add($"Zeile {zeilenNummer}: Betrag fehlt oder konnte nicht gelesen werden.");
                    continue;
                }

                string zahlungsart = row.Cell(5).GetString().Trim();
                string kategorieId = row.Cell(6).GetString().Trim();
                string unterId = row.Cell(7).GetString().Trim();
                string kategorieName = row.Cell(8).GetString().Trim();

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

    private static bool TryLeseDatum(IXLCell zelle, out DateTime datum)
    {
        if (zelle.TryGetValue(out datum)) return true;

        string roh = zelle.GetString();
        if (!string.IsNullOrWhiteSpace(roh) &&
            DateTime.TryParse(roh, CultureInfo.GetCultureInfo("de-DE"), DateTimeStyles.None, out datum))
            return true;

        datum = default;
        return false;
    }

    private static bool TryLeseBetrag(IXLCell zelle, out decimal betrag)
    {
        if (zelle.TryGetValue(out betrag)) return true;

        string roh = zelle.GetString();
        if (!string.IsNullOrWhiteSpace(roh) &&
            decimal.TryParse(roh.Replace(",", "."), NumberStyles.Any, CultureInfo.InvariantCulture, out betrag))
            return true;

        betrag = 0;
        return false;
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
