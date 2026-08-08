using System.Collections.Generic;
using MarijanFinanceTracker.Models;

namespace MarijanFinanceTracker.Services;

// Abstraktion für spätere PostgreSQL-Migration
public interface IDataService
{
    List<Eintrag> LadeAusgaben();
    List<Eintrag> LadeEinnahmen();
    void SpeichereAusgaben(List<Eintrag> eintraege);
    void SpeichereEinnahmen(List<Eintrag> eintraege);
    AppSettings LadeSettings();
    void SpeichereSettings(AppSettings settings);
    // Gibt den Pfad der erstellten Sicherungsdatei zurück, damit die UI eine
    // eindeutige Bestätigung anzeigen kann
    string ErstelleBackup();
}
