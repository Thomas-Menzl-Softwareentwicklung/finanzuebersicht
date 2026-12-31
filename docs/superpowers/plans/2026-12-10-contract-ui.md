# Vertragsangaben in der Oberfläche: Umsetzungsplan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Ziel:** Vertragsangaben am Dauerauftrag sind für Pro eingebbar. Die App zeigt den letzten Kündigungstag im Formular und in der Fixkosten-Liste. Free sieht einen Pro-Hinweis.

**Architektur:** Ein reiner Rechenbaustein in Core (`ContractDeadlineCalculator`). Ein eigenes Sub-ViewModel `ContractEditorViewModel`, damit `RecurringTransactionDetailViewModel` (405 Zeilen) nicht weiter wächst. Das Formular `RecurringTransactionFormView.xaml` bindet an `Contract.*`. Die Pro-Sperre läuft über den neuen Wert `AppFeature.Contracts`. Das Speichern prüft sie zusätzlich.

**Tech Stack:** .NET 10, MAUI, CommunityToolkit.Mvvm, xUnit, NSubstitute, resx.

**Spec:** `docs/superpowers/specs/2026-12-10-contract-ui-design.md`

## Globale Vorgaben

- Arbeitsverzeichnis `Finanzuebersicht-129` (lokaler Worktree, Repo-Root), Branch `claude/1.29-contract-ui`, .NET 10.
- Testlauf: `dotnet test Finanzuebersicht.Tests/Finanzuebersicht.Tests.csproj`, die Ausgabe in eine Datei umleiten.
- Der App-Build läuft für den iOS-Simulator: `dotnet build Finanzuebersicht/Finanzuebersicht.csproj -f net10.0-ios -c Debug -p:RuntimeIdentifier=iossimulator-x64`. **Kein Mac-Catalyst-Debug-Build**, weil dessen Ziel `InstallToApplications` `~/Applications/Finanzübersicht.app` löscht.
- Neue Texte gibt es immer in DE/EN/ES/FR (`Finanzuebersicht/Resources/Strings/AppResources*.resx`), die Schlüssel stehen in `ResourceKeys.cs`. Für DE gilt der Wortlaut der Spec.
- Keine festen Farben in XAML, nur `AppThemeBinding` mit vorhandenen Ressourcen. Die Warnfarbe ist `Warning`/`WarningDark`.
- „Heute“ kommt immer aus `IClock` (Tests mit `FixedClock`), nie aus `DateTime.Today`.
- Commits mit Gitmoji und Conventional Commits auf Deutsch. Die letzte Zeile ist `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`.

## Review-Schwerpunkte

1. **Free speichert einen Dauerauftrag, der schon Vertragsangaben hat.** Der Vertrag bleibt unverändert, es kommt kein Pro-Fehler. Test: Task 3, `Execute_WithoutPro_UnchangedContract_Passes`.
2. **Werte außerhalb der Auswahllisten** (`RenewalMonths = 18`, `CancellationReminderDays = 10`) gehen beim Laden und Speichern nicht verloren. Test: Task 4, `Load_ContractWithOffListValues_KeepsThem`.
3. **Der Schalter wird aus- und wieder eingeschaltet.** Die vorher eingegebenen Werte sind bis zum Speichern wieder da und werden nicht durch Standardwerte ersetzt. Test: Task 4, `ToggleOffAndOn_KeepsEnteredValues`.
4. **Kündigungsfrist leer oder 0 in der Eingabe.** Es kommt die Fehlermeldung, nichts wird gespeichert und es gibt keinen Absturz. Test: Task 4, `Save_NoticePeriodZero_ShowsErrorAndDoesNotSave`.
5. **Ein Vertrag, dessen erste Laufzeit lange vorbei ist** (2019, 12 Monate Verlängerung). Die Fixkosten-Liste zeigt das nächste gültige Datum, nicht eines in der Vergangenheit. Test: Task 1, `Calculate_TermLongPast_RollsForwardToFutureDeadline`.

