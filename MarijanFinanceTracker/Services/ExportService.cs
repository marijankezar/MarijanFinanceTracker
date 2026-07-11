using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using MarijanFinanceTracker.Models;

namespace MarijanFinanceTracker.Services;

public static class ExportService
{
    public static void ExportiereCsv(List<Eintrag> eintraege, string dateipfad)
    {
        var sb = new StringBuilder();
        sb.AppendLine("Datum;Uhrzeit;Typ;Bezeichnung;Betrag (EUR);Kategorie");

        foreach (var e in eintraege)
        {
            string zeile = string.Join(";",
                e.DatumFormatiert,
                e.UhrzeitFormatiert,
                e.Typ.ToString(),
                $"\"{e.Bezeichnung}\"",
                e.Betrag.ToString("F2"),
                e.Kategorie
            );
            sb.AppendLine(zeile);
        }

        File.WriteAllText(dateipfad, sb.ToString(), Encoding.UTF8);
    }

    public static List<Bilanz> BerechneMonatsbilanzen(
        List<Eintrag> ausgaben, List<Eintrag> einnahmen, int jahr)
    {
        var bilanzen = new List<Bilanz>();

        for (int monat = 1; monat <= 12; monat++)
        {
            var bilanz = new Bilanz
            {
                Jahr = jahr,
                Monat = monat,
                GesamtEinnahmen = SummiereNachMonat(einnahmen, jahr, monat),
                GesamtAusgaben = SummiereNachMonat(ausgaben, jahr, monat)
            };
            bilanzen.Add(bilanz);
        }

        return bilanzen;
    }

    public static Bilanz BerechneJahresbilanz(
        List<Eintrag> ausgaben, List<Eintrag> einnahmen, int jahr)
    {
        return new Bilanz
        {
            Jahr = jahr,
            Monat = null,
            GesamtEinnahmen = SummiereNachJahr(einnahmen, jahr),
            GesamtAusgaben = SummiereNachJahr(ausgaben, jahr)
        };
    }

    private static decimal SummiereNachMonat(List<Eintrag> eintraege, int jahr, int monat)
    {
        decimal summe = 0;
        foreach (var e in eintraege)
            if (e.Datum.Year == jahr && e.Datum.Month == monat)
                summe += e.Betrag;
        return summe;
    }

    private static decimal SummiereNachJahr(List<Eintrag> eintraege, int jahr)
    {
        decimal summe = 0;
        foreach (var e in eintraege)
            if (e.Datum.Year == jahr)
                summe += e.Betrag;
        return summe;
    }
}
