# Pro-Übersicht-Blatt (1.28, Paket 2) Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Ein Blatt zeigt alle Pro-Funktionen mit Kaufknopf. Es ersetzt die Meldungen „erfordert Pro“ und „Free-Limit erreicht“, ist aus den Einstellungen erreichbar und erscheint einmal am Ende des Onboardings, rein informativ.

**Architecture:** `ProOverviewViewModel` (Presentation) baut die Funktionsliste, lädt den Preis über den vorhandenen `LicenseBillingCoordinator` und kauft bzw. stellt wieder her. `IProOverviewService.ShowAsync(ProOverviewRequest)` öffnet das Blatt. Die MAUI-Seite `ProOverviewPage` wird als Modal gezeigt: PageSheet auf iOS, FormSheet-Dialog auf dem Mac, wie die Anlege-Blätter (`CreateFormSheetPresentation`). Jede Pro-Sperre ruft statt eines Alerts den Dienst auf, mit einem Anlass-Satz („Du nutzt 3 von 3 Konten in Free.“).

**Tech Stack:** .NET 10, MAUI, CommunityToolkit.Mvvm, xUnit, NSubstitute.

**Spec:** Doc „Plan 1.28 und 1.29“ (https://claude.ai/artifact/WDk1czmsDveWaawrKpUduR), Paket 2 und Entscheidungen vom 03.12. Screen-Entwurf `ProUebersicht` in https://claude.ai/artifact/9q7rrtVc8ecDJu2VQczfkH.

**Basis:** Branch `claude/pro-overview` auf `claude/settings-subpages` (PR #446). Der PR geht gegen `develop`, sobald #446 gemergt ist; bis dahin als Entwurf.

## Global Constraints

- PR gegen `develop`, .NET 10.
- Jeder neue Text in `AppResources.resx` (EN), `.de`, `.es`, `.fr` plus Konstante in `ResourceKeys.cs`.
- Preise kommen aus StoreKit (`LicenseBillingCoordinator.LoadProductPricesAsync`); kein fest eingetragener Preis.
- Onboarding: kein Drängen. „Weiter“ ist gleichwertig zum Kaufknopf (gleiche Größe, gleiches Gewicht).
- Das Blatt zeigt nur, was es in 1.28 gibt. Widgets, Fixkosten-Hinweise und „Aufgefallen“ (1.29) kommen erst mit 1.29 in die Liste. Monatsrückblick ist Free und steht nicht drin.
- Direct-Builds und Pro-Nutzer sehen keinen Kaufknopf.

## Inhalt des Blatts

| Bereich | Inhalt |
| --- | --- |
| Kopf | Markenlogo, „Finanzübersicht Pro“, „Einmal kaufen, für immer behalten. Kein Abo.“ |
| Anlass (optional) | Ein Satz zum auslösenden Limit oder zur Funktion |
| Funktionen | 30-Tage-Cashflow-Vorschau · CSV-Import vom Kontoauszug · Schnellerfassung per Widget (iPhone und iPad) · Ohne Limits (Free: 3 Konten, 8 Daueraufträge, 1 Sparziel, 3 Vorlagen; Zahlen aus `FreeTierLimits`) |
| Unten | Kaufknopf „Einmalig freischalten · {Preis}“ (ohne Preis: „Pro freischalten“), „Kauf wiederherstellen“, Hinweis „iCloud-Sync ist ein eigenes Abo“ (nur wenn Sync verfügbar) |
| Onboarding | zusätzlich „Weiter“ gleich groß wie der Kaufknopf |
| Hat Pro | statt Kaufknopf „Du hast Pro. Danke!“ |

## Review Focus

1. Kauf abgebrochen → Blatt bleibt offen, nichts ändert sich, kein Fehler-Alert. Kauf erfolgreich → Blatt schließt.
2. StoreKit liefert keinen Preis (offline, Sandbox) → Knopf heißt „Pro freischalten“, kein „· “ ohne Preis.
3. Zweites Öffnen, während das Blatt schon offen ist (Doppeltipp, Sperre im Hintergrund) → nur ein Blatt.
4. Onboarding-Blatt erscheint nur einmal, nur nach „Los geht's“ im letzten Schritt (nicht nach „Überspringen“, nicht nach „Einrichtung wiederholen“), und nur für Store-Builds ohne Pro.
5. Sperren bei Dauerauftrag, Sparziel und Vorlage zeigen heute „Speichern fehlgeschlagen“ mit englischer Exception-Meldung bzw. gar nichts (Vorlage) → danach das Blatt mit Anlass, und das Formular bleibt offen.

---

### Task 1: ProOverviewViewModel

**Files:**
- Create: `Finanzuebersicht.Presentation/ViewModels/Pro/ProOverviewViewModel.cs`, `ProOverviewRequest.cs`
- Modify: `PresentationServiceCollectionExtensions.cs` (Transient)
- Test: `Finanzuebersicht.Tests/ViewModels/Pro/ProOverviewViewModelTests.cs`

**Interfaces:**
- Produces:
  - `enum ProOverviewSource { Settings, Gate, Onboarding }`
  - `sealed record ProOverviewRequest(ProOverviewSource Source, string? Reason = null)`; statische Fabriken `ForFeature(AppFeature, ILocalizationService)` und `ForLimit(LimitedResource, int current, int limit, ILocalizationService)`, `FromGate(FeatureGateException, ILocalizationService)`.
  - `ProOverviewViewModel(ILicenseService, IStoreBillingService, LicenseBillingCoordinator, ILocalizationService)`: `void Configure(ProOverviewRequest)`, `string? ReasonText`, `bool HasReason`, `IReadOnlyList<ProFeatureItem> Features` (`record ProFeatureItem(string Title, string Subtitle, string IconGlyph)`), `string BuyButtonText`, `bool CanBuy`, `bool HasPro`, `bool ShowSyncNote`, `bool IsOnboarding`, `bool IsBusy`, `IAsyncRelayCommand LoadCommand`, `BuyCommand`, `RestoreCommand`, `IRelayCommand CloseCommand`, `event EventHandler? CloseRequested`.

- [ ] **Step 1: Failing tests:**
  - `Features_ListOnly128ProFunctions`: vier Einträge, Titel-Keys `Pro_FeatureCashflow`, `Pro_FeatureCsvImport`, `Pro_FeatureQuickCapture`, `Pro_FeatureNoLimits`; Untertitel von „Ohne Limits“ enthält 3, 8, 1, 3.
  - `BuyButtonText_WithPrice` → `"Pro_BuyWithPrice 4,99 €"` (Format-Key mit `{0}`); `BuyButtonText_WithoutPrice` → `"Lic_BuyPro"`.
  - `CanBuy_FalseForDirectAndForPro`; `HasPro_HidesBuy`.
  - `Buy_Cancelled_KeepsOpen`: Billing liefert `WasCancelled` → kein `CloseRequested`, kein Alert.
  - `Buy_Success_RequestsClose`.
  - `ForLimit_Accounts_FormatsReason` → `Pro_ReasonLimitAccounts` mit 3 und 3; `FromGate` für Feature `Cashflow` → `Pro_ReasonFeature` mit Titel der Funktion.
  - `ShowSyncNote_OnlyWhenStoreAndSyncImplemented`.
- [ ] **Step 2:** `dotnet test Finanzuebersicht.Tests --filter ProOverviewViewModelTests` → FAIL (Typen fehlen).
- [ ] **Step 3:** Implementieren. Kauf über `LicenseBillingCoordinator.PurchaseProductAsync(LicenseProductIds.Pro, ResourceKeys.Lic_PurchaseSuccess …)`; danach `HasPro` neu lesen und bei Pro `CloseRequested`. Neue Strings (4 Sprachen): `Pro_Title`, `Pro_Tagline`, `Pro_FeatureCashflow(+Sub)`, `Pro_FeatureCsvImport(+Sub)`, `Pro_FeatureQuickCapture(+Sub)`, `Pro_FeatureNoLimits`, `Pro_FeatureNoLimitsSub` (`{0}`–`{3}`), `Pro_BuyWithPrice` (`{0}`), `Pro_SyncNote`, `Pro_HasPro`, `Pro_ReasonFeature` (`{0}`), `Pro_ReasonLimitAccounts/RecurringTransactions/SparZiele/Templates` (`{0}`, `{1}`), `Pro_Continue`, `Pro_SeeWhatsIncluded`, `Pro_Close`. Bestehende Keys wiederverwenden: `Lic_BuyPro`, `Lic_RestorePurchases`, `Lic_PurchaseSuccess`.
- [ ] **Step 4:** Tests → PASS, ganze Suite grün.
- [ ] **Step 5:** Commit `✨ feat(pro): ViewModel für die Pro-Übersicht`.

### Task 2: Blatt und Dienst

**Files:**
- Create: `Finanzuebersicht.Presentation/Services/IProOverviewService.cs`
- Create: `Finanzuebersicht/Views/Pro/ProOverviewPage.xaml(.cs)`, `Finanzuebersicht/Services/ProOverviewSheetService.cs`
- Modify: `Finanzuebersicht/MauiProgram.cs`
- Test: `Finanzuebersicht.Tests/Views/SettingsPageResourceTests.cs` (Datei in beide Theories aufnehmen)

**Interfaces:**
- Consumes: `ProOverviewViewModel`, `ProOverviewRequest` (Task 1).
- Produces: `interface IProOverviewService { Task ShowAsync(ProOverviewRequest request); }`.

- [ ] **Step 1: Failing test:** `ProOverviewPage.xaml` in `SettingsPages` (Ressourcen lösen auf) und in `TappableRows_…` nicht nötig; neuer Fakt `ProOverviewPage_BuyAndContinueShareStyle`: Kauf- und Weiter-Knopf haben dieselbe `Style`-Referenz (Onboarding-Regel „gleichwertig“).
- [ ] **Step 2:** Test → FAIL (Datei fehlt).
- [ ] **Step 3:** Seite nach Entwurf (ScrollView, Karte mit vier Zeilen und Icons aus `AppIcons`, Knöpfe unten). Dienst: Seite + VM per DI, `Configure`, `CreateFormSheetPresentation.PreferPageSheet`, `PushModalAsync`; `CloseRequested` → `PopModalAsync`. Ein Flag `_isShowing` verhindert ein zweites Blatt. Mac: Escape schließt (vorhandenes `AttachMacEscapeDismiss`).
- [ ] **Step 4:** Test → PASS; `dotnet build … -f net10.0-maccatalyst` ohne Fehler.
- [ ] **Step 5:** Commit `✨ feat(pro): Blatt mit allen Pro-Funktionen`.

### Task 3: Sperren öffnen das Blatt

**Files:**
- Modify: `CashflowViewModel.cs`, `TransactionImportCoordinator.cs`, `AccountsListCoordinator.cs`, `AccountDetailViewModel.cs`, `RecurringTransactionDetailViewModel.cs`, `SparZielDetailViewModel.cs`, `TransactionDetailViewModel.cs`, `Settings/QuickExpenseWidgetPresetsViewModel.cs`, `Views/Settings/SettingsWidgetsPage.xaml`
- Test: die jeweiligen Testdateien; neu anzulegen sind `ViewModels/CashflowViewModelTests.cs`, `ViewModels/TransactionImportCoordinatorTests.cs`, `ViewModels/AccountsListCoordinatorTests.cs`

**Interfaces:**
- Consumes: `IProOverviewService`, `ProOverviewRequest.ForFeature/ForLimit/FromGate`.
- Jede Klasse bekommt `IProOverviewService? proOverview = null` als optionalen Konstruktor-Parameter. Ohne Dienst bleibt der bisherige Alert (hält bestehende Tests und Aufrufer stabil).

- [ ] **Step 1: Failing tests**, je Stelle einer:
  - `CashflowViewModelTests.Load_WhenGated_OpensProOverview` (kein Alert).
  - `TransactionImportCoordinatorTests.ImportCsv_WithoutPro_OpensProOverview`.
  - `AccountsListCoordinatorTests.NavigateToCreate_AtLimit_OpensProOverviewWithReason`.
  - `AccountDetailViewModelTests.Save_LimitReached_OpensProOverview` (Fehlercode `LicenseLimitReached`).
  - `RecurringTransactionDetailViewModelTests.Save_AtLimit_OpensProOverview_ReturnsFalse`.
  - `SparZielDetailViewModelTests.Save_AtLimit_OpensProOverview_ReturnsFalse`.
  - `TransactionDetailViewModelTests.SaveAsTemplate_AtLimit_OpensProOverview` (heute unbehandelte Exception).
  - `QuickExpenseWidgetPresetsViewModelTests.Save_WithoutPro_OpensProOverview` und `ShowProOverviewCommand_Opens`.
- [ ] **Step 2:** Tests → FAIL.
- [ ] **Step 3:** `catch (FeatureGateException ex)` vor dem allgemeinen `catch`; `await proOverview.ShowAsync(ProOverviewRequest.FromGate(ex, _loc))`. Widgets-Seite: Pro-Hinweis wird zur tippbaren Zeile „Was ist in Pro enthalten?“.
- [ ] **Step 4:** Tests → PASS, ganze Suite grün.
- [ ] **Step 5:** Commit `✨ feat(pro): Pro-Sperren öffnen die Pro-Übersicht statt einer Meldung`.

### Task 4: Einstiege aus Einstellungen und Onboarding

**Files:**
- Modify: `Settings/LicenseViewModel.cs`, `Views/Settings/SettingsPurchasesPage.xaml`, `OnboardingViewModel.cs`, `Finanzuebersicht.Core/Services/SettingsKeys.cs` (neuer Key)
- Test: `LicenseViewModelTests`, `ViewModels/OnboardingViewModelTests.cs` (neu)

**Interfaces:**
- Produces: `LicenseViewModel.ShowProOverviewCommand`; `SettingsKeys.ProOverviewShownAfterOnboarding`.

- [ ] **Step 1: Failing tests:**
  - `LicenseViewModelTests.ShowProOverview_OpensWithSettingsSource`.
  - `OnboardingViewModelTests.Next_OnLastStep_ShowsProOverviewOnce` (zweiter Durchlauf → kein Aufruf).
  - `Skip_DoesNotShowProOverview`.
  - `Next_OnLastStep_WithPro_DoesNotShow`; `…_DirectBuild_DoesNotShow`.
- [ ] **Step 2:** Tests → FAIL.
- [ ] **Step 3:** Käufe-Seite: in der Pro-Karte ohne Pro eine Zeile „Was ist in Pro enthalten?“. Onboarding: in `Next` auf dem letzten Schritt nach `MarkCompleted` und `GoBackAsync` das Blatt mit `ProOverviewSource.Onboarding` zeigen, wenn Store, kein Pro und Key nicht gesetzt; Key setzen.
- [ ] **Step 4:** Tests → PASS, ganze Suite grün.
- [ ] **Step 5:** Commit `✨ feat(pro): Pro-Übersicht aus Einstellungen und am Ende des Onboardings`.

### Task 5: Prüfung

- [ ] **Step 1:** Mac-Demo (`--screenshot-demo`, Store-Stub ohne Pro): Blatt aus Käufe-Seite, aus Cashflow, beim vierten Konto; Kauf mit Stub; Escape schließt; hell und dunkel; DE und EN.
- [ ] **Step 2:** iOS-Build auf dem Air (`ssh air`, rsync mit `--exclude='.git'`).
- [ ] **Step 3:** Ganze Suite grün, Commit nur falls Korrekturen nötig.
