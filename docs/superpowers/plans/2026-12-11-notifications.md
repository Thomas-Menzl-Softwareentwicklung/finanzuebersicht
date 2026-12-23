# Mitteilungen (1.29 Paket 5) Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Lokale Mitteilungen für offene variable Daueraufträge („Betrag eintragen“), Vorab-Erinnerungen („Bald fällig“) und Kündigungsfristen (Pro), ab Werk aus, schaltbar in Einstellungen und Onboarding.

**Architecture:** Eine reine Core-Funktion liefert die offenen Termine eines Dauerauftrags in einem Zeitraum. Ein reiner Planer in Presentation baut daraus die `LocalNotification`-Liste. Ein Scheduler (Presentation) hält Schalter, Berechtigung und Neuplanen (entprellt), ersetzt alle eigenen Mitteilungen per ID-Präfix über `ILocalNotificationService`. App, Einstellungen, Onboarding und Tap-Router hängen sich daran.

**Tech Stack:** .NET 10 MAUI, C#, xUnit + NSubstitute, UNUserNotificationCenter (iOS/Mac Catalyst).

**Spec:** `docs/superpowers/specs/2026-12-11-notifications-design.md`

## Global Constraints

- Beide Schalter ab Werk aus; gespeichert gerätelokal über `ISettingsService` (`"true"`/`"false"` wie `MonthReviewNotificationEnabled`).
- Uhrzeit aller neuen Mitteilungen: 9:00 Ortszeit. Fenster für Fällig/Vorab: heute bis heute + 13 Tage.
- „Betrag eintragen“ nur für aktive Daueraufträge mit `IsVariableAmount`; „Bald fällig“ für alle aktiven mit `ReminderDaysBefore > 0`.
- Kündigungserinnerungen nur mit `ILicenseService.HasFeature(AppFeature.Contracts)`.
- IDs: `recurring-due-yyyy-MM-dd`, `recurring-soon-yyyy-MM-dd`, `contract-<RecurringId>`; Rückblick `month-review` bleibt unberührt.
- Höchstens 60 geplante Mitteilungen insgesamt (Rückblick zählt mit); Kündigungserinnerungen nach Datum gekürzt.
- Beim Neuplanen nie nach Berechtigung fragen; nur beim Einschalten.
- Im Screenshot-Demo-Modus nichts planen.
- Texte in DE, EN, ES (tú), FR (vous).
- Die Mitteilung bucht nie etwas.
- Gitmoji-Commits auf Deutsch mit `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`.

## Review Focus

1. Variabler Dauerauftrag heute schon gebucht (`LetzteAusfuehrung == heute`) → keine „Betrag eintragen“-Mitteilung für heute.
2. Ausgesetzte Instanz und verschobene Instanz (Shift von vor dem Fenster in das Fenster, und aus dem Fenster hinaus) → nur am neuen Datum, nie am alten.
3. Pro weg, Schalter „Kündigungsfristen“ an → keine `contract-`-Mitteilung geplant, alte gelöscht; Schalter bleibt gespeichert.
4. Berechtigung abgelehnt beim Einschalten → Schalter bleibt aus, Hinweis sichtbar; beim späteren Neuplanen ohne Berechtigung wird nichts geplant und nicht gefragt.
5. Kaputter Vertrag (unplausible Werte aus Sync) oder `Enddatum` vor heute → Planer überspringt nur diesen Dauerauftrag, wirft nicht.

Tests: 1, 2, 5 in Task 1/2; 3, 4 in Task 3.

---

### Task 1: Offene Termine eines Dauerauftrags (Core)

**Files:**
- Modify: `Finanzuebersicht.Core/Services/RecurringScheduleCalculator.cs`
- Test: `Finanzuebersicht.Tests/Core/RecurringScheduleCalculatorOpenOccurrencesTests.cs` (Ordner an vorhandene Calculator-Tests anpassen)

**Interfaces:**
- Produces: `public static IReadOnlyList<DateTime> GetOpenOccurrences(RecurringTransaction recurring, DateTime from, DateTime to)` — wirksame Daten (nach Skip/Shift) aller Instanzen **nach** `LetzteAusfuehrung` (ohne Buchung: ab `Startdatum`), deren wirksames Datum in `[from, to]` liegt; aufsteigend, ohne Duplikate. Inaktiv → leer. Instanzen mit Instanzdatum nach `Enddatum` zählen nicht. Skip entfernt die Instanz (nicht „nächste Instanz“ wie `ApplyExceptions`). Shift zählt am `ShiftToDate`. Instanzen vor `from`, die in das Fenster verschoben sind, zählen. Obergrenze der Iteration: Instanzdatum bis `to + 366 Tage`.