---

### Task 1: Rechenbaustein letzter Kündigungstag

**Dateien:**
- Neu: `Finanzuebersicht.Core/Services/ContractDeadlineCalculator.cs`. Darin liegen `ContractDeadlineKind` und das Record `ContractDeadline`, Namespace `Finanzuebersicht.Core.Services`.
- Test: `Finanzuebersicht.Tests/Core/Services/ContractDeadlineCalculatorTests.cs`

**Schnittstellen:**
- Liefert:
  - `public enum ContractDeadlineKind { FixedDate, AnyTime }`
  - `public sealed record ContractDeadline(ContractDeadlineKind Kind, DateTime? LastCancellationDay, DateTime TermEnd, DateTime? ReminderDate);`
  - `public static class ContractDeadlineCalculator { public static ContractDeadline Calculate(ContractTerms terms, DateTime today); public static DateTime SubtractNotice(DateTime date, int notice, NoticePeriodUnit unit); public static DateTime AddNotice(DateTime date, int notice, NoticePeriodUnit unit); }`

- [ ] **Schritt 1: Tests schreiben.** Alle Daten nur als Datum. Kürzel: `T(end, notice, unit, renewal, reminder)`.
  - `Calculate_DesignExample_ReturnsDec31AndReminderDec17`: `T(2027-03-31, 3, Months, 12, 14)` mit heute 2026-12-10 ergibt FixedDate, LastCancellationDay 2026-12-31, ReminderDate 2026-12-17, TermEnd 2027-03-31.
  - `Calculate_OnLastDay_StillThatDay`: heute 2026-12-31 ergibt dasselbe Ergebnis.
  - `Calculate_DayAfter_RollsForwardOneRenewal`: heute 2027-01-01 ergibt LastCancellationDay 2027-12-31, TermEnd 2028-03-31.
  - `Calculate_TermLongPast_RollsForwardToFutureDeadline`: `T(2019-03-31, 3, Months, 12, 0)` mit heute 2026-12-10 ergibt 2026-12-31 und TermEnd 2027-03-31, ReminderDate null.
  - `Calculate_DaysAndWeeks`: `T(2027-03-31, 14, Days, 12, 0)` ergibt 2027-03-17. `T(2027-03-31, 4, Weeks, 12, 0)` ergibt 2027-03-03.
  - `SubtractNotice_MonthEnds`: (2027-08-31, 6, Months) ergibt 2027-02-28. (2028-08-31, 6, Months) ergibt 2028-02-29. (2027-04-30, 1, Months) ergibt 2027-03-30.
  - `Calculate_RollForwardFromOriginal_KeepsDay31`: `T(2020-03-31, 1, Months, 12, 0)` mit heute 2026-12-10 ergibt TermEnd 2027-03-31.
  - `Calculate_MonthlyCancellable_BeforeTermEnd_IsFixedDate`: `T(2027-03-31, 1, Months, 0, 7)` mit heute 2026-12-10 ergibt FixedDate 2027-02-28 und Reminder 2027-02-21.
  - `Calculate_MonthlyCancellable_AfterTermEnd_IsAnyTime`: dieselben Werte mit heute 2027-06-15 ergibt AnyTime, LastCancellationDay null, ReminderDate null, TermEnd 2027-07-15.
- [ ] **Schritt 2: Lauf** mit `--filter FullyQualifiedName~ContractDeadlineCalculatorTests`. Erwartet: Build-Fehler, weil der Typ fehlt.
- [ ] **Schritt 3: Umsetzen** nach den Regeln 1 bis 4 der Spec. Beim Weiterrücken wird für jedes k neu ab `MinimumTermEnd` gerechnet (`AddMonths(k*renewal)`). Uhrzeiten ignorieren, `.Date` verwenden.
- [ ] **Schritt 4: Lauf.** Erwartet: grün.
- [ ] **Schritt 5: Commit:** `✨ feat(vertrag): letzten Kündigungstag berechnen`

