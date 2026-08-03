using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using CsvHelper;
using CsvHelper.Configuration;
using MarijanFinanceTracker.Helpers;
using MarijanFinanceTracker.Models;

namespace MarijanFinanceTracker.Services;

// Ergebnis eines CSV-Imports: erfolgreich gelesene Zeilen sowie Hinweise zu
// Zeilen, die nicht gelesen werden konnten (z.B. fehlender Betrag)
public class CsvImportErgebnis
{
    public List<ImportZeile> Zeilen { get; } = [];
    public List<string> Fehler { get; } = [];
}

public static class CsvImportService
{
    // Kontoauszüge haben keine Uhrzeitspalte; für neue Einträge wird
    // standardmäßig 06:00 Uhr angenommen
    private static readonly TimeSpan StandardUhrzeit = new(6, 0, 0);

    public static CsvImportErgebnis LeseCsv(
        string dateipfad,
        List<Eintrag> bekannteEintraege,
        List<string> verfuegbareKategorien)
    {
        var ergebnis = new CsvImportErgebnis();

        var verlaufIndex = bekannteEintraege
            .Where(e => !string.IsNullOrWhiteSpace(e.Bezeichnung))
            .GroupBy(e => e.Bezeichnung.Trim(), StringComparer.OrdinalIgnoreCase)
            .ToDictionary(
                g => g.Key,
                g => g.GroupBy(e => e.Kategorie).OrderByDescending(kg => kg.Count()).First().Key,
                StringComparer.OrdinalIgnoreCase);

        var vorhandeneSchluessel = bekannteEintraege
            .Select(DuplikatSchluessel)
            .ToHashSet();

        string standardKategorie = verfuegbareKategorien.FirstOrDefault() ?? string.Empty;

        var config = new CsvConfiguration(CultureInfo.InvariantCulture)
        {
            HasHeaderRecord = true,
            MissingFieldFound = null,
            BadDataFound = null,
        };

        using var reader = new StreamReader(dateipfad);
        using var csv = new CsvReader(reader, config);

        if (!csv.Read() || !csv.ReadHeader())
        {
            ergebnis.Fehler.Add("Die Datei enthält keine gültige Kopfzeile.");
            return ergebnis;
        }

        int zeilenNummer = 1;
        while (csv.Read())
        {
            zeilenNummer++;
            try
            {
                string? datumRoh = csv.GetField("Booking Date");
                string? partnerName = csv.GetField("Partner Name");
                string? betragRoh = csv.GetField("Amount (EUR)");
                string? partnerIban = csv.GetField("Partner Iban");
                string? typRoh = csv.GetField("Type");

                if (string.IsNullOrWhiteSpace(datumRoh) || string.IsNullOrWhiteSpace(betragRoh))
                {
                    ergebnis.Fehler.Add($"Zeile {zeilenNummer}: Datum oder Betrag fehlt, wurde übersprungen.");
                    continue;
                }

                if (!DateTime.TryParse(datumRoh, CultureInfo.InvariantCulture,
                    DateTimeStyles.None, out var datum))
                {
                    ergebnis.Fehler.Add($"Zeile {zeilenNummer}: Datum \"{datumRoh}\" konnte nicht gelesen werden.");
                    continue;
                }

                if (!decimal.TryParse(betragRoh, NumberStyles.Any,
                    CultureInfo.InvariantCulture, out var betrag))
                {
                    ergebnis.Fehler.Add($"Zeile {zeilenNummer}: Betrag \"{betragRoh}\" konnte nicht gelesen werden.");
                    continue;
                }

                string bezeichnung = string.IsNullOrWhiteSpace(partnerName)
                    ? "(ohne Bezeichnung)"
                    : partnerName.Trim();

                var zeile = new ImportZeile
                {
                    Datum = datum.Date + StandardUhrzeit,
                    Bezeichnung = bezeichnung,
                    Typ = betrag < 0 ? EintragTyp.Ausgabe : EintragTyp.Einnahme,
                    Kategorie = verlaufIndex.TryGetValue(bezeichnung, out var bekannteKategorie)
                        ? bekannteKategorie
                        : standardKategorie,
                    PartnerIban = partnerIban ?? string.Empty,
                    ZahlungsreferenzOderTyp = typRoh ?? string.Empty,
                    IstAusgewaehlt = true,
                };
                zeile.SetzeBetrag(Math.Abs(betrag));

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

    // Datum (ohne Uhrzeit) + Bezeichnung + Betrag identifizieren einen Eintrag
    // eindeutig genug, um wiederholte Importe desselben Kontoauszugs zu erkennen
    private static string DuplikatSchluessel(Eintrag e) =>
        $"{e.Datum:yyyy-MM-dd}|{e.Bezeichnung.Trim().ToUpperInvariant()}|{e.Betrag:F2}";

    private static string DuplikatSchluessel(ImportZeile z) =>
        $"{z.Datum:yyyy-MM-dd}|{z.Bezeichnung.Trim().ToUpperInvariant()}|{z.Betrag:F2}";
}