- [ ] **Step 1: Tests schreiben** (Monatlich, Start 15.11.2026, heute = from = 10.12.2026, to = 23.12.2026)
  - `MonthlyInWindow_ReturnsInstance` → `[15.12.]`
  - `BookedToday_NotReturned`: `LetzteAusfuehrung = 15.12.`, from = to = 15.12. → leer
  - `SkippedInstance_NotReturned`: Skip für 15.12. → leer
  - `ShiftedIntoWindow_ReturnsNewDate`: Instanz 15.11. nicht gebucht (`LetzteAusfuehrung = 15.10.`), Shift 15.11.→20.12., Skip für 15.12. → `[20.12.]`
  - `ShiftedOutOfWindow_NotReturned`: Shift 15.12.→05.01.2027 → leer
  - `Weekly_ReturnsEveryOccurrence`: wöchentlich ab 07.12. → `[14.12., 21.12.]` (07.12. vor from)
  - `Inactive_ReturnsEmpty`, `EndBeforeInstance_ReturnsEmpty` (Enddatum 01.12.)
- [ ] **Step 2: Laufen lassen, rot** — `dotnet test Finanzuebersicht.Tests/Finanzuebersicht.Tests.csproj --filter GetOpenOccurrences` (Testnamen mit Präfix der Klasse) → Kompilierfehler „GetOpenOccurrences nicht vorhanden“.
- [ ] **Step 3: Implementieren** mit `GetNextInstance` ab erster offener Instanz; Ausnahme je Instanz über `Exceptions.FirstOrDefault(e => e.InstanceDate.Date == instance)`.
- [ ] **Step 4: Grün** — gleiche Filter → alle PASS; danach ganze Suite grün.
- [ ] **Step 5: Commit** `✨ feat(notifications): offene Termine eines Dauerauftrags im Zeitraum`

### Task 2: Mitteilungs-Planer (rein, Presentation)

**Files:**
- Create: `Finanzuebersicht.Presentation/Services/Notifications/RecurringNotificationPlanner.cs`
- Modify: `Finanzuebersicht.Presentation/Resources/Strings/ResourceKeys.cs`, `Finanzuebersicht/Resources/Strings/AppResources{,.de,.es,.fr}.resx` (Mitteilungstexte, siehe Tabelle)
- Test: `Finanzuebersicht.Tests/Presentation/Notifications/RecurringNotificationPlannerTests.cs`

**Interfaces:**
- Consumes: `RecurringScheduleCalculator.GetOpenOccurrences` (Task 1), `ContractDeadlineCalculator.TryCalculate(terms, today)` (`ReminderDate`, `LastCancellationDay`).
- Produces:
  - `public sealed record RecurringNotificationOptions(bool DueEnabled, bool ContractsEnabled, int MaxCount)`
  - `public sealed class RecurringNotificationPlanner(ILocalizationService localization)` mit `IReadOnlyList<LocalNotification> Build(IReadOnlyList<RecurringTransaction> recurring, DateTime now, RecurringNotificationOptions options)` (`ContractsEnabled` enthält schon die Pro-Prüfung).
  - Konstanten: `DuePrefix = "recurring-due-"`, `SoonPrefix = "recurring-soon-"`, `ContractPrefix = "contract-"`, `KindDue = "recurring-due"`, `KindSoon = "recurring-soon"`, `KindContract = "contract"`, `DataRecurringId = "recurringId"`, `WindowDays = 14`, `Hour = 9`.
