# Marijan Finance Tracker

WPF-Desktop-App (.NET 9) für tägliche Einnahmen-/Ausgaben-Verwaltung mit Monats- und Jahresbilanz.

## Features
- Zwei Tabs: Ausgaben / Einnahmen
- Automatisch generiertes Datum & Uhrzeit
- Kategorien verwaltbar (editierbar)
- JSON-Speicherung (spätere PostgreSQL-Migration vorbereitet)
- Dark / Light Mode
- CSV-Export
- Monats- und Jahresbilanz
- Auto-Backup in %APPDATA%\MarijanFinanceTracker\Backup

## Öffnen & Bauen (Windows)
```
dotnet build
dotnet run --project MarijanFinanceTracker/MarijanFinanceTracker.csproj
```

## Struktur
```
MarijanFinanceTracker/
├── Models/          Datenmodelle (Eintrag, Bilanz, AppSettings)
├── Services/        IDataService + JsonDataService + ExportService
├── ViewModels/      MVVM: BaseViewModel, MainViewModel, EintragViewModel
├── Views/           MainWindow, EintragView, EintragDialog, KategorienDialog
├── Themes/          LightTheme.xaml, DarkTheme.xaml
└── Helpers/         RelayCommand
```

## Datenpfad
`%APPDATA%\MarijanFinanceTracker\Data\ausgaben.json`
`%APPDATA%\MarijanFinanceTracker\Data\einnahmen.json`

## PostgreSQL-Migration (später)
Einfach eine neue Klasse `PostgresDataService : IDataService` implementieren
und in `MainWindow.xaml.cs` bei `_dataService = new JsonDataService()` austauschen.