### Task 2: Pro-Freischaltung „Verträge“

**Dateien:**
- Ändern: `Finanzuebersicht.Core/Licensing/AppFeature.cs` (`Contracts = 5`), `Finanzuebersicht.Infrastructure/Licensing/LicenseService.cs` (`AppFeature.Contracts => HasPro`). `UnrestrictedLicenseService` braucht keine Änderung, weil dort alles außer CloudSync freigeschaltet ist. Das wird geprüft.
- Ändern: `Finanzuebersicht.Presentation/ViewModels/Pro/ProOverviewRequest.cs` (Mapping), `ProOverviewViewModel.cs` (neue Zeile)
- Neu: `Finanzuebersicht/Resources/Images/pro_contracts.svg` (Kalender mit Haken, im Stil von `pro_cashflow.svg`)
- Ändern: `Finanzuebersicht/Controls/FixedCostsView.xaml` und `Pro_FixkostenKarteSub` in den vier resx-Dateien (ein Satz zu Kündigungsfristen ergänzt)
- Texte: `Pro_FeatureContracts` und `Pro_FeatureContractsSub`
- Tests: vorhandene Lizenz-, ProOverview- und Request-Tests (über `grep -rl "Pro_FeatureCashflow\|HasFeature" Finanzuebersicht.Tests` finden)

**Schnittstellen:** Liefert `AppFeature.Contracts`, `ResourceKeys.Pro_FeatureContracts` und `Pro_FeatureContractsSub`.

- [ ] **Schritt 1: Tests.**
  - `LicenseService` mit Pro liefert `HasFeature(Contracts)` true, ohne Pro false.
  - `UnrestrictedLicenseService.HasFeature(Contracts)` ist true.
  - Die Pro-Übersicht enthält eine Zeile mit dem Titel `Pro_FeatureContracts` und dem Symbol `pro_contracts.png`.
  - Das Request-Mapping für `Contracts` ergibt `Pro_FeatureContracts`.
- [ ] **Schritt 2: Lauf.** Erwartet: Build-Fehler, weil der Wert fehlt.
- [ ] **Schritt 3: Umsetzen.** DE-Texte: „Verträge und Kündigungsfristen“ und „Letzter Kündigungstag und Erinnerung für jeden Vertrag“. Der Satz auf der Fixkosten-Karte (DE) lautet „Dazu Kündigungsfristen mit letztem Kündigungstag.“ und wird an den vorhandenen Text angehängt.
- [ ] **Schritt 4: Lauf** der Filter auf die betroffenen Testklassen und `AppResourcesLocalizationTests`. Erwartet: grün.
- [ ] **Schritt 5: Commit:** `✨ feat(pro): Verträge als Pro-Funktion`

### Task 3: Speichern mit Vertrag

**Dateien:**
- Ändern: `Finanzuebersicht.Application/UseCases/RecurringTransactions/SaveRecurringTransactionDetailUseCase.cs`
- Test: `Finanzuebersicht.Tests/Application/UseCases/SaveRecurringTransactionDetailUseCaseTests.cs`

**Schnittstellen:**
- Verwendet `AppFeature.Contracts` (Task 2).
- Liefert den neuen optionalen Parameter `ContractTerms? contract = null` und `bool contractProvided = false` vor `cancellationToken`. Ist `contractProvided` false, bleibt `recurring.Contract` unberührt. So bleiben bestehende Aufrufer gleich.

- [ ] **Schritt 1: Tests.**
  - `Execute_WithPro_SetsContract`
  - `Execute_WithPro_ContractNull_ClearsContractKeepsPriceHistory`
  - `Execute_WithoutPro_NewContract_ThrowsFeatureGate`: `FeatureGateException` mit `Feature == Contracts`, und es wird nichts gespeichert.
  - `Execute_WithoutPro_UnchangedContract_Passes`: Die Werte sind gleich denen von `existing.Contract`, die Instanz darf eine andere sein.
  - `Execute_ContractNotProvided_LeavesContractUntouched`
  - Die Lizenz wird als Substitute mit `HasFeature(AppFeature.Contracts)` gesteuert.
