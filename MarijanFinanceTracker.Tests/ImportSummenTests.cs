using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ClosedXML.Excel;
using Microsoft.Data.Sqlite;
using MarijanFinanceTracker.Models;
using MarijanFinanceTracker.Services;
using MarijanFinanceTracker.ViewModels;
using Xunit;

namespace MarijanFinanceTracker.Tests;

// Prüft die zentrale Invariante beider Importwege: die Summe der im Import-Dialog
// ausgewählten Zeilen muss exakt der Summe entsprechen, die danach tatsächlich in
// der Datenbank landet. Läuft gegen eine eigene, temporäre SQLite-Datei - nie
// gegen die echte Produktiv-Datenbank im AppData-Ordner.
public class ImportSummenTests : IDisposable
{
    private readonly List<string> _temporaereDateien = [];
    private readonly string _dbPfad;

    public ImportSummenTests()
    {
        _dbPfad = NeueTempDatei("db");
    }

    public void Dispose()
    {
        // SQLite hält Connections gepoolt offen; ohne das freizugeben schlägt
        // das Löschen der temporären DB-Datei mit IOException fehl
        SqliteConnection.ClearAllPools();

        foreach (var pfad in _temporaereDateien)
        {
            try
            {
                if (File.Exists(pfad)) File.Delete(pfad);
            }
            catch (IOException)
            {
                // Aufräumen ist best-effort - das Testergebnis selbst hängt nicht davon ab
            }
        }
    }

    private string NeueTempDatei(string endung)
    {
        string pfad = Path.Combine(Path.GetTempPath(), $"finanztracker_test_{Guid.NewGuid():N}.{endung}");
        _temporaereDateien.Add(pfad);
        return pfad;
    }

    [Fact]
    public void CsvImport_DatenbankSummeStimmtMitAusgewaehlterImportSummeUeberein()
    {
        string csvPfad = NeueTempDatei("csv");
        File.WriteAllText(csvPfad,
            "Booking Date,Partner Name,Amount (EUR),Partner Iban,Type\n" +
            "2026-03-05,Spar Markt,-23.45,AT000000000000000000,SEPA\n" +
            "2026-03-06,OMV Tankstelle,-55.00,AT000000000000000001,SEPA\n" +
            "2026-03-07,Gehalt,2500.00,AT000000000000000002,SEPA\n");

        IDataService dataService = new SqliteDataService(_dbPfad);
        var kategorien = new List<string> { "1a Lebensmittel", "4b Auto Tank" };

        var gelesen = CsvImportService.LeseCsv(csvPfad, [], kategorien);
        var ausgewaehlt = gelesen.Zeilen.Where(z => z.IstAusgewaehlt).ToList();
        Assert.Equal(3, ausgewaehlt.Count);

        decimal erwarteteAusgaben = ausgewaehlt.Where(z => z.Typ == EintragTyp.Ausgabe).Sum(z => z.Betrag);
        decimal erwarteteEinnahmen = ausgewaehlt.Where(z => z.Typ == EintragTyp.Einnahme).Sum(z => z.Betrag);

        var ausgabenVm = new EintragViewModel(dataService, EintragTyp.Ausgabe);
        var einnahmenVm = new EintragViewModel(dataService, EintragTyp.Einnahme);

        ausgabenVm.ImportEintraege(ausgewaehlt.Where(z => z.Typ == EintragTyp.Ausgabe).Select(z => z.ZuEintrag()).ToList());
        einnahmenVm.ImportEintraege(ausgewaehlt.Where(z => z.Typ == EintragTyp.Einnahme).Select(z => z.ZuEintrag()).ToList());

        Assert.Equal(erwarteteAusgaben, dataService.LadeAusgaben().Sum(e => e.Betrag));
        Assert.Equal(erwarteteEinnahmen, dataService.LadeEinnahmen().Sum(e => e.Betrag));
    }

