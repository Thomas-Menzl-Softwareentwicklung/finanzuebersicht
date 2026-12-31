# Preiserkennung und Fixkosten-Hinweise: Umsetzungsplan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Ziel:** Daueraufträge führen einen Preisverlauf aus Formular und Buchungen (12 Monate Rückblick, auch in Free). Planung → Fixkosten zeigt in Pro Hinweiskarten für Preiserhöhung, Kündigungsfrist und Jahreszahlung, die Liste ein „+x €“. Die Detailseite zeigt den Preisverlauf mit Löschen.

**Architektur:** Ein reiner Erkenner in Core (`PriceChangeDetector`) und ein reiner Hinweis-Baustein (`FixedCostHintCalculator`). Ein Use Case `DetectPriceChangesUseCase` speichert neue Einträge. Er wird beim Start nach dem Sync, nach dem Buchen und nach dem Speichern verknüpfter Buchungen aufgerufen. `LoadFixedCostsUseCase` liefert die Hinweise mit, die ViewModels formatieren.

**Tech Stack:** .NET 10, MAUI, CommunityToolkit.Mvvm, xUnit, NSubstitute, resx.

**Spec:** `docs/superpowers/specs/2026-12-10-price-hints-design.md`

## Globale Vorgaben

- Arbeitsverzeichnis `Finanzuebersicht-129` (lokaler Worktree, Repo-Root), Branch `claude/1.29-price-hints`.
- Tests: `dotnet test Finanzuebersicht.Tests/Finanzuebersicht.Tests.csproj`, die Ausgabe in eine Datei umleiten.
- App-Build: `dotnet build Finanzuebersicht/Finanzuebersicht.csproj -f net10.0-ios -c Debug -p:RuntimeIdentifier=iossimulator-arm64`. **Kein Mac-Catalyst-Debug-Build**, weil `InstallToApplications` `~/Applications/Finanzübersicht.app` löscht.
- Neue Texte in DE, EN, ES und FR (`AppResources*.resx`), Schlüssel in `ResourceKeys.cs`. DE nach dem Wortlaut der Spec. Hilfsskript `/private/tmp/claude-501/s/442446435653/scratchpad/addres.py ROOT ANCHOR json` (bei Bedarf neu anlegen: fügt Einträge nach ANCHOR in alle vier resx-Dateien und Konstanten in `ResourceKeys.cs` ein).
- „Heute“ immer aus `IClock`. Beträge im Verlauf als Absolutwert, auf 2 Nachkommastellen gerundet.
- Farben nur über `AppThemeBinding` mit vorhandenen Ressourcen (`Warning`/`WarningDark`, `CardBackground`/`CardBackgroundDark`, `Primary`/`PrimaryDark`).
- Commits mit Gitmoji, Conventional Commits auf Deutsch, Schlusszeile `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`.

## Review-Schwerpunkte

1. **Erster Start nach dem Update mit anteiliger erster Abbuchung** (5,00, 13,99, 13,99, …): kein Eintrag, kein Hinweis. Test: Task 2 `Detect_ProratedFirstBooking_NoChange`.
2. **App-Start ohne neue Buchungen:** Kein Dauerauftrag wird gespeichert, es gibt keinen Sync-Verkehr. Test: Task 3 `Execute_NothingNew_SavesNothing`.
3. **Gelöschter Eintrag:** Ein erneuter Lauf legt ihn nicht wieder an. Test: Task 2 `Detect_AfterDeletedEntry_WithWatermark_NoChange`.
4. **Kaputter Vertrag** (`MinimumTermEnd` = 0001-01-01) in der Fixkosten-Liste: Die Liste lädt, es gibt keinen Hinweis und keine Ausnahme. Test: Task 5 `Hints_InvalidContract_IgnoredWithoutException`.
5. **Free speichert einen Dauerauftrag mit Verlauf:** Der Verlauf bleibt vollständig erhalten, und die Formular-Änderung wird trotzdem eingetragen. Test: Task 4 `Execute_WithoutPro_ProvidedHistoryIgnored_AmountChangeStillRecorded`.

---

### Task 1: Datenmodell (Normalisierung, Prüfstand)

**Dateien:** `Finanzuebersicht.Core/Models/RecurringTransaction.cs`; Test `Finanzuebersicht.Tests/Models/SyncPersistenceFieldsTests.cs` (vorhandene Datei ergänzen).