- [ ] **Schritt 2: Lauf.** Erwartet: FAIL beziehungsweise Build-Fehler.
- [ ] **Schritt 3: Umsetzen.**
  - Die Wertgleichheit wird über eine private Methode geprüft, die alle fünf Felder vergleicht.
  - Die Sperre per `_licenseService.EnsureFeature(AppFeature.Contracts)` (vorhandene Methode, wirft `FeatureGateException`) greift, wenn `contractProvided`, `contract != null` und der Vertrag ungleich dem bestehenden ist.
  - Die Prüfung läuft vor jeder Änderung an `recurring`.
  - Ein Vertrag wird beim Speichern als neue Instanz übernommen (Kopie der fünf Felder).
- [ ] **Schritt 4: Lauf** des Filters `SaveRecurringTransactionDetailUseCaseTests`. Erwartet: grün.
- [ ] **Schritt 5: Commit:** `✨ feat(dauerauftrag): Vertragsangaben speichern, nur mit Pro`

### Task 4: ContractEditorViewModel und Einbindung ins Detail-ViewModel

**Dateien:**
- Neu: `Finanzuebersicht.Presentation/ViewModels/ContractEditorViewModel.cs`
- Ändern: `Finanzuebersicht.Presentation/ViewModels/RecurringTransactionDetailViewModel.cs`. Neuer optionaler Konstruktorparameter `ILicenseService? licenseService = null`, angehängt am Ende. Neue Property `public ContractEditorViewModel Contract { get; }`. Laden im `RecurringTransaction`-Setter, `ResetForCreateAsync`, Prüfung und Weitergabe in `TrySaveAsync`.
- Texte: alle Formulartexte aus der Spec, also Abschnittskopf, Schalter, Feldnamen, Einheiten, Auswahlwerte, die drei Satzvarianten, der Hinweis, die Free-Zeile und zwei Fehlermeldungen.
- Tests: neu `Finanzuebersicht.Tests/ViewModels/ContractEditorViewModelTests.cs`, ergänzt `RecurringTransactionDetailViewModelTests.cs` (die `CreateSut` dort um Lizenz und Repository-Zugriff erweitern)

**Schnittstellen:**
- Verwendet `ContractDeadlineCalculator` (Task 1), `AppFeature.Contracts` (Task 2) und die neuen Parameter von `SaveRecurringTransactionDetailUseCase` (Task 3).
- Liefert `ContractEditorViewModel : ObservableObject` mit dem Konstruktor `(ILocalizationService loc, IClock clock)` und:
  - `bool HasContract` (Schalter), `bool IsEditable`, `bool IsLocked` (Free ohne Angaben), `bool ShowReadOnly` (Free mit Angaben)
  - `DateTime MinimumTermEnd`, `string NoticePeriodText`, `NoticeUnitOption? SelectedNoticeUnit`, `IReadOnlyList<NoticeUnitOption> NoticeUnits`
  - `MonthsOption? SelectedRenewal`, `ObservableCollection<MonthsOption> RenewalOptions`, `DaysOption? SelectedReminder`, `ObservableCollection<DaysOption> ReminderOptions`
  - `string DeadlineText` (Satz plus Hinweis)
  - `void Load(ContractTerms? terms, DateTime startdatum, bool canEdit)`, `void ResetForCreate(DateTime startdatum, bool canEdit)`
  - `bool TryBuild(out ContractTerms? terms, out string? errorKey)`, wobei `errorKey` ein ResourceKey ist
  - `bool IsDirty` (true nach einer Benutzeränderung)
  - Die Records `NoticeUnitOption(NoticePeriodUnit Value, string DisplayName)`, `MonthsOption(int Months, string DisplayName)` und `DaysOption(int Days, string DisplayName)` liegen in derselben Datei.

