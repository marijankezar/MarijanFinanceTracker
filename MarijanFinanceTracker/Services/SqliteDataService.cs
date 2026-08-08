using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MarijanFinanceTracker.Models;
using Microsoft.EntityFrameworkCore;
using Newtonsoft.Json;

namespace MarijanFinanceTracker.Services;

public class SqliteDataService : IDataService
{
    private readonly string _dbPfad;
    private readonly string _backupFolder;

    public SqliteDataService()
    {
        string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        string dataFolder = Path.Combine(appData, "MarijanFinanceTracker", "Data");
        _backupFolder = Path.Combine(appData, "MarijanFinanceTracker", "Backup");

        Directory.CreateDirectory(dataFolder);
        Directory.CreateDirectory(_backupFolder);

        _dbPfad = Path.Combine(dataFolder, "financetracker.db");
        bool istNeueDatenbank = !File.Exists(_dbPfad);

        using var db = NeuerKontext();
        db.Database.EnsureCreated();

        if (istNeueDatenbank)
            UebernehmeVorhandeneJsonDaten(dataFolder, db);
    }

    // Für Tests: eigene, isolierte DB-Datei statt der echten Produktiv-DB im
    // AppData-Ordner. Keine JSON-Übernahme/Backup-Ordner nötig.
    public SqliteDataService(string dbPfad)
    {
        _dbPfad = dbPfad;
        _backupFolder = Path.Combine(Path.GetDirectoryName(dbPfad) ?? ".", "Backup");

        using var db = NeuerKontext();
        db.Database.EnsureCreated();
    }

    private FinanceDbContext NeuerKontext() => new(_dbPfad);

    public List<Eintrag> LadeAusgaben() => LadeEintraege(EintragTyp.Ausgabe);

    public List<Eintrag> LadeEinnahmen() => LadeEintraege(EintragTyp.Einnahme);

    private List<Eintrag> LadeEintraege(EintragTyp typ)
    {
        using var db = NeuerKontext();
        return db.Eintraege.AsNoTracking().Where(e => e.Typ == typ).ToList();
    }

    public void SpeichereAusgaben(List<Eintrag> eintraege) => Speichern(EintragTyp.Ausgabe, eintraege);

    public void SpeichereEinnahmen(List<Eintrag> eintraege) => Speichern(EintragTyp.Einnahme, eintraege);

    // Gleicht den übergebenen Stand mit der Datenbank ab (Diff statt alles zu löschen
    // und neu einzufügen), damit ein einzelner Eintrag auch bei tausenden Datensätzen
    // ohne vollständigen Tabellen-Rewrite gespeichert wird
    private void Speichern(EintragTyp typ, List<Eintrag> eintraege)
    {
        using var db = NeuerKontext();

        var bestehende = db.Eintraege.Where(e => e.Typ == typ).ToDictionary(e => e.Id);
        var neueIds = eintraege.Select(e => e.Id).ToHashSet();

        foreach (var entfernt in bestehende.Values.Where(e => !neueIds.Contains(e.Id)))
            db.Eintraege.Remove(entfernt);

        foreach (var eintrag in eintraege)
        {
            if (bestehende.TryGetValue(eintrag.Id, out var vorhandener))
                db.Entry(vorhandener).CurrentValues.SetValues(eintrag);
            else
                db.Eintraege.Add(eintrag);
        }

        db.SaveChanges();
    }

    public AppSettings LadeSettings()
    {
        using var db = NeuerKontext();
        var entity = db.Settings.AsNoTracking().FirstOrDefault(s => s.Id == 1);
        if (entity == null) return new AppSettings();

        return new AppSettings
        {
            Theme = entity.Theme,
            Kategorien = JsonConvert.DeserializeObject<List<string>>(entity.KategorienJson) ?? [],
            LoeschPasswortHash = entity.LoeschPasswortHash
        };
    }

    public void SpeichereSettings(AppSettings settings)
    {
        using var db = NeuerKontext();
        var entity = db.Settings.FirstOrDefault(s => s.Id == 1);
        bool istNeu = entity == null;
        entity ??= new SettingsEntity { Id = 1 };

        entity.Theme = settings.Theme;
        entity.KategorienJson = JsonConvert.SerializeObject(settings.Kategorien);
        entity.LoeschPasswortHash = settings.LoeschPasswortHash;

        if (istNeu)
            db.Settings.Add(entity);

        db.SaveChanges();
    }

    public string ErstelleBackup()
    {
        string zeitstempel = DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss");
        string backupOrdner = Path.Combine(_backupFolder, zeitstempel);
        Directory.CreateDirectory(backupOrdner);

        string zielPfad = Path.Combine(backupOrdner, "financetracker.db");
        if (File.Exists(_dbPfad))
            File.Copy(_dbPfad, zielPfad);

        return zielPfad;
    }

    // Einmalige Übernahme der bisherigen JSON-Daten beim allerersten Start mit der
    // neuen SQLite-Datenbank (Umstellung von JsonDataService)
    private static void UebernehmeVorhandeneJsonDaten(string dataFolder, FinanceDbContext db)
    {
        var ausgaben = LadeJson<List<Eintrag>>(Path.Combine(dataFolder, "ausgaben.json")) ?? [];
        var einnahmen = LadeJson<List<Eintrag>>(Path.Combine(dataFolder, "einnahmen.json")) ?? [];
        var settings = LadeJson<AppSettings>(Path.Combine(dataFolder, "settings.json"));

        foreach (var eintrag in ausgaben) eintrag.Typ = EintragTyp.Ausgabe;
        foreach (var eintrag in einnahmen) eintrag.Typ = EintragTyp.Einnahme;

        db.Eintraege.AddRange(ausgaben);
        db.Eintraege.AddRange(einnahmen);

        var standardSettings = new AppSettings();
        db.Settings.Add(new SettingsEntity
        {
            Id = 1,
            Theme = settings?.Theme ?? standardSettings.Theme,
            KategorienJson = JsonConvert.SerializeObject(settings?.Kategorien ?? standardSettings.Kategorien),
            LoeschPasswortHash = settings?.LoeschPasswortHash ?? standardSettings.LoeschPasswortHash
        });

        db.SaveChanges();
    }

    private static T? LadeJson<T>(string pfad)
    {
        if (!File.Exists(pfad)) return default;
        return JsonConvert.DeserializeObject<T>(File.ReadAllText(pfad));
    }
}