- Regeln:
  - Tage im Fenster `today .. today+13`; ein Tag nur, wenn `today` und `now.TimeOfDay >= 9:00` → heute entfällt.
  - Fällig: je Tag die Titel der variablen Daueraufträge mit offenem Termin an diesem Tag, sortiert nach Titel (ordinal, ignore case); `Data[kind] = KindDue`.
  - Vorab: für jeden offenen Termin `d` (Fenster bis `today+13+ReminderDaysBefore`, damit der Vorab-Tag im Fenster liegt) Vorab-Tag `d - ReminderDaysBefore` im Fenster; Eintrag „Titel in X Tagen“ bzw. „Titel morgen“; je Tag sortiert nach X, dann Titel; `Data[kind] = KindSoon`.
  - Text-Kürzung: bis 3 Einträge kommagetrennt (`", "`), ab 4: erste 2 + `Notif_ListMore` mit Rest-Anzahl.
  - Vertrag: aktive Daueraufträge mit `Contract` und `CancellationReminderDays > 0`, `ReminderDate` ≥ heute (heute nur vor 9:00); Titel `Notif_Contract_Title` mit Dauerauftrag-Titel, Text `Notif_Contract_Body` mit `LastCancellationDay` im kurzen Datumsformat der aktuellen Kultur (`d`); `Data[kind] = KindContract`, `Data[recurringId] = Id`.
  - Fehler in einem Dauerauftrag (Ausnahme) → nur dieser entfällt.
  - Reihenfolge der Kürzung auf `MaxCount`: Fällig und Vorab zuerst, dann Verträge nach Datum.
- Texte:

| Key | de | en | es | fr |
|---|---|---|---|---|
| Notif_RecurringDue_Title | Betrag eintragen | Enter the amount | Introduce el importe | Saisissez le montant |
| Notif_RecurringSoon_Title | Bald fällig | Due soon | Vence pronto | Bientôt à payer |
| Notif_SoonInDays | {0} in {1} Tagen | {0} in {1} days | {0} en {1} días | {0} dans {1} jours |
| Notif_SoonTomorrow | {0} morgen | {0} tomorrow | {0} mañana | {0} demain |
| Notif_ListMore | {0} und {1} weitere | {0} and {1} more | {0} y {1} más | {0} et {1} autres |
| Notif_Contract_Title | Kündigungsfrist: {0} | Cancellation deadline: {0} | Plazo de cancelación: {0} | Délai de résiliation : {0} |
| Notif_Contract_Body | Letzter Kündigungstag ist der {0}. | The last day to cancel is {0}. | El último día para cancelar es el {0}. | Le dernier jour pour résilier est le {0}. |

- [ ] **Step 1: Tests schreiben** (Fake-`ILocalizationService` gibt Keys/Format über die echten deutschen Ressourcen oder ein Dictionary zurück — wie vorhandene Presentation-Tests)
  - `Due_BundlesVariableOrdersPerDay`: Strom (variabel, 15.12.), Kreditkarte (variabel, 15.12.), Miete (fest, 15.12.), now = 10.12. 8:00 → genau eine `recurring-due-2026-12-15`, Text „Kreditkarte, Strom“, Schedule `Once(15.12. 9:00)`.
  - `Due_TodayAfterNine_Skipped` und `Due_TodayBeforeNine_Planned`.
  - `Due_FourOrMore_Truncated` → „A, B und 2 weitere“.
  - `Soon_UsesReminderDaysForAllOrders`: Miete (fest, 20.12., ReminderDaysBefore 3) → `recurring-soon-2026-12-17` mit „Miete in 3 Tagen“; ReminderDaysBefore 1 → „Miete morgen“.
  - `Soon_ReminderZero_NoSoon`.
  - `Contract_PlannedOnReminderDate` (Vertrag mit Erinnerung, ReminderDate 05.01.2027 außerhalb 14 Tage) → `contract-<id>`, Body enthält das Datum des letzten Kündigungstags.
  - `Contract_Disabled_NotPlanned`, `Due_Disabled_NotPlanned`.
  - `BrokenContract_SkipsOnlyThatOrder` (unplausibler Vertrag, z. B. `NoticePeriod = -5`) → andere Mitteilungen bleiben.
  - `MaxCount_TrimsContractsLast`.
- [ ] **Step 2: Rot** — `--filter RecurringNotificationPlannerTests` → Kompilierfehler.
- [ ] **Step 3: Implementieren** (Planer + ResourceKeys + resx mit dem resx-Helfer `python3 /private/tmp/claude-501/s/442446435653/scratchpad/addres.py ROOT ANCHOR json`, Anker hinter `Notif_Btn_OpenSystemSettings`).
- [ ] **Step 4: Grün**, Suite grün.
- [ ] **Step 5: Commit** `✨ feat(notifications): Planer für Dauerauftrags- und Kündigungsmitteilungen`

### Task 3: Scheduler mit Schaltern, Berechtigung und Neuplanen