- [ ] **Schritt 1: Tests in `ContractEditorViewModelTests`** (Lokalisierung gibt den Schlüssel zurück, wie in den vorhandenen Tests). Uhr steht auf 2026-12-10.
  - `ResetForCreate_DefaultsWhenSwitchedOn`: Schalter an, dann Laufzeit bis = Startdatum + 12 Monate − 1 Tag, weitergerückt bis nach heute. Frist "3"/Months, Verlängerung 12, Erinnerung 14.
  - `Load_ContractFillsFields`
  - `Load_ContractWithOffListValues_KeepsThem`: Bei 18 und 10 sind die Optionen eingefügt und ausgewählt. `TryBuild` liefert 18 und 10.
  - `DeadlineText_UpdatesOnChange`: Den Text für das Entwurfsbeispiel prüfen (Schlüssel und Datum enthalten). Danach Frist auf 1 setzen, der Text ändert sich.
  - `ToggleOffAndOn_KeepsEnteredValues`
  - `TryBuild_SwitchOff_ReturnsNull`
  - `TryBuild_NoticePeriodZero_ReturnsError`: Gilt auch für leer und für 100.
  - `TryBuild_TermEndBeforeStart_ReturnsError`
  - `Load_WithoutPro_WithContract_ShowsReadOnly`, `Load_WithoutPro_WithoutContract_IsLocked`
- [ ] **Schritt 2: Tests in `RecurringTransactionDetailViewModelTests`.**
  - `Save_PassesContractFromEditor`: Pro und Schalter an, dann bekommt das Repository einen Dauerauftrag mit diesem Vertrag.
  - `Save_NoticePeriodZero_ShowsErrorAndDoesNotSave`: Es erscheint ein Dialog, das Repository wird nicht aufgerufen.
  - `Save_WithoutPro_ExistingContract_KeepsIt`
- [ ] **Schritt 3: Lauf.** Erwartet: Build-Fehler beziehungsweise FAIL.
- [ ] **Schritt 4: Umsetzen.**
  - `DeadlineText` wird bei jeder Änderung neu berechnet: per partial `On…Changed` aus `ContractDeadlineCalculator.Calculate` mit `clock.Today`, Datum `d` im Format der aktuellen Kultur.
  - Im Detail-ViewModel ruft `TrySaveAsync` zuerst `Contract.TryBuild` auf. Bei einem Fehler zeigt es einen Dialog wie bei den anderen Prüfungen. Danach geht es an das Use Case mit `contract` und `contractProvided: Contract.IsEditable`.
  - Den Konstruktor-Parameter `licenseService` in DI nicht ändern, er wird automatisch aufgelöst. Gegebenenfalls in `PresentationServiceCollectionExtensions` prüfen.
- [ ] **Schritt 5: Lauf** der Filter `ContractEditorViewModelTests` und `RecurringTransactionDetailViewModelTests` sowie `AppResourcesLocalizationTests`. Erwartet: grün.
- [ ] **Schritt 6: Commit:** `✨ feat(dauerauftrag): Vertragsangaben im Formular bearbeiten`

### Task 5: Abschnitt im Formular (XAML)

**Dateien:**
- Ändern: `Finanzuebersicht/Controls/RecurringTransactionFormView.xaml`. Der Abschnitt kommt ans Ende des Formulars, Aufbau wie in der Spec.
- Kein Unit-Test. Geprüft wird über den iOS-Simulator-Build und einen Blick im Simulator.

**Schnittstellen:** Verwendet die Properties von `ContractEditorViewModel` (Task 4) über `Contract.`. Die Free-Zeile bindet einen Tipp an einen neuen `ShowContractsProCommand` im Detail-ViewModel. Dieser Befehl öffnet `ProOverviewRequest` mit dem Grund `AppFeature.Contracts` und bekommt in Task 5 einen kleinen Test `ShowContractsPro_OpensOverviewWithContractsReason`.

