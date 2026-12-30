<div align="center">

# Finanzübersicht

**Persönliche Finanzverwaltung für iPhone, iPad, Mac und Windows**

[App Store (iPhone, iPad, Mac)](https://apps.apple.com/de/app/id6796250291) · [Downloads für Mac und Windows](https://github.com/Thomas-Menzl-Softwareentwicklung/finanzuebersicht/releases) · [Produktseite](https://thomasmenzl.de/finanzuebersicht/) · [Support](https://finanzuebersicht.thomasmenzl.de)

[![CI](https://github.com/Thomas-Menzl-Softwareentwicklung/finanzuebersicht/actions/workflows/ci.yml/badge.svg)](https://github.com/Thomas-Menzl-Softwareentwicklung/finanzuebersicht/actions/workflows/ci.yml)
[![Pre-Release](https://github.com/Thomas-Menzl-Softwareentwicklung/finanzuebersicht/actions/workflows/prerelease.yml/badge.svg)](https://github.com/Thomas-Menzl-Softwareentwicklung/finanzuebersicht/actions/workflows/prerelease.yml)
[![Release](https://github.com/Thomas-Menzl-Softwareentwicklung/finanzuebersicht/actions/workflows/release.yml/badge.svg)](https://github.com/Thomas-Menzl-Softwareentwicklung/finanzuebersicht/actions/workflows/release.yml)
[![Downloads](https://img.shields.io/github/downloads/Thomas-Menzl-Softwareentwicklung/finanzuebersicht/total)](https://github.com/Thomas-Menzl-Softwareentwicklung/finanzuebersicht/releases)
[![License: GPL-3.0 / Commercial](https://img.shields.io/badge/License-GPL--3.0%20%2F%20Commercial-blue.svg)](LICENSE-COMMERCIAL)
[![.NET 11](https://img.shields.io/badge/.NET-11-blueviolet)](https://dotnet.microsoft.com/download)

</div>

Finanzübersicht ist eine Open‑Source-App, mit der du Einnahmen, Ausgaben, Budgets und Sparziele verwaltest. Die Daten liegen lokal auf deinem Gerät, ohne Bank-Login, Werbung oder Tracking. Wer mehrere Apple-Geräte nutzt, kann sie optional über die eigene **private iCloud** abgleichen.

Technik: .NET 11 und MAUI, MVVM, Clean Architecture. Sprachen: Deutsch, Englisch, Spanisch und Französisch.

## Screenshots

*Aufnahmen mit Demodaten, Dezember 2026 (Versionen 1.29 bis 1.31).*

### Mac

| Dashboard | Transaktionen |
|:---:|:---:|
| ![Dashboard auf dem Mac](docs/screenshots/mac-dashboard.png) | ![Transaktionen auf dem Mac](docs/screenshots/mac-transaktionen.png) |

| Planung mit Fixkosten | Sparziele |
|:---:|:---:|
| ![Planung mit Fixkosten auf dem Mac](docs/screenshots/mac-fixkosten.png) | ![Sparziele auf dem Mac](docs/screenshots/mac-sparziele.png) |

### iPhone

| Dashboard | Transaktionen | Fixkosten | Monatsrückblick |
|:---:|:---:|:---:|:---:|
| ![Dashboard auf dem iPhone](docs/screenshots/iphone-dashboard.png) | ![Transaktionen auf dem iPhone](docs/screenshots/iphone-transaktionen.png) | ![Fixkosten auf dem iPhone](docs/screenshots/iphone-fixkosten.png) | ![Monatsrückblick auf dem iPhone](docs/screenshots/iphone-monatsrueckblick.png) |

### iPad und Windows

| iPad | Windows |
|:---:|:---:|
| <img src="docs/screenshots/ipad-dashboard.png" alt="Dashboard auf dem iPad" width="320"> | <img src="docs/screenshots/windows-transaktionen.png" alt="Transaktionen unter Windows" width="560"> |

## Funktionen

Funktionen mit **(Pro)** gehören im App Store zum einmaligen Pro-Kauf. In den Downloads auf GitHub und in selbst gebauten Versionen sind sie frei, soweit die Plattform sie unterstützt.

**Überblick**

- Dashboard für Monat und Jahr mit Gesamtsaldo, Kontenübersicht, Budgets, Ausgaben nach Kategorie und dem Verlauf der letzten 6 Monate
- **Frei verfügbar:** was nach Budgets und Fixkosten bis Monatsende übrig ist, auch pro Tag
- **Monatsrückblick** mit Sparquote, Budgets und Kategorien im Vergleich zum Vormonat, als Bild teilbar; „Aufgefallen“ mit größter Ausgabe und gestiegenen Preisen (Pro)

**Buchungen und Konten**

- Transaktionen anlegen, suchen, filtern, duplizieren und als Vorlage speichern
- Schnellerfassung für kleine Ausgaben direkt in der App
- Mehrere Konten mit Anfangssaldo und Umbuchungen
- Kategorien mit Icon, Farbe und Monatsbudget
- CSV-Import mit Spaltenzuordnung, Profilen, Auto-Kategorisierung und Duplikat-Erkennung (Pro)

**Planung**

- Daueraufträge mit verschobenen und übersprungenen Terminen
- Fixkosten pro Monat und Jahr, aufgeteilt nach Kategorie
- Cashflow-Vorschau für die nächsten 30 Tage (Pro)
- Verträge mit Laufzeit, Kündigungsfrist und Preisverlauf (Pro)
- Sparziele mit Fortschrittsring und Prognose

**Daten und Sicherheit**

- Backup und Wiederherstellung, ältere Sicherungen werden automatisch übernommen
- Export für die Steuer als CSV nach Zeitraum, Konto und Kategorie (Pro)
- Dark Mode, VoiceOver-Unterstützung auf Apple-Geräten

**Nur auf Apple-Geräten**

- App-Sperre mit Face ID, Touch ID oder Gerätecode
- Mitteilungen für fällige Daueraufträge, den Monatsrückblick und Kündigungsfristen (Kündigungsfristen: Pro)
- Widgets für iPhone und iPad: Schnellerfassung, Frei verfügbar, Sparziel, Budget-Tempo und Sperrbildschirm (Pro)
- iCloud-Sync ab iOS 17 und macOS 14, nur in der App-Store-Version, als Jahresabo unabhängig von Pro

Der kostenlose Tarif im App Store umfasst bis zu 3 Konten, 8 Daueraufträge, 1 Sparziel und 3 Vorlagen. Pro hebt diese Grenzen auf.

## Plattformen

| Plattform | Status |
|-----------|--------|
| iPhone / iPad (ab iOS 15) | ✅ Im [App Store](https://apps.apple.com/de/app/id6796250291) |
| Mac (ab macOS 14, Mac Catalyst) | ✅ Im [App Store](https://apps.apple.com/de/app/id6796250291) und als [Download](https://github.com/Thomas-Menzl-Softwareentwicklung/finanzuebersicht/releases) |
| Windows (ab Windows 10, Version 2004) | 🧪 Als [Download](https://github.com/Thomas-Menzl-Softwareentwicklung/finanzuebersicht/releases) · kaum auf echten Geräten getestet · [Rückmeldungen](https://github.com/Thomas-Menzl-Softwareentwicklung/finanzuebersicht/issues) sind sehr willkommen |

> **Hinweis zu Windows:** Der Windows-Build startet in einem automatischen Test auf GitHub, wurde aber bisher kaum auf echten Windows-Geräten benutzt. Wenn dir etwas auffällt, schreib bitte ein [Issue](https://github.com/Thomas-Menzl-Softwareentwicklung/finanzuebersicht/issues) oder nutze „Rückmeldung senden“ in den Einstellungen der App. Zum Starten muss die [.NET 11 Desktop Runtime (x64)](https://dotnet.microsoft.com/download/dotnet/11.0) installiert sein.

## Voraussetzungen

- [.NET 11 SDK](https://dotnet.microsoft.com/download)
- macOS mit Xcode für iOS- und Mac-Catalyst-Builds
- Optional: Windows + Visual Studio oder Visual Studio Code für Windows-Builds

Installiere benötigte Workloads:

```bash
dotnet workload install maui
```

## Schnellstart

### Für Deutsch-sprechende Entwickler

Siehe [Entwickler-Leitfaden (docs/GUIDE.md)](docs/GUIDE.md) für detaillierte Setup- und Entwicklungsanweisungen.

```bash
git clone https://github.com/Thomas-Menzl-Softwareentwicklung/finanzuebersicht.git
cd finanzuebersicht
dotnet restore
```

Build & Start (Mac Catalyst):

```bash
dotnet build Finanzuebersicht/Finanzuebersicht.csproj -f net11.0-maccatalyst
# Debug-Build kopiert automatisch nach ~/Applications (nicht /Applications — macOS 26+ Dev-Signatur)
open ~/Applications/Finanzübersicht.app

# Tests
dotnet test Finanzuebersicht.Tests
```

### For English Speakers

See [Quick Start (docs/QUICK_START.md)](docs/QUICK_START.md) for a concise guide.

## Projektstruktur (Clean Architecture)

**6 Schichten:**

```
Finanzuebersicht/                  ← MAUI App Entry Point (iOS, macOS, Windows)
├── App.xaml, AppShell.xaml, MauiProgram.cs
├── Controls/                      ← SelectionField (Picker-Workaround Mac Catalyst)

Finanzuebersicht.Presentation/     ← Presentation Layer (MVVM)
├── DependencyInjection/           ← AddPresentationViewModels(...)
├── ViewModels/                    ← DashboardVM, TransactionsVM, etc.
├── Navigation/                    ← Shell Navigation
├── Services/                      ← namespace Finanzuebersicht.Presentation.Services
└── Resources/                     ← Presentation resource helpers (e.g. string keys)

Finanzuebersicht.Application/      ← Use Cases / Application Layer (net11.0)
├── DependencyInjection/           ← AddApplicationUseCases()
└── UseCases/                      ← namespace Finanzuebersicht.Application.UseCases.*

Finanzuebersicht.Infrastructure/   ← DI-Registrierung, Persistenz & Infrastrukturdienste (net11.0)
├── DependencyInjection/           ← AddInfrastructureServices()
└── Services/                      ← SettingsService, BackupService, LocalDataService, *Store.cs

Finanzuebersicht.Core/             ← Domain Layer (Modelle, Geschäftslogik, Services)
├── Models/                        ← namespace Finanzuebersicht.Models
└── Services/                      ← namespace Finanzuebersicht.Core.Services (Interfaces, Domain Services, AppPaths, Migrations)

Finanzuebersicht.Tests/            ← xUnit Tests (net11.0)
└── Testet alle Layer (Application, Infrastructure, Presentation, Core)
```

**Notizen:**
- Views bleiben in `Finanzuebersicht/Views/` (MAUI App)
- Converters bleiben in `Finanzuebersicht/Converters/` (MAUI App)
- ViewModels sind in `Finanzuebersicht.Presentation/ViewModels/`
- `FileLogger` wurde entfernt; Logging läuft über `ILogger<T>`
- Repositories über `I*Repository`-Interfaces; `LocalDataService` orchestriert die JSON-Stores
- `MauiProgram.cs` ist ein schlanker Orchestrator für die layer-spezifischen DI-Extensions

## Lokalisierung & Ressourcen

- UI-Texte in `Finanzuebersicht/Resources/Strings/`: `AppResources.resx` (Englisch, Fallback), `AppResources.de.resx`, `AppResources.es.resx` und `AppResources.fr.resx`
- Schlüssel-Konstanten: `Finanzuebersicht.Presentation/Resources/Strings/ResourceKeys.cs`
- Sprache: Systemsprache oder manuell in den Einstellungen (Deutsch, Englisch, Spanisch, Französisch)

## Dokumentation

| Dokument | Inhalt |
|----------|--------|
| [CHANGELOG.md](CHANGELOG.md) | Versionshistorie |
| [docs/GUIDE.md](docs/GUIDE.md) | Entwickler-Leitfaden (Deutsch): Setup, Architektur, Konventionen |
| [docs/QUICK_START.md](docs/QUICK_START.md) | Quick Start (Englisch) |
| [docs/ROADMAP.md](docs/ROADMAP.md) | Geplante Features und Milestones |
| [docs/APP_STORE.md](docs/APP_STORE.md) | App Store und TestFlight: Builds, Listing und Screenshots |
| [docs/MONETIZATION.md](docs/MONETIZATION.md) | Free / Pro / Sync: Aufteilung der Funktionen |
| [finanzuebersicht-site](https://github.com/Thomas-Menzl-Softwareentwicklung/finanzuebersicht-site) | Support, Datenschutz, Impressum (`finanzuebersicht.thomasmenzl.de`) |
| [docs/CLOUDKIT_SYNC_QA.md](docs/CLOUDKIT_SYNC_QA.md) | iCloud-Sync: Test mit drei Geräten |
| [docs/APP_LOCK_QA.md](docs/APP_LOCK_QA.md) | App-Sperre: Plattformen und Gerätetests |
| [docs/CATEGORIZATION_RULES.md](docs/CATEGORIZATION_RULES.md) | Auto-Kategorisierung beim CSV-Import |
| [docs/RECURRING_UI.md](docs/RECURRING_UI.md) | Dauerauftrag: Instanz verschieben |
| [docs/ARCHITECTURE_CLEAN_CODE_REVIEW.md](docs/ARCHITECTURE_CLEAN_CODE_REVIEW.md) | Historisches Architektur-Review (Mai 2026) |
| [.github/copilot-instructions.md](.github/copilot-instructions.md) | Zentrale AI-/Entwickler-Referenz |

## Versionierung & CI

- Nerdbank.GitVersioning berechnet die Versionsnummer aus `version.json`.
- **Tests** laufen bei jedem Push und Pull Request auf Ubuntu.
- **iOS-Build** läuft bei Pull Requests und Pushes auf `develop` und `main`.
- **Mac- und Windows-Build** laufen in der CI bei Pushes auf `main` und `release/*` oder manuell über Actions, der Mac-Build zusätzlich bei Pull Requests gegen `main`.
- **Windows-Starttest** startet die App auf GitHub mit Demodaten. Er läuft bei Pull Requests, die Windows-Dateien ändern, oder manuell.
- **Pre-Release:** manuell über Actions, „Pre-Release“, mit dem gewünschten Tag (z. B. `v1.2.0-beta.1`).
- **Release:** Ein Tag `v*` baut die Mac- und die Windows-Version und hängt beide ZIP-Dateien an das GitHub-Release.

## Mitmachen

Arbeite auf Feature-Branches und öffne Pull Requests gegen **`develop`**:

```bash
git checkout -b feature/mein-feature
```

Nach einem Release wird `develop` per PR in `main` übernommen. `main` ist geschützt und zeigt den zuletzt veröffentlichten Stand.

## Lizenz

Finanzübersicht nutzt **Dual Licensing** (Copyright © 2026 Thomas Menzl Softwareentwicklung):

| Nutzung | Lizenz |
|---------|--------|
| Quellcode ansehen, selbst bauen, verändern und unter denselben Bedingungen weitergeben | [GPL-3.0](LICENSE) |
| Proprietäre / Store-Distribution (z. B. App Store oder Google Play), verkaufte Binaries ohne GPL-Auflagen für diese Distribution | Nur mit gesonderter [kommerzieller Lizenz](LICENSE-COMMERCIAL) durch den Rechteinhaber |

Kurz: Der Code ist einsehbar und baubar (Transparenz und Vertrauen). Geschlossene Weitergabe oder Store-Verkauf durch Dritte ohne Genehmigung ist nicht erlaubt. Name und Marke „Finanzübersicht“ bleiben geschützt.