**Schnittstellen:** Liefert `public DateTime? PriceCheckedUntil { get; set; }`. `PriceHistory` setzt `null` zu einer leeren Liste (Setter mit Backing-Field).

- [ ] **Schritt 1: Tests.**
  - `PriceHistory_JsonNull_LoadsAsEmptyList`: Deserialisierung von `{"priceHistory":null}` mit camelCase-Optionen ergibt eine leere Liste, nicht `null`.
  - `PriceHistory_SetNull_IsEmptyList`.
  - `PriceCheckedUntil_RoundTrips`: Serialisierung und Deserialisierung behalten den Wert.
- [ ] **Schritt 2: Lauf.** Erwartet: FAIL beziehungsweise Build-Fehler.
- [ ] **Schritt 3: Umsetzen.**
- [ ] **Schritt 4: Lauf** der Filter `SyncPersistenceFieldsTests`, `DataMigrationTests` und `BackupRestoreIntegrationTests`. Erwartet: grün.
- [ ] **Schritt 5: Commit:** `🗃 feat(dauerauftrag): Preisverlauf nie null, Prüfstand der Preiserkennung`

### Task 2: PriceChangeDetector (Core)

**Dateien:** neu `Finanzuebersicht.Core/Services/PriceChangeDetector.cs` (Namespace `Finanzuebersicht.Core.Services`); Test `Finanzuebersicht.Tests/Core/Services/PriceChangeDetectorTests.cs`.

**Schnittstellen:**
- `public sealed record PriceDetectionResult(IReadOnlyList<PriceChange> NewEntries, DateTime? CheckedUntil)` mit `bool HasChanges` (neue Einträge oder `CheckedUntil` neuer als der bisherige Stand).
- `public static class PriceChangeDetector { public const int LookbackMonths = 12; public static PriceDetectionResult Detect(RecurringTransaction recurring, IEnumerable<Transaction> bookings, DateTime today); }`. Der Erkenner filtert selbst auf `DauerauftragId == recurring.Id` und ändert `recurring` nicht.

- [ ] **Schritt 1: Tests** (Startdatum 2025-01-01, heute 2026-12-10, Buchungen monatlich am 1., sofern nicht anders angegeben):
  - `Detect_Netflix_TwoNewBookings_AddsBaselineAndChange`: 10× 13,99, dann 2× 15,99. Ergibt `[ (2025-01-01, 13,99), (Datum der ersten 15,99, 15,99) ]`, `CheckedUntil` = letzte Buchung.
  - `Detect_FluctuatingVariable_NoChange`: 68, 72, 70, 75.
  - `Detect_SingleOutlier_NoChange`: 13,99, 13,99, 15,99, 13,99.
  - `Detect_ProratedFirstBooking_NoChange`: 5,00, 13,99, 13,99.
  - `Detect_NoPair_NoChange`: 10, 11, 12.
  - `Detect_WithHistory_UsesLastEntryAsCurrentPrice`: Verlauf `[(2025-01-01, 13,99), (2026-03-01, 15,99)]`, `PriceCheckedUntil` 2026-09-01, danach 2× 17,99. Ergibt nur `(erste 17,99, 17,99)`, keinen neuen Anfangseintrag.
  - `Detect_AfterDeletedEntry_WithWatermark_NoChange`: Verlauf leer, `PriceCheckedUntil` = Datum der letzten Buchung, Buchungen enthalten 2× 15,99 nach 13,99. Ergibt keine Einträge und `HasChanges == false`.
  - `Detect_PairAcrossWatermark_Detected`: `PriceCheckedUntil` liegt zwischen den beiden 15,99-Buchungen, Verlauf `[(2025-01-01, 13,99)]`. Ergibt einen Eintrag ab der ersten 15,99.
  - `Detect_IgnoresOlderThan12MonthsAndFuture`: Ein Paar 9,99 vor 2025-12-10 zählt nicht, ebenso Buchungen nach heute.
  - `Detect_DuplicateEntry_NotAddedTwice`: Der Verlauf enthält den Eintrag schon, `PriceCheckedUntil` null.
  - `Detect_NegativeAmounts_UsesAbsolute`.
  - `Detect_NoBookings_NothingToDo`.