- [ ] **Schritt 1: Test** `ShowContractsPro_OpensOverviewWithContractsReason` in `RecurringTransactionDetailViewModelTests` schreiben. Lauf: FAIL.
- [ ] **Schritt 2: Befehl umsetzen.** Lauf: grün.
- [ ] **Schritt 3: XAML umsetzen.**
  - Kopf mit Pro-Kennzeichen.
  - Schalter `Contract.HasContract`, sichtbar bei `Contract.IsEditable`.
  - Für die Felder Laufzeit `DatePicker` und Frist `Entry` (numerisch) plus `controls:SelectionField` für Einheit, Verlängerung und Erinnerung, wie beim Intervall. Sichtbar bei `HasContract`.
  - Der Satz `Contract.DeadlineText`.
  - Free-Zeile bei `IsLocked`. Bei `ShowReadOnly` werden Felder und Satz gezeigt, aber deaktiviert.
  - Den Stil der vorhandenen Felder übernehmen.
- [ ] **Schritt 4: iOS-Simulator-Build** (siehe Globale Vorgaben). Erwartet: 0 Fehler, keine neuen Binding-Warnungen für `Contract.*`. Für kompilierte Bindings `x:DataType` beachten.
- [ ] **Schritt 5: Commit:** `💄 feat(dauerauftrag): Abschnitt Vertrag im Formular`

### Task 6: Kündigungstag in der Fixkosten-Liste

**Dateien:**
- Ändern: `Finanzuebersicht.Presentation/ViewModels/FixedCostsViewModel.cs`. `FixedCostRow` bekommt die zusätzlichen Felder `string? ContractText` und `bool IsContractDueSoon`. `BuildRow` setzt sie über `ContractDeadlineCalculator` und `IClock`. Den vorhandenen optionalen `clock`-Parameter verwenden oder ergänzen.
- Ändern: `Finanzuebersicht/Controls/FixedCostsView.xaml`, eine Zeile im ItemTemplate. Farbe bei `IsContractDueSoon`: `Warning`/`WarningDark` per DataTrigger.
- Texte: `Lbl_FixkostenKuendbarBis` („kündbar bis {0}“) und `Lbl_FixkostenJederzeitKuendbar` („jederzeit kündbar“).
- Test: vorhandene `FixedCostsViewModelTests` (Datei per grep finden)

- [ ] **Schritt 1: Tests.**
  - `Row_WithContract_ShowsKuendbarBis`
  - `Row_WithContractWithin30Days_IsDueSoon`: Kündigungstag in 30 Tagen ergibt true, in 31 Tagen false.
  - `Row_MonthlyCancellableAfterTerm_ShowsJederzeit`
  - `Row_WithoutContract_NoText`
- [ ] **Schritt 2: Lauf.** Erwartet: FAIL.
- [ ] **Schritt 3: Umsetzen** und den Text ins XAML einbauen.
- [ ] **Schritt 4: Lauf** des Filters und anschließend der iOS-Simulator-Build. Erwartet: grün und 0 Fehler.
- [ ] **Schritt 5: Commit:** `✨ feat(fixkosten): Kündigungstag in der Liste`

### Abschluss

- [ ] Gesamter Testlauf grün.
- [ ] iOS-Simulator-Build mit 0 Fehlern. Im Simulator den Dauerauftrag mit Vertrag einmal anlegen, bearbeiten und in den Fixkosten ansehen (Pro über den Debug-Schalter).
- [ ] Abschluss-Review des ganzen Branches.
- [ ] Danach Push und PR gegen develop nach dem Muster von #461, Merge, wenn alles grün ist. Thomas hat das für Paket 2 freigegeben („setz es um“, mit dem Ablauf wie bei Paket 1). Vor dem Push trotzdem kurz berichten.