**Files:**
- Modify: `Finanzuebersicht.Presentation/Services/Notifications/ILocalNotificationService.cs` (+ `GetPendingIdsAsync`), `UnavailableLocalNotificationService.cs`, `Finanzuebersicht/Services/Notifications/AppleLocalNotificationService.cs`
- Create: `Finanzuebersicht.Presentation/Services/Notifications/RecurringNotificationScheduler.cs`
- Modify: `Finanzuebersicht.Core/Services/SettingsKeys.cs`, `PresentationServiceCollectionExtensions.cs` (Singleton)
- Test: `Finanzuebersicht.Tests/Presentation/Notifications/RecurringNotificationSchedulerTests.cs`

**Interfaces:**
- Consumes: Planer (Task 2), `IRecurringTransactionRepository.GetRecurringTransactionsAsync()`, `ILicenseService.HasFeature(AppFeature.Contracts)`, `IClock`.
- Produces:
  - `Task<IReadOnlyList<string>> ILocalNotificationService.GetPendingIdsAsync()` (Apple: `GetPendingNotificationRequestsAsync` → Identifier; Unavailable: leer).
  - `SettingsKeys.RecurringDueNotificationEnabled = "RecurringDueNotificationEnabled"`, `SettingsKeys.ContractNotificationEnabled = "ContractNotificationEnabled"`.
  - `public sealed class RecurringNotificationScheduler(ILocalNotificationService notifications, ISettingsService settings, IRecurringTransactionRepository recurring, ILicenseService license, RecurringNotificationPlanner planner, IClock clock, ILogger<RecurringNotificationScheduler>? logger = null, TimeSpan? debounce = null)`:
    - `bool IsDueEnabled { get; }`, `bool IsContractsEnabled { get; }` (gespeicherter Wert), `bool HasContractsAccess` (= Pro-Feature).
    - `Task<bool> SetDueEnabledAsync(bool enabled)`, `Task<bool> SetContractsEnabledAsync(bool enabled)`: Einschalten fragt `RequestPermissionAsync`; abgelehnt → speichert `"false"`, gibt `false`; danach `RescheduleNowAsync()`. Ausschalten speichert und plant neu. Rückgabe: tatsächlicher Zustand.
    - `Task RescheduleNowAsync()`: ohne Berechtigung (`GetPermissionAsync() != Authorized`) nur eigene löschen; sonst alle IDs mit den drei Präfixen aus `GetPendingIdsAsync()` löschen und `planner.Build(...)` planen (`MaxCount = 60 - 1`). Fehler loggen, nie werfen. Serialisiert per `SemaphoreSlim`.
    - `void RequestReschedule()`: entprellt (Vorgabe 1,5 s, Token im Lock lesen wie im Widget-Refresher).
    - `Task OpenSystemSettingsAsync()`.
- [ ] **Step 1: Tests schreiben** (Fake-`ILocalNotificationService` mit Liste geplanter Mitteilungen und steuerbarer Berechtigung; `InMemory`-Settings wie vorhandene Tests)
  - `Enable_PermissionGranted_SavesAndSchedules`
  - `Enable_PermissionDenied_StaysOffAndReturnsFalse`
  - `Reschedule_WithoutPermission_SchedulesNothingAndNeverPrompts` (RequestPermission nie aufgerufen)
  - `Reschedule_ReplacesOwnIdsKeepsMonthReview` (vorher `recurring-due-2026-12-01`, `contract-x`, `month-review` → danach `month-review` noch da, alte eigene weg)
  - `Reschedule_WithoutPro_RemovesContractsKeepsSetting`
  - `RequestReschedule_ManyCalls_ReschedulesOnce`
  - `Reschedule_RepositoryThrows_DoesNotThrow`
- [ ] **Step 2: Rot** — `--filter RecurringNotificationSchedulerTests`.
- [ ] **Step 3: Implementieren** inkl. Apple-/Unavailable-Methode und DI.
- [ ] **Step 4: Grün**, Suite grün.
- [ ] **Step 5: Commit** `✨ feat(notifications): Schalter und Neuplanen für Dauerauftrags-Mitteilungen`

### Task 4: Einstellungen, Onboarding und Tap-Routing (ViewModels)

**Files:**
- Modify: `Finanzuebersicht.Presentation/ViewModels/Settings/NotificationSettingsViewModel.cs`, `OnboardingViewModel.cs`, `Services/Notifications/NotificationTapRouter.cs`, `ResourceKeys.cs`, resx ×4
- Test: `Finanzuebersicht.Tests/Presentation/ViewModels/NotificationSettingsViewModelTests.cs` (erweitern oder neu), `OnboardingViewModelTests.cs` (erweitern), `NotificationTapRouterTests.cs` (erweitern oder neu)