- [ ] **Schritt 2: Lauf.** Erwartet: Build-Fehler.
- [ ] **Schritt 3: Umsetzen** nach den Regeln 1 bis 6 der Spec mit der Präzisierung „erstes Paar“ für P ohne Verlauf. Sortierung nach `Datum`, dann `Id`.
- [ ] **Schritt 4: Lauf.** Erwartet: grün.
- [ ] **Schritt 5: Commit:** `✨ feat(preise): Preisänderungen aus Buchungen erkennen`

### Task 3: DetectPriceChangesUseCase und Aufrufstellen

**Dateien:**
- neu `Finanzuebersicht.Application/UseCases/RecurringTransactions/DetectPriceChangesUseCase.cs`; Registrierung in `ApplicationServiceCollectionExtensions.cs`
- `BookDueRecurringInstanceUseCase.cs`: optionaler Konstruktorparameter `DetectPriceChangesUseCase? detectPriceChanges = null`, Aufruf am Ende für diesen Dauerauftrag
- `SaveTransactionDetailUseCase.cs`: gleicher optionaler Parameter, Aufruf nach dem Speichern, wenn `DauerauftragId` gesetzt ist, mit `editedBookingDate`
- `Finanzuebersicht/App.xaml.cs`: an beiden Stellen nach `RunCloudSyncIfEnabledAsync()`, in eigenem try/catch mit Log
- Tests: neu `Finanzuebersicht.Tests/Application/UseCases/DetectPriceChangesUseCaseTests.cs`; ergänzt `BookDueRecurringInstanceUseCaseTests`, Tests von `SaveTransactionDetailUseCase` (per grep finden)

**Schnittstellen:**
- Verwendet `PriceChangeDetector.Detect` (Task 2) und `PriceCheckedUntil` (Task 1).
- Liefert `DetectPriceChangesUseCase(IRecurringTransactionRepository, ITransactionRepository, IClock? clock = null, ICloudSyncOrchestrator? cloudSyncOrchestrator = null, ILogger<DetectPriceChangesUseCase>? logger = null)` mit
  - `Task<int> ExecuteAsync(CancellationToken ct = default)`: alle Daueraufträge, gibt die Zahl der gespeicherten zurück.
  - `Task ExecuteForAsync(string recurringId, DateTime? editedBookingDate = null, CancellationToken ct = default)`.
- Buchungen kommen über `GetTransactionsAsync(heute − 12 Monate − 1 Tag, heute)`, einmal pro Lauf.
- Bei `editedBookingDate` ≤ `PriceCheckedUntil` wird `PriceCheckedUntil` vor der Erkennung auf `editedBookingDate − 1 Tag` gesetzt und gilt damit als Änderung.

- [ ] **Schritt 1: Tests.**
  - `Execute_NetflixHistory_SavesOnceWithEntriesAndWatermark`: Repository erhält genau einen Save; Sync-Notify für diesen Dauerauftrag.
  - `Execute_NothingNew_SavesNothing`: zweiter Lauf mit gleichem Stand ruft `SaveRecurringTransactionAsync` nicht auf.
  - `Execute_ErrorOnOne_ContinuesWithOthers`: Ein Dauerauftrag mit kaputten Daten (Buchungen werfen beim Abruf nicht; Repository-Save wirft für den ersten) blockiert den zweiten nicht.
  - `ExecuteFor_EditedOldBooking_RewindsWatermarkAndDetects`.
  - `BookDue_CallsDetectionForThatRecurring`: Nach dem Buchen von 2× 15,99 hat der Dauerauftrag den Eintrag.
  - `SaveTransaction_LinkedToRecurring_RunsDetection` und `SaveTransaction_Unlinked_DoesNotTouchRecurrings`.
- [ ] **Schritt 2: Lauf.** Erwartet: FAIL beziehungsweise Build-Fehler.
- [ ] **Schritt 3: Umsetzen.** Gespeichert wird nur bei `HasChanges`: `PriceHistory` = alt + neu sortiert nach `ValidFrom`, `PriceCheckedUntil` setzen, `CloudSyncNotify.StampUpdatedAt`, Save, `NotifyUpsertAsync`. Fehler pro Dauerauftrag werden geloggt und nicht weitergeworfen. In `App.xaml.cs` den Use Case per Konstruktor injizieren.
- [ ] **Schritt 4: Lauf** der betroffenen Filter, danach der iOS-Simulator-Build (wegen `App.xaml.cs`). Erwartet: grün und 0 Fehler.
- [ ] **Schritt 5: Commit:** `✨ feat(preise): Preiserkennung beim Start, Buchen und Bearbeiten`