    [Fact]
    public void ExcelImport_DatenbankSummeStimmtMitAusgewaehlterImportSummeUeberein()
    {
        string xlsxPfad = NeueTempDatei("xlsx");
        ErzeugeTestExcel(xlsxPfad);

        IDataService dataService = new SqliteDataService(_dbPfad);
        var kategorien = new List<string> { "1a Lebensmittel", "4b Auto Tank" };

        var gelesen = ExcelImportService.LeseExcel(xlsxPfad, [], kategorien);
        var ausgewaehlt = gelesen.Zeilen.Where(z => z.IstAusgewaehlt).ToList();
        // Die Zeile mit unbekannter Kategorie (99z) wird - wie ein Duplikat - automatisch
        // abgewählt, statt eine geratene Kategorie zu bekommen; nur die 2 eindeutig
        // zuordenbaren Zeilen bleiben ausgewählt
        Assert.Equal(2, ausgewaehlt.Count);
        Assert.Equal(3, gelesen.Zeilen.Count);
        Assert.True(gelesen.Zeilen.Single(z => !z.IstAusgewaehlt).IstUngueltig);

        decimal erwarteteSumme = ausgewaehlt.Sum(z => z.Betrag);

        var ausgabenVm = new EintragViewModel(dataService, EintragTyp.Ausgabe);
        ausgabenVm.ImportEintraege(ausgewaehlt.Select(z => z.ZuEintrag()).ToList());

        Assert.Equal(erwarteteSumme, dataService.LadeAusgaben().Sum(e => e.Betrag));
    }

    [Fact]
    public void WiederholterImport_ErkennteDuplikateUndVeraendertSummeNicht()
    {
        string csvPfad = NeueTempDatei("csv");
        File.WriteAllText(csvPfad,
            "Booking Date,Partner Name,Amount (EUR),Partner Iban,Type\n" +
            "2026-03-05,Spar Markt,-23.45,AT000000000000000000,SEPA\n");

        IDataService dataService = new SqliteDataService(_dbPfad);
        var kategorien = new List<string> { "1a Lebensmittel" };
        var ausgabenVm = new EintragViewModel(dataService, EintragTyp.Ausgabe);

        // Erster Import: eine Zeile wird übernommen
        var ersterImport = CsvImportService.LeseCsv(csvPfad, [], kategorien);
        var ausgewaehlt1 = ersterImport.Zeilen.Where(z => z.IstAusgewaehlt).ToList();
        ausgabenVm.ImportEintraege(ausgewaehlt1.Select(z => z.ZuEintrag()).ToList());
        decimal summeNachErstemImport = dataService.LadeAusgaben().Sum(e => e.Betrag);

        // Zweiter Import derselben Datei: die Zeile ist jetzt ein bekanntes Duplikat
        // und wird beim Einlesen automatisch abgewählt
        var bekannteEintraege = dataService.LadeAusgaben().Concat(dataService.LadeEinnahmen()).ToList();
        var zweiterImport = CsvImportService.LeseCsv(csvPfad, bekannteEintraege, kategorien);
        var ausgewaehlt2 = zweiterImport.Zeilen.Where(z => z.IstAusgewaehlt).ToList();

        Assert.Empty(ausgewaehlt2);
        Assert.True(zweiterImport.Zeilen.Single().IstDuplikat);

        ausgabenVm.ImportEintraege(ausgewaehlt2.Select(z => z.ZuEintrag()).ToList());
        decimal summeNachZweitemImport = dataService.LadeAusgaben().Sum(e => e.Betrag);

        Assert.Equal(summeNachErstemImport, summeNachZweitemImport);
    }

    private static void ErzeugeTestExcel(string pfad)
    {
        using var wb = new XLWorkbook();
        var ws = wb.Worksheets.Add("Ausgaben");
        ws.Cell(1, 1).Value = "Datum";
        ws.Cell(1, 2).Value = "Bezeichnung";
        ws.Cell(1, 4).Value = "Betrag";
        ws.Cell(1, 5).Value = "Zahlungsart";
        ws.Cell(1, 6).Value = "KatID";
        ws.Cell(1, 7).Value = "UnterID";
        ws.Cell(1, 8).Value = "KatName";

        void Zeile(int r, DateTime d, string bez, double betrag, string f, string g, string h)
        {
            ws.Cell(r, 1).Value = d;
            ws.Cell(r, 2).Value = bez;
            ws.Cell(r, 4).Value = betrag;
            ws.Cell(r, 5).Value = "Karte";
            ws.Cell(r, 6).Value = f;
            ws.Cell(r, 7).Value = g;
            ws.Cell(r, 8).Value = h;
        }

        Zeile(2, new DateTime(2026, 3, 5), "Lebesmittel Spar", 23.45, "1", "a", "Lebensmittel");
        Zeile(3, new DateTime(2026, 3, 6), "Tanksele OMV", 55, "4", "b", "Auto Tank");
        Zeile(4, new DateTime(2026, 3, 9), "Unbekannter Shop", 12.5, "99", "z", "Unbekannt");

        wb.SaveAs(pfad);
    }
}
