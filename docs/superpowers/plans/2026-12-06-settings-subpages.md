# Einstellungen mit Unterseiten (1.28, Paket 1) Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Die 550 Zeilen lange `SettingsPage.xaml` wird zu einer gegliederten Liste mit Unterseiten, wie im Screen-Entwurf „Einstellungen“.

**Architecture:** Die Hauptseite zeigt Zeilen mit aktuellem Wert und Pfeil. Darstellung, Sprache und Währung wählt man per Action Sheet direkt auf der Hauptseite. App-Sperre, Daten und Backup, Pro und Käufe, Widgets und Über die App werden eigene Seiten mit eigener Shell-Route unter `SettingsPage`. Jede Unterseite bekommt ihr bestehendes Sub-ViewModel aus `ViewModels/Settings` per DI. Die Hauptseite lädt ihre Zusammenfassungen in `OnAppearing` neu.

**Tech Stack:** .NET 10, MAUI, CommunityToolkit.Mvvm, xUnit, NSubstitute.

**Spec:** Doc „Plan 1.28 und 1.29“ (https://claude.ai/artifact/WDk1czmsDveWaawrKpUduR), Paket 1. Screen-Entwurf: https://claude.ai/artifact/9q7rrtVc8ecDJu2VQczfkH, Screens `Einstellungen`, `AppSperre`, `DatenBackup`, `Kaeufe`.

## Global Constraints

- PR gegen `develop`, .NET 10 (kein .NET 11).
- Jeder neue Text in `AppResources.resx` (EN), `.de`, `.es`, `.fr` plus Konstante in `ResourceKeys.cs`.
- Test-Schalter für Pro und Sync nur in Debug-Builds (bereits über `AreLicenseStubsVisible`, bleibt so).
- App-Sperre ohne Speichern-Knopf: Jede Änderung wird sofort übernommen, die App fragt dabei nach Face ID.
- Zeile „Mitteilungen“ kommt erst mit Paket 5, Pro-Übersicht („Was ist in Pro enthalten?“) mit Paket 2.
- Widgets-Zeile nur auf dem iPhone (`DesktopChrome.IsPhone`), wie bisher die Widget-Karte.

## Struktur der Hauptseite

| Gruppe | Zeile | Wert rechts | Ziel |
| --- | --- | --- | --- |
| (oben) | Pro und Käufe, Untertitel `License.TierLabel` | | `SettingsPurchasesPage` |
| Allgemein | Darstellung | System / Hell / Dunkel | Action Sheet |
| Allgemein | Sprache | aktuelle Sprache | Action Sheet |
| Allgemein | Währung | EUR / CHF / USD / GBP | Action Sheet |
| Funktionen (nur iPhone) | Widgets, Badge PRO wenn kein Pro | | `SettingsWidgetsPage` |
| Sicherheit und Daten | App-Sperre | `AppLock.SummaryText` | `SettingsAppLockPage` |
| Sicherheit und Daten | Daten und Backup | `Backup.LastBackupInfo` | `SettingsDataPage` |
| Sicherheit und Daten | iCloud-Sync (nur wenn `License.ShowCloudSyncControls` oder `CanBuySync`) | An / Aus | `SettingsPurchasesPage` |
| Hilfe und Info | Einrichtung wiederholen | | `ShowOnboardingAgainCommand` |
| Hilfe und Info | Sprache vorschlagen | | `Appearance.RequestAdditionalLanguageCommand` |
| Hilfe und Info | Über die App | `About.AppVersion` | `SettingsAboutPage` |

Inhalte der Unterseiten: die bisherigen Karten, umgezogen. `SettingsDataPage` = Karten Speicherort + Backup. `SettingsPurchasesPage` = Lizenz-Karte inklusive Sync-Schalter, Rechtslinks und Debug-Schaltern (Überschrift „Nur in Debug-Builds“). `SettingsWidgetsPage` = Widget-Karte inklusive `OnWidgetPresetsSaveClicked`. `SettingsAboutPage` = Über-Karte.

## Review Focus

1. App-Sperre: Face ID abgebrochen → Schalter springt zurück, und dieses Zurückspringen löst kein zweites Speichern aus.
2. App-Sperre: `Load` setzt `IsEnabled`/`SelectedDelaySeconds`, das darf nichts speichern.
3. Sprache per Action Sheet gewechselt → Werte auf der Hauptseite (z. B. „Hell“) erscheinen in der neuen Sprache.
4. Action Sheet abgebrochen (Rückgabe `null` oder Abbrechen-Text) → nichts ändert sich.
5. Mac: Einstellungen über die Toolbar öffnen, während eine Unterseite offen ist → keine zweite Hauptseite auf dem Stapel.

---

### Task 1: Action Sheet und Auswahl für Darstellung, Sprache, Währung

**Files:**
- Modify: `Finanzuebersicht.Presentation/Services/IDialogService.cs`
- Modify: `Finanzuebersicht/Services/Dialogs/ShellDialogService.cs`
- Modify: `Finanzuebersicht.Presentation/ViewModels/Settings/AppearanceViewModel.cs`
- Test: `Finanzuebersicht.Tests/ViewModels/Settings/AppearanceViewModelTests.cs`

**Interfaces:**
- Produces: `Task<string?> IDialogService.ShowActionSheetAsync(string title, string cancel, params string[] options)`; in `AppearanceViewModel`: `string ThemeLabel`, `string LanguageLabel`, `string CurrencyLabel`, `IAsyncRelayCommand ChooseThemeCommand`, `ChooseLanguageCommand`, `ChooseCurrencyCommand`; `void RefreshLabels()`.

- [ ] **Step 1: Failing tests** in `AppearanceViewModelTests`:
  - `ChooseTheme_PickedDark_SetsIndex2AndLabel`: Dialog liefert `ResourceKeys.Btn_Dunkel` → `SelectedThemeIndex == 2`, `ThemeLabel == "Btn_Dunkel"` (Lokalisierung liefert Key zurück).
  - `ChooseTheme_Cancelled_KeepsIndex`: Dialog liefert `null` → Index unverändert.
  - `ChooseCurrency_PickedChf_SetsIndex1`.
  - `LanguageLabel_FollowsSelectedLanguageIndex`: nach `SetLanguageCommand("2")` ist `LanguageLabel == "Stn_SpracheEnglisch"`.
- [ ] **Step 2:** `dotnet test Finanzuebersicht.Tests --filter AppearanceViewModelTests` → FAIL (Member fehlen).
- [ ] **Step 3:** Implementieren. Optionen in Index-Reihenfolge aus den bestehenden Keys (`Btn_System/Btn_Hell/Btn_Dunkel`, `Stn_Sprache*`, `Stn_Currency*`); gewählter Text → Index → bestehende `Set*Command`. Labels per `OnSelected*IndexChanged` aktualisieren; `RefreshLabels()` für Sprachwechsel. Titel: `Lbl_Darstellung`, `Lbl_Sprache`, `Lbl_Anzeigewaehrung`; Abbrechen: `Btn_Abbrechen` (falls nicht vorhanden, anlegen). `ShellDialogService`: `Shell.Current.DisplayActionSheetAsync(title, cancel, null, options)` auf dem Main Thread.
- [ ] **Step 4:** Tests → PASS.
- [ ] **Step 5:** Commit `✨ feat(settings): Auswahl per Action Sheet für Darstellung, Sprache, Währung`.

### Task 2: App-Sperre übernimmt Änderungen sofort

**Files:**
- Modify: `Finanzuebersicht.Presentation/ViewModels/Settings/AppLockViewModel.cs`
- Test: `Finanzuebersicht.Tests/ViewModels/Settings/AppLockViewModelTests.cs`

**Interfaces:**
- Produces: `string SummaryText` (Aus: `AppLock_SummaryOff`; Ein: `AppLock_SummaryOn` mit `{0}` = Name der Verzögerung). `ApplyCommand` bleibt intern nutzbar, wird aber aus den Property-Änderungen ausgelöst.

- [ ] **Step 1: Failing tests:**
  - `Load_DoesNotSave`: nach `LoadCommand` ist `store.Saves == 0`.
  - `TogglingEnabled_AfterLoad_SavesOnce`: `IsEnabled = true`, auf Apply warten → `store.Saves == 1`, Store enthält `Enabled == true`.
  - `ChangingDelay_AfterLoad_Saves`: `SelectedDelaySeconds = 60` → Store hat `DelaySeconds == 60`.
  - `CancelledAuthentication_RevertsWithoutSecondSave`: Ergebnis `Cancelled`, `IsEnabled = true` → `IsEnabled == false`, `store.Saves == 0`, keine Endlosschleife.
  - `SummaryText_ReflectsState`: aus → `"AppLock_SummaryOff"`; ein mit 60 s → enthält `"AppLock_OneMinute"`.
- [ ] **Step 2:** Tests → FAIL.
- [ ] **Step 3:** Ein `_suppressApply`-Flag, gesetzt während `Load` und beim Zurücksetzen in `Apply`. `OnIsEnabledChanged`/`OnSelectedDelaySecondsChanged` starten `ApplyCommand` nur, wenn geladen und nicht unterdrückt. Für Tests den laufenden Apply-Task über `ApplyCommand.ExecutionTask` abwarten. Bestehende Tests mit explizitem `ApplyCommand` anpassen.
- [ ] **Step 4:** Tests → PASS.
- [ ] **Step 5:** Commit `✨ feat(app-lock): Änderungen ohne Speichern-Knopf übernehmen`.

### Task 3: Routen, Unterseiten und Navigation

**Files:**
- Modify: `Finanzuebersicht.Presentation/Navigation/Routes.cs`
- Modify: `Finanzuebersicht.Presentation/ViewModels/SettingsViewModel.cs`
- Create: `Finanzuebersicht/Views/Settings/SettingsAppLockPage.xaml(.cs)`, `SettingsDataPage`, `SettingsPurchasesPage`, `SettingsWidgetsPage`, `SettingsAboutPage`
- Modify: `Finanzuebersicht/AppShell.xaml.cs` (Routen), `Finanzuebersicht/MauiProgram.cs` (Transient-Registrierung)
- Test: `Finanzuebersicht.Tests/ViewModels/Settings/SettingsViewModelTests.cs` (neu), `Finanzuebersicht.Tests/Views/SettingsPageResourceTests.cs`

**Interfaces:**
- Produces: `Routes.SettingsAppLock = "SettingsAppLockPage"`, `SettingsData = "SettingsDataPage"`, `SettingsPurchases = "SettingsPurchasesPage"`, `SettingsWidgets = "SettingsWidgetsPage"`, `SettingsAbout = "SettingsAboutPage"`. In `SettingsViewModel`: `OpenAppLockCommand`, `OpenDataCommand`, `OpenPurchasesCommand`, `OpenWidgetsCommand`, `OpenAboutCommand`, je `navigationService.GoToAsync(<Route>)`.
- Unterseiten: Konstruktor nimmt das jeweilige Sub-ViewModel (`AppLockViewModel`, `BackupViewModel` + `StorageViewModel` über ein kleines `SettingsDataViewModel(BackupViewModel Backup, StorageViewModel Storage)`, `LicenseViewModel`, `QuickExpenseWidgetPresetsViewModel`, `AboutViewModel`); Laden in `OnAppearing` wie bisher in `SettingsPage.OnAppearing`.

- [ ] **Step 1: Failing tests:** `SettingsViewModelTests.Open<X>_NavigatesTo<Route>` für alle fünf Befehle (NSubstitute auf `INavigationService`). `SettingsPageResourceTests` auf alle XAML-Dateien unter `Views/Settings` plus `SettingsPage.xaml` erweitern (Theory über Dateinamen).
- [ ] **Step 2:** Tests → FAIL.
- [ ] **Step 3:** Routen, Befehle, Seiten (Karten aus `SettingsPage.xaml` verschieben, App-Sperre ohne Speichern-Knopf, Daten-Seite gruppiert wie Entwurf `DatenBackup`, Käufe-Seite wie Entwurf `Kaeufe`), Registrierung.
- [ ] **Step 4:** Tests → PASS; `dotnet build Finanzuebersicht/Finanzuebersicht.csproj -f net10.0-maccatalyst` ohne Fehler.
- [ ] **Step 5:** Commit `♻️ refactor(settings): Unterseiten für App-Sperre, Daten, Käufe, Widgets und Über`.

### Task 4: Hauptseite als gegliederte Liste

**Files:**
- Modify: `Finanzuebersicht/Views/SettingsPage.xaml(.cs)`
- Modify: `Finanzuebersicht/Resources/Strings/AppResources*.resx` (4 Dateien), `Finanzuebersicht.Presentation/Resources/Strings/ResourceKeys.cs`
- Test: bestehender resx-Paritätstest (falls keiner existiert: `ResourceParityTests` – jeder Key in EN existiert in DE/ES/FR)

**Interfaces:**
- Consumes: alles aus Task 1–3.
- Neue Keys: `Stn_GroupGeneral` (Allgemein), `Stn_GroupFeatures` (Funktionen), `Stn_GroupSecurityData` (Sicherheit und Daten), `Stn_GroupHelpInfo` (Hilfe und Info), `Stn_ProAndPurchases` (Pro und Käufe), `Stn_DataAndBackup` (Daten und Backup), `Stn_Widgets`, `Stn_AboutApp` (Über die App), `Stn_SuggestLanguage` (Sprache vorschlagen), `Stn_DebugOnly` (Nur in Debug-Builds), `AppLock_SummaryOff` (Aus), `AppLock_SummaryOn` (Ein, {0}), `Sync_On` / `Sync_Off`.

- [ ] **Step 1:** Paritätstest laufen lassen bzw. anlegen; nach Hinzufügen der Keys nur in EN → FAIL.
- [ ] **Step 2:** Übersetzungen DE/ES/FR ergänzen → PASS.
- [ ] **Step 3:** Hauptseite bauen: eine wiederverwendbare Zeile als `ControlTemplate` oder kleines `SettingsRow`-Control in `Controls/` (Icon optional, Titel, Wert, Pfeil, `Command`), Gruppen als abgerundete Karten mit Überschrift in Großbuchstaben. `OnAppearing`: `AppLock.Load`, `License.InitializeAsync`, `Backup`-Info aktualisieren; bei Sprachwechsel `Appearance.RefreshLabels()` und `AppLock.RefreshLocalizedStrings()`.
- [ ] **Step 4:** `dotnet test` komplett grün; Mac-Build grün.
- [ ] **Step 5:** Commit `✨ feat(settings): Hauptseite als gegliederte Liste`.

### Task 5: Mac-Toolbar und Prüfung in der App

**Files:**
- Modify: `Finanzuebersicht/AppShell.xaml.cs` (`OpenSettingsAsync`)

- [ ] **Step 1:** `OpenSettingsAsync`: Steht im Pfad bereits `/SettingsPage/`, zurück zur Hauptseite navigieren (`..` bis `SettingsPage` bzw. `PopToRootAsync` des aktuellen Stapels + Push), sonst wie bisher.
- [ ] **Step 2:** App im iOS-Simulator und als Mac-App starten: jede Zeile öffnen, App-Sperre umschalten, Sprache wechseln, zurück. Screenshots von Hauptseite und jeder Unterseite (hell + dunkel).
- [ ] **Step 3:** Screenshot-Szene `settings` zeigt die neue Hauptseite (`ScreenshotDemoBootstrap` unverändert, Store-Screenshots erneuern wir in Paket 7).
- [ ] **Step 4:** Commit `🐛 fix(mac): Einstellungen nicht doppelt öffnen`; Push, Draft-PR gegen `develop`.

Hinweis für Paket 7: `fastlane/metadata/review_information/notes.txt` nennt „Settings → License“ und „Settings → iCloud Sync“. Die Pfade werden dann „Settings → Pro & Purchases“.