### Task 4: Formular schreibt den Preisverlauf

**Dateien:** `SaveRecurringTransactionDetailUseCase.cs`; Test `SaveRecurringTransactionDetailUseCaseTests.cs`.

**Schnittstellen:**
- Neu: optionaler Parameter `List<PriceChange>? priceHistory = null` vor `cancellationToken`. Er wird nur mit Pro übernommen (`_licenseService.HasPro`), sonst ignoriert. Er ist zum Löschen gedacht und wird als Kopie gespeichert.
- Danach greift die Betragsregel der Spec. Sie gilt nur für einen bestehenden, festen Dauerauftrag mit geändertem `Betrag`:
  - ist der Verlauf leer, zuerst der Anfangseintrag `(Startdatum, alter Betrag)`;
  - dann `(heute, neuer Betrag)`, außer der letzte Eintrag hat schon diesen Betrag.
- Braucht `IClock? clock = null` als neuen optionalen Konstruktorparameter.

- [ ] **Schritt 1: Tests.**
  - `Execute_FixedAmountChanged_AddsBaselineAndEntry`
  - `Execute_FixedAmountChanged_HistoryExists_AddsOnlyEntry`
  - `Execute_AmountSameAsLastEntry_NoEntry`
  - `Execute_VariableAmountChanged_NoEntry`
  - `Execute_Create_NoEntry`
  - `Execute_WithPro_ProvidedHistory_ReplacesHistory` (Löschen eines Eintrags)
  - `Execute_WithoutPro_ProvidedHistoryIgnored_AmountChangeStillRecorded`
- [ ] **Schritt 2: Lauf.** Erwartet: FAIL.
- [ ] **Schritt 3: Umsetzen.** Die Reihenfolge ist wichtig: Erst den übergebenen Verlauf übernehmen, dann die Betragsregel anwenden. Den alten Betrag vor dem Überschreiben von `recurring.Betrag` merken.
- [ ] **Schritt 4: Lauf.** Erwartet: grün.
- [ ] **Schritt 5: Commit:** `✨ feat(preise): Betragsänderung im Formular in den Preisverlauf`

### Task 5: Hinweise berechnen (Core + LoadFixedCostsUseCase)

**Dateien:**
- neu `Finanzuebersicht.Core/Services/FixedCostHintCalculator.cs`
- `ContractDeadlineCalculator.cs`: neue Methode `public static bool IsPlausible(ContractTerms terms)`, die bei `MinimumTermEnd` vor 1900 oder nach 2200 false liefert.
- `FixedCostsViewModel.BuildContractInfo` (Paket 2) ruft `IsPlausible` vorher auf.
- `LoadFixedCostsUseCase.cs`: `FixedCostsOverview` bekommt `IReadOnlyList<FixedCostHint> Hints` und `FixedCostItem` bekommt `PriceIncrease? RecentIncrease`.
- Tests: neu `Finanzuebersicht.Tests/Core/Services/FixedCostHintCalculatorTests.cs`; Ergänzung der Tests von `LoadFixedCostsUseCase` (per grep finden, sonst neue Datei)

**Schnittstellen:**
- `public enum FixedCostHintKind { CancellationDeadline, YearlyPayment, PriceIncrease }`
- `public sealed record PriceIncrease(DateTime Since, decimal OldAmount, decimal NewAmount, decimal YearlyExtra);`
- `public sealed record FixedCostHint(FixedCostHintKind Kind, RecurringTransaction Recurring, DateTime Date, int DaysUntil, decimal Amount, PriceIncrease? Increase, DateTime? ReminderDate);`. Dabei ist `Date` der Kündigungstag, die Fälligkeit oder `Since`. `Amount` ist der Betrag der Jahreszahlung beziehungsweise der neue Preis.
- `public static class FixedCostHintCalculator`:
  - `const int PriceIncreaseDays = 90, UpcomingDays = 30, MaxHints = 5`
  - `static PriceIncrease? GetRecentIncrease(RecurringTransaction r, DateTime today)`
  - `static IReadOnlyList<FixedCostHint> Build(IEnumerable<RecurringTransaction> fixedCosts, DateTime today)`
