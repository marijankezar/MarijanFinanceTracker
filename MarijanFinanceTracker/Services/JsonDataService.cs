using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;
using MarijanFinanceTracker.Models;

namespace MarijanFinanceTracker.Services;

public class JsonDataService : IDataService
{
    private readonly string _dataFolder;
    private readonly string _backupFolder;
    private readonly string _ausgabenPfad;
    private readonly string _einnahmenPfad;
    private readonly string _settingsPfad;

    public JsonDataService()
    {
        // Daten im AppData-Ordner des Benutzers speichern
        string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        _dataFolder = Path.Combine(appData, "MarijanFinanceTracker", "Data");
        _backupFolder = Path.Combine(appData, "MarijanFinanceTracker", "Backup");

        Directory.CreateDirectory(_dataFolder);
        Directory.CreateDirectory(_backupFolder);

        _ausgabenPfad = Path.Combine(_dataFolder, "ausgaben.json");
        _einnahmenPfad = Path.Combine(_dataFolder, "einnahmen.json");
        _settingsPfad = Path.Combine(_dataFolder, "settings.json");
    }

    public List<Eintrag> LadeAusgaben() => LadeJson<List<Eintrag>>(_ausgabenPfad) ?? [];

    public List<Eintrag> LadeEinnahmen() => LadeJson<List<Eintrag>>(_einnahmenPfad) ?? [];

    public void SpeichereAusgaben(List<Eintrag> eintraege) =>
        SpeichereJson(_ausgabenPfad, eintraege);

    public void SpeichereEinnahmen(List<Eintrag> eintraege) =>
        SpeichereJson(_einnahmenPfad, eintraege);

    public AppSettings LadeSettings() =>
        LadeJson<AppSettings>(_settingsPfad) ?? new AppSettings();

    public void SpeichereSettings(AppSettings settings) =>
        SpeichereJson(_settingsPfad, settings);

    public void ErstelleBackup()
    {
        string zeitstempel = DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss");
        string backupOrdner = Path.Combine(_backupFolder, zeitstempel);
        Directory.CreateDirectory(backupOrdner);

        if (File.Exists(_ausgabenPfad))
            File.Copy(_ausgabenPfad, Path.Combine(backupOrdner, "ausgaben.json"));
        if (File.Exists(_einnahmenPfad))
            File.Copy(_einnahmenPfad, Path.Combine(backupOrdner, "einnahmen.json"));
        if (File.Exists(_settingsPfad))
            File.Copy(_settingsPfad, Path.Combine(backupOrdner, "settings.json"));
    }

    private static T? LadeJson<T>(string pfad)
    {
        if (!File.Exists(pfad)) return default;
        string json = File.ReadAllText(pfad);
        return JsonConvert.DeserializeObject<T>(json);
    }

    private static void SpeichereJson<T>(string pfad, T data)
    {
        string json = JsonConvert.SerializeObject(data, Formatting.Indented);
        File.WriteAllText(pfad, json);
    }
}