**Interfaces:**
- Consumes: `RecurringNotificationScheduler` (Task 3), `IProOverviewService.ShowAsync(ProOverviewRequest.ForFeature(AppFeature.Contracts, loc))`, `IRecurringTransactionRepository`.
- Produces:
  - `NotificationSettingsViewModel`: neuer optionaler Konstruktorparameter `RecurringNotificationScheduler? recurringNotifications = null`, `IProOverviewService? proOverview = null`; Eigenschaften `IsRecurringDueEnabled`, `IsContractsEnabled`, `HasContractsAccess`, `ShowContractsProHint` (= !HasContractsAccess), `ShowRecurringOptions` (Scheduler vorhanden); Befehl `OpenProOverviewCommand`. Umschalten ruft `SetDueEnabledAsync`/`SetContractsEnabledAsync`, Ergebnis wird still zurückgeschrieben; abgelehnt → `ShowPermissionHint = true`. `SummaryText` „An“, wenn einer der drei Schalter an ist.
  - `OnboardingViewModel`: Schritt 4 heißt jetzt „Mitteilungen“; neue Eigenschaften `IsReviewNotificationOn` und `IsRecurringDueNotificationOn` (Schalter, two-way), Umschalten ruft `monthReviewNotifications.EnableAsync/DisableAsync` bzw. `recurringNotifications.SetDueEnabledAsync`; abgelehnt → zurück auf aus, `ShowOpenNotificationSettings = true`. Der alte Befehl `EnableReviewNotification` und `ShowEnableReviewNotification` entfallen (XAML in Task 5).
  - `NotificationTapRouter`: neuer optionaler Parameter `IRecurringTransactionRepository? recurring = null`; `KindDue` → `Routes.DashboardTab`; `KindSoon` → `Routes.RecurringTransactionsTab`; `KindContract` → Dauerauftrag per `recurringId` laden, `Routes.RecurringTransactionDetail` mit `NavigationQueryKeys.RecurringTransaction`; nicht gefunden → `Routes.RecurringTransactionsTab`.
- Texte:

| Key | de | en | es | fr |
|---|---|---|---|---|
| Stn_NotifRecurringDue | Fällige Daueraufträge | Due standing orders | Órdenes permanentes pendientes | Virements permanents à payer |
| Stn_NotifRecurringDueHint | Erinnert am Fälligkeitstag um 9 Uhr an Daueraufträge mit variablem Betrag. „Erinnerung X Tage vorher“ am Dauerauftrag erinnert zusätzlich vorab. | Reminds you at 9 am on the due date about standing orders with a variable amount. "Remind X days before" on a standing order also reminds you in advance. | Te recuerda a las 9 h del día de vencimiento las órdenes permanentes con importe variable. «Recordar X días antes» en la orden también te avisa con antelación. | Vous rappelle à 9 h le jour de l’échéance les virements permanents à montant variable. « Rappel X jours avant » sur le virement vous prévient aussi à l’avance. |
| Stn_NotifContracts | Kündigungsfristen | Cancellation deadlines | Plazos de cancelación | Délais de résiliation |
| Stn_NotifContractsHint | Am Erinnerungstag, den du im Vertrag einstellst. | On the reminder day you set in the contract. | El día de recordatorio que fijes en el contrato. | Le jour de rappel que vous définissez dans le contrat. |
| Onboarding_ContractsProLine | Mit Pro: Erinnerung vor Kündigungsfristen deiner Verträge. | With Pro: reminders before your contracts' cancellation deadlines. | Con Pro: recordatorios antes de los plazos de cancelación de tus contratos. | Avec Pro : rappels avant les délais de résiliation de vos contrats. |

  Geänderte Werte: `Onboarding_TitleReviewNotification` → „Mitteilungen“ / „Notifications“ / „Notificaciones“ / „Notifications“; `Onboarding_DescReviewNotification` → „Die App kann dich erinnern. Alles bleibt aus, bis du es einschaltest.“ / „The app can remind you. Everything stays off until you turn it on.“ / „La app puede recordarte cosas. Todo queda desactivado hasta que lo actives.“ / „L’app peut vous rappeler des choses. Tout reste désactivé jusqu’à ce que vous l’activiez.“ (Wortlaut der übrigen Sprachen an die vorhandenen Werte anpassen).
  Die Bezeichnung „Erinnerung X Tage vorher“ im Hinweis an den vorhandenen Formular-Text des Feldes angleichen (Key im RecurringTransactionFormView suchen).