- `YearlyExtra` = (neu − alt) × `FixedCostCalculator.YearlyAmount(r) / FixedCostCalculator.AmountPerOccurrence(r)`. Ist der Betrag pro Buchung 0, dann (neu − alt) × 12.

- [ ] **Schritt 1: Tests** (heute 2026-12-10):
  - `Increase_Within90Days_Hint` (Since 2026-09-11) und `Increase_91DaysAgo_NoHint`
  - `Decrease_NoHint`
  - `Increase_YearlyExtra_Monthly`: 13,99 → 15,99 ergibt 24,00
  - `Deadline_Within30Days_Hint_WithFutureReminder`, `Deadline_31Days_NoHint`, `Deadline_ReminderInPast_ReminderNull`
  - `Yearly_DueIn30Days_Hint`, `Yearly_DueIn31Days_NoHint`, `Yearly_DueToday_DaysUntil0`, `Monthly_NoYearlyHint`
  - `Order_DeadlinesThenYearlyThenIncreasesNewestFirst_Max5`
  - `Hints_InvalidContract_IgnoredWithoutException`: `MinimumTermEnd = default`
  - `LoadFixedCosts_ReturnsHintsAndRecentIncreaseOnItem`
- [ ] **Schritt 2: Lauf.** Erwartet: Build-Fehler.
- [ ] **Schritt 3: Umsetzen.** Jeder Dauerauftrag kommt in eigenes try/catch: eine Ausnahme überspringt nur ihn. Fälligkeit über `RecurringScheduleCalculator.GetNextDueDate(r, today)`.
- [ ] **Schritt 4: Lauf** von `FixedCostHintCalculatorTests`, `LoadFixedCosts`, `FixedCostsViewModelTests` und `ContractDeadlineCalculatorTests`. Erwartet: grün.
- [ ] **Schritt 5: Commit:** `✨ feat(fixkosten): Hinweise zu Preiserhöhung, Kündigungsfrist und Jahreszahlung`

### Task 6: Hinweiskarten und „+x €“ in der Fixkosten-Ansicht

**Dateien:** `FixedCostsViewModel.cs`, `Finanzuebersicht/Controls/FixedCostsView.xaml`, Texte, `FixedCostsViewModelTests.cs`.

**Schnittstellen:**
- Verwendet `FixedCostsOverview.Hints` und `FixedCostItem.RecentIncrease` (Task 5).
- Liefert `public sealed record FixedCostHintCard(FixedCostHintKind Kind, RecurringTransaction Recurring, string Title, string Detail)` mit `bool IsPriceIncrease`, außerdem `ObservableCollection<FixedCostHintCard> HintCards`, `bool HasHintCards` (nur Pro und mindestens eine Karte), `[RelayCommand] OpenHint(FixedCostHintCard?)`. `FixedCostRow` bekommt `string? PriceIncreaseText` (z. B. „+2,00 €“) und `bool HasPriceIncrease`, nur mit Pro.
- Texte (DE nach Spec):
  - `Lbl_HinweisTeurer` „{0} ist teurer geworden“, `Lbl_HinweisTeurerDetail` „{0} → {1} seit {2} · +{3} im Jahr“ (Monat als „MMMM“ der Kultur)
  - `Lbl_HinweisKuendbar` „{0}: kündbar bis {1}“, `Lbl_HinweisAusVertrag` „Aus deiner Vertragsangabe“, `Lbl_HinweisErinnerungAm` „ · Erinnerung am {0}“
  - `Lbl_HinweisJahreszahlung` „{0}: Jahreszahlung in {1} Tagen“, `Lbl_HinweisJahreszahlungHeute` „{0}: Jahreszahlung heute“, `Lbl_HinweisJahreszahlungMorgen` „{0}: Jahreszahlung morgen“, `Lbl_HinweisJahreszahlungDetail` „{0} am {1}“

- [ ] **Schritt 1: Tests.**
  - `Load_Pro_ShowsHintCards_WithTexts`: eine Karte je Art mit den erwarteten Schlüsseln und Werten
  - `Load_Free_NoHintCards_ProPreviewStays`: `IsProHintsLocked` true, `HasHintCards` false
  - `OpenHint_NavigatesToRecurring`
  - `Row_PriceIncrease_Pro_ShowsPlusText` und `Row_PriceIncrease_Free_NoPlusText`
