using System.Collections.Generic;
using MarijanFinanceTracker.Helpers;
using Newtonsoft.Json;

namespace MarijanFinanceTracker.Models;

public class AppSettings
{
    public string Theme { get; set; } = "Light";

    // Replace verhindert, dass Newtonsoft die geladenen Kategorien an die
    // Default-Liste anhängt statt sie zu ersetzen
    [JsonProperty(ObjectCreationHandling = ObjectCreationHandling.Replace)]
    public List<string> Kategorien { get; set; } =
    [
        "1a Lebensmittel",
        "1b Lebensmittel Restaurant",
        "1c Lebensmittel Sonstiges",

        "2a Merkur Krankenversicherung",
        "2b Uniqa Private Krankenversicherung",
        "2c Uniqa KFZ Versicherung",
        "2d Uniqa Unfall Einzelunf.",
        "2e Uniqa Leben",
        "2f HDI Singelrechtschutz",
        "2g Alpenverein Sektion Klagenfurt",
        "2h ÖAMTC Schutzbrief",
        "2i KGKK",
        "2j Fonds",
        "2k Sparverein",

        "4a Auto Versicherung",
        "4b Auto Tank",
        "4c Auto Wartung",
        "4d Auto Verschleiß",
        "4e Auto Pflege",
        "4f Auto Reparatur",
        "4g Auto Strafe",
        "4h Auto Anschaffung",
        "4i Auto Vignette Maut",
        "4j Auto Sonstiges Gebühren",

        "6a Textilien Freizeit",
        "6b Textilien Sport",
        "6c Sport Utensilien",

        "8a Sport Läufe",
        "8b Sport Mitgliedsbeitrag",
        "8c Sport Ausflüge",
        "8d Sport Fitnesscenter",
        "9e Sport Sonstiges",
        "9f Sport Anschaffung",

        "10a Friseur",
        "10b Health Care Wellnes",
        "10c Health Care Utensilien",
        "10d Health Care Brille",
        "10e Health Care Apotheke Medikamente",
        "10f Health Care Sportuntersuchung",
        "10g Health Care Pflege Utensilien",
        "11h Urlaub Ausflug",

        "11a Handy",
        "11b Handy Zubehör",
        "11c Handy Vertrag",
        "11d Handy Zusatzkosten",

        "12a Elektro Geräte",
        "12b Werkzeug",

        "14a Kontoführung",
        "14b Lotto",
        "14c Gewinnspiele",
        "14d Internet Gesc",
        "14e Sonstige Utensilien",
        "14f Geschenke",

        "20a Wohnung Miete",
        "20b Wohnung Strom",
        "20c Wohnung Wärme",
        "20d Wohnung Versicherung",
        "20e Wohnung Wlan",
        "20f Wohnung Einrichtung Möbel",
        "20g Wohnung Sonstiges",
        "20h Wohnung GIS Haushaltsabgabe",
        "20i Wohnung Garage",

        "22a Kirche"
    ];

    // Schützt das Löschen von Einträgen; Standardwert "1234", im Einstellungen-Tab änderbar
    public string LoeschPasswortHash { get; set; } = PasswortHelper.Hash("1234");
}