- [ ] **Step 1: Tests schreiben**
  - Settings: `ToggleDue_On_PermissionDenied_RevertsAndShowsHint`, `ContractsWithoutPro_ShowsProHint`, `SummaryOn_WhenOnlyDueEnabled`.
  - Onboarding: `ToggleRecurringDue_CallsScheduler`, `ToggleReview_Off_Disables`, `ToggleDenied_RevertsAndOffersSettings`.
  - Router: `DueTap_OpensDashboard`, `SoonTap_OpensRecurringList`, `ContractTap_OpensDetailWithRecurring`, `ContractTap_Unknown_OpensList`, vorhandener Rückblick-Test bleibt grün.
- [ ] **Step 2: Rot**.
- [ ] **Step 3: Implementieren** inkl. Texte.
- [ ] **Step 4: Grün**, Suite grün.
- [ ] **Step 5: Commit** `✨ feat(notifications): Schalter in Einstellungen und Onboarding, Tipp öffnet die passende Seite`

### Task 5: Oberfläche und App-Verdrahtung

**Files:**
- Modify: `Finanzuebersicht/Views/Settings/SettingsNotificationsPage.xaml`, `Finanzuebersicht/Views/OnboardingPage.xaml`, `Finanzuebersicht/App.xaml.cs`, `Finanzuebersicht.Presentation/ViewModels/LicenseBillingCoordinator.cs` (+ Test), ggf. `MauiProgram.cs`
- Test: `Finanzuebersicht.Tests/Presentation/ViewModels/LicenseBillingCoordinatorWidgetTests.cs` (erweitern: Pro-Wechsel ruft `RequestReschedule`)

**Interfaces:**
- Consumes: alles aus Task 3/4.
- Verdrahtung:
  - `App.xaml.cs`: `SyncLocalNotificationsAsync` ruft zusätzlich `RecurringNotificationScheduler.RescheduleNowAsync()`; Aufruf auch im `Resumed`-Handler nach `RefreshWidgetSnapshotAsync()` (nicht im Demo-Modus). `_appEvents.DataChanged` und `LanguageChanged` → `RequestReschedule()` (Scheduler per `GetService`, null im Demo-Modus).
  - `LicenseBillingCoordinator`: optionaler Parameter `RecurringNotificationScheduler? recurringNotifications`, `RequestReschedule()` an denselben Stellen wie `widgetSnapshotRefresher.RequestRefresh()`.
  - Einstellungsseite: zwei weitere Karten wie die Rückblick-Karte (Schalter + Hinweis), sichtbar über `ShowRecurringOptions`; Kündigungs-Karte zeigt ohne Pro statt des Schalters einen Pro-Hinweis (Muster `SettingsWidgetsPage` `ShowProHint`) mit Tipp → `OpenProOverviewCommand`.
  - Pro-Übersicht: Nennt sie bei den Vertragsangaben Funktionen auf, dort „Erinnerung vor Kündigungsfristen“ ergänzen (Texte des Pro-Blatts prüfen); sonst nichts ändern.
  - Onboarding Schritt 4: zwei Zeilen mit Schalter (Monatsrückblick, Fällige Daueraufträge) und die Pro-Zeile `Onboarding_ContractsProLine` mit Pro-Abzeichen (vorhandenes Abzeichen-Muster wiederverwenden), Hinweis + Knopf „Systemeinstellungen öffnen“ bei `ShowOpenNotificationSettings`.
- [ ] **Step 1: Test** `ApplyOwnedEntitlements_RequestsNotificationReschedule` schreiben, rot.
- [ ] **Step 2: Implementieren**, Test grün, Suite grün.
- [ ] **Step 3: iOS-Build** — `dotnet build Finanzuebersicht/Finanzuebersicht.csproj -f net10.0-ios -c Debug -p:RuntimeIdentifier=iossimulator-x64 -p:SkipWidgetBuild=true` → `0 Fehler`.
- [ ] **Step 4: Simulator-Sichtprüfung** — Einstellungen → Mitteilungen (mit/ohne Pro), Onboarding Schritt 4; Schalter einschalten → Systemabfrage; danach `xcrun simctl` bzw. Log prüfen, dass Mitteilungen geplant sind (z. B. variabler Dauerauftrag morgen fällig).
- [ ] **Step 5: Commit** `✨ feat(notifications): Mitteilungs-Schalter in der Oberfläche und Neuplanen bei Start, Rückkehr und Änderungen`