- [ ] **Schritt 2: Lauf.** Erwartet: FAIL.
- [ ] **Schritt 3: Umsetzen.** XAML: Kartenliste (`BindableLayout`) über der Liste, wo bisher die Pro-Karte steht, sichtbar bei `HasHintCards`. Gestaltung nach Entwurf: Preiserhöhung mit Warnfarbe in Rahmen und Symbol, die anderen auf dem Kartenhintergrund. Symbole als Inline-`Path` oder kleine SVGs im Stil der `pro_*.svg` (Trend, Glocke, Kalender). Ein Tipp ruft `OpenHintCommand` auf. In der Zeile steht unter dem Betrag das „+x €“ in Warnfarbe. Den Kommentar zur 1.29-Vorschau an der Pro-Karte anpassen.
- [ ] **Schritt 4: Lauf** des Filters `FixedCostsViewModelTests` und `AppResourcesLocalizationTests`, danach der iOS-Simulator-Build. Erwartet: grün und 0 Fehler, keine Binding-Warnungen zu den neuen Properties.
- [ ] **Schritt 5: Commit:** `💄 feat(fixkosten): Hinweiskarten und Preiserhöhung in der Liste`

### Task 7: Preisverlauf auf der Detailseite

**Dateien:**
- `RecurringTransactionDetailViewModel.cs`
- `Finanzuebersicht/Views/RecurringTransactionDetailPage.xaml` (Abschnitt unter dem Formular, vor den Ausnahmen)
- Texte
- `RecurringTransactionDetailViewModelTests.cs`

**Schnittstellen:**
- Verwendet den Parameter `priceHistory` von `SaveRecurringTransactionDetailUseCase` (Task 4).
- Liefert `public sealed record PriceHistoryRow(PriceChange Entry, string DateText, string AmountText)`, `ObservableCollection<PriceHistoryRow> PriceHistoryRows`, `bool ShowPriceHistory` (bearbeiten und Pro), `bool HasPriceHistory`, `[RelayCommand] RemovePriceEntry(PriceHistoryRow?)`.
- Texte:
  - `Lbl_Preisverlauf` „Preisverlauf“
  - `Lbl_PreisverlaufSeit` „seit {0}“
  - `Lbl_PreisverlaufBis` „bis {0}“
  - `Lbl_PreisverlaufLeer` „Noch keine Preisänderung.“
  - `Lbl_PreisverlaufHinweis` „Wird gespeichert, sobald du den Betrag änderst oder mehrmals einen anderen Betrag buchst.“

- [ ] **Schritt 1: Tests.**
  - `Load_PriceHistory_RowsNewestFirst_SeitAndBis`: drei Einträge. Die erste Zeile ist „seit“ mit ihrem Datum, jede ältere „bis“ mit dem Tag vor dem nächstneueren Eintrag.
  - `RemovePriceEntry_ThenSave_PassesReducedHistory` (Pro)
  - `Free_ShowPriceHistoryFalse_SaveDoesNotPassHistory`
  - `Create_ShowPriceHistoryFalse`
- [ ] **Schritt 2: Lauf.** Erwartet: FAIL.
- [ ] **Schritt 3: Umsetzen.**
  - XAML-Abschnitt im Stil der Ausnahmen-Liste, aber als `BindableLayout` statt fester Höhe. Löschen per Knopf mit `Btn_Loeschen`.
  - `TrySaveAsync` übergibt `priceHistory` nur bei `ShowPriceHistory`.
  - `ShowPriceHistory` hängt an `IsEditing && _license.HasPro` und wird nach `ShowContractsPro` mit aktualisiert.
- [ ] **Schritt 4: Lauf** des Filters `RecurringTransactionDetailViewModelTests` und `AppResourcesLocalizationTests`, danach der iOS-Simulator-Build. Erwartet: grün und 0 Fehler.
- [ ] **Schritt 5: Commit:** `💄 feat(dauerauftrag): Preisverlauf anzeigen und Einträge löschen`

### Abschluss

- [ ] Ganze Test-Suite grün, iOS-Simulator-Build mit 0 Fehlern.
- [ ] Abschluss-Review des ganzen Branches (frischer Reviewer).
- [ ] Bericht an Thomas vor Push und PR.
