# „Aufgefallen“ im Monatsrückblick (1.29 Paket 6) Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Pro-Bereich „Aufgefallen“ im Monatsrückblick mit größter Ausgabe, Preiserhöhungen und Kategorien über ihrem Üblichen; Free sieht eine gesperrte Karte.

**Architecture:** Reine Rechenfunktion `MonthHighlightsCalculator` in Core, `LoadMonthHighlightsUseCase` in Application lädt Monat + 6 Vormonate, Kategorien und Daueraufträge. `MonthReviewViewModel` ruft ihn nur mit Pro auf; die Karte liegt außerhalb des geteilten Bildbereichs.

**Tech Stack:** .NET 10 MAUI, C#, xUnit + NSubstitute.

**Spec:** `docs/superpowers/specs/2026-12-11-review-highlights-design.md`

## Global Constraints

- Nur gebuchte Transaktionen, alle Konten, ohne `IsTransfer`; Ausgaben `Typ == Ausgabe`, Beträge `Math.Abs`.
- Größte Ausgabe ohne Buchungen mit `DauerauftragId`.
- Preiserhöhungen nur für Daueraufträge mit `Typ == Ausgabe` (aktiv oder nicht), `ValidFrom` im Monat, höher als der vorherige Verlaufseintrag; Preissenkungen nie.
- Mehr als üblich: Schnitt der 6 Vormonate nur über Monate mit Ausgaben, mindestens 3 solche Monate; Monat ≥ Schnitt × 1,5 und Monat − Schnitt ≥ 50; höchstens 3, nach Mehrbetrag sortiert.
- „Aufgefallen“ nie im geteilten Bild (`ShareContent`), nicht ohne Monatsdaten.
- Pro-Prüfung `ILicenseService.HasPro`; ohne Pro kein Use-Case-Aufruf, keine echten Zahlen.
- Texte DE/EN/ES (tú)/FR (vous), Begriffe wie in der App.
- Gitmoji-Commits auf Deutsch mit `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`.

## Review Focus

1. Kategorie gelöscht oder `KategorieId` leer → Ausgaben zählen unter „Unkategorisiert“, kein Absturz, Name nie leer.
2. Preisverlauf mit nur einem Eintrag (Ausgangspreis im Monat erkannt) → keine „Erhöhung“.
3. Monat mit Ausgaben nur aus Daueraufträgen → keine Zeile „Größte Ausgabe“, aber Preis- und Kategorie-Einträge möglich.
4. Pro-Wechsel (Kauf) während die Seite offen ist → beim nächsten Laden (Monatswechsel/Erscheinen) erscheinen Einträge; kein Absturz bei Fehler im Use Case (nur Karte leer, Free-Teil bleibt).
5. Gleichstand bei der größten Ausgabe → frühere Buchung, dann Titel (stabil zwischen Aufrufen).

Tests: 1, 2, 3, 5 in Task 1; 4 (Fehlerfall) in Task 3.

---

### Task 1: Rechenfunktion (Core)

**Files:**
- Create: `Finanzuebersicht.Core/Services/MonthHighlightsCalculator.cs`
- Test: `Finanzuebersicht.Tests/Core/Services/MonthHighlightsCalculatorTests.cs`

**Interfaces:**
- Produces (Namespace `Finanzuebersicht.Core.Services`):
  - `public sealed record LargestExpenseHighlight(string Title, decimal Amount, DateTime Date, string CategoryName, string CategoryIcon)`
  - `public sealed record PriceIncreaseHighlight(string RecurringId, string Title, decimal OldAmount, decimal NewAmount, DateTime Since, decimal YearlyExtra)`
  - `public sealed record CategorySpikeHighlight(string CategoryId, string CategoryName, string CategoryIcon, decimal Amount, decimal Average, decimal Extra)`
  - `public sealed record MonthHighlights(LargestExpenseHighlight? LargestExpense, IReadOnlyList<PriceIncreaseHighlight> PriceIncreases, IReadOnlyList<CategorySpikeHighlight> CategorySpikes) { public bool IsEmpty { get; } }`
  - `public static class MonthHighlightsCalculator` mit `MonthHighlights Calculate(DateTime month, IReadOnlyList<Transaction> transactions, IReadOnlyList<Category> categories, IReadOnlyList<RecurringTransaction> recurring)`; Konstanten `HistoryMonths = 6`, `MinHistoryMonths = 3`, `SpikeFactor = 1.5m`, `MinExtra = 50m`, `MaxSpikes = 3`.
  - `transactions` enthält Monat und Vormonate; die Funktion filtert selbst (Monat = `month` erster Tag bis Monatsende).
  - Unbekannte/leere Kategorie (Core kennt keine Texte): Fallback `CategoryName = ""`, `CategoryIcon = "❓"`, `CategoryId = ""`; die Oberfläche setzt für leeren Namen den Text „Unkategorisiert“ (vorhandener Key, im Dashboard verwendet — suchen).
  - `YearlyExtra = Round((New − Old) × (YearlyAmount / AmountPerOccurrence), 2, AwayFromZero)` mit `FixedCostCalculator` (12 bei 0), wie `FixedCostHintCalculator.GetRecentIncrease`.
  - Größte Ausgabe: `Title` leer → Kategoriename.

- [ ] **Step 1: Tests schreiben** (Monat November 2026)
  - `LargestExpense_IgnoresTransfersIncomeAndRecurring` → Waschmaschine 649 statt Miete 900 (DauerauftragId), Umbuchung 1000, Einnahme 2000.
  - `LargestExpense_Tie_PrefersEarlierThenTitle`
  - `LargestExpense_OnlyRecurringBookings_IsNull`
  - `LargestExpense_EmptyTitle_UsesCategoryName`
  - `PriceIncrease_InMonth_Listed` (Verlauf 13,99 ab 01.05., 15,99 ab 03.11.; monatlich) → Old 13.99, New 15.99, Since 03.11., YearlyExtra 24.00.
  - `PriceIncrease_OutsideMonth_NotListed`, `PriceDecrease_NotListed`, `PriceIncrease_SingleHistoryEntry_NotListed`, `PriceIncrease_IncomeRecurring_NotListed`
  - `PriceIncrease_TwoInMonth_FirstOldToLastNew` (10 → 12 am 05.11. → 14 am 20.11.) → Old 10, New 14, Since 05.11.
  - `PriceIncreases_SortedByYearlyExtra`
  - `Spike_AboveThresholds_Listed` (Restaurants: Vormonate 120,130,140 (Rest leer), Monat 310) → Average 130, Extra 180.
  - `Spike_FewerThanThreeHistoryMonths_NotListed`, `Spike_BelowFactor_NotListed` (Ø 200, Monat 290), `Spike_BelowMinExtra_NotListed` (Ø 40, Monat 80)
  - `Spike_AverageOnlyOverMonthsWithExpenses` (6 Vormonate, 3 davon 0) → Average aus den 3.
  - `Spikes_MaxThree_SortedByExtra`
  - `Spike_UnknownCategory_GroupedWithEmptyName` (KategorieId "weg" und "" → ein Eintrag, `CategoryName == ""`)
  - `NoData_IsEmpty`
- [ ] **Step 2: Rot** — `dotnet test Finanzuebersicht.Tests/Finanzuebersicht.Tests.csproj --filter MonthHighlightsCalculatorTests` → Kompilierfehler.
- [ ] **Step 3: Implementieren.** Unbekannte Kategorie = `KategorieId` nicht in `categories` → gruppiert unter `""`.
- [ ] **Step 4: Grün**, Suite grün.
- [ ] **Step 5: Commit** `✨ feat(review): Auffälligkeiten des Monats berechnen`

### Task 2: Use Case (Application)

**Files:**
- Create: `Finanzuebersicht.Application/UseCases/Dashboard/LoadMonthHighlightsUseCase.cs`
- Modify: DI-Registrierung neben `LoadMonthReviewUseCase` (suchen)
- Test: `Finanzuebersicht.Tests/Application/UseCases/LoadMonthHighlightsUseCaseTests.cs`

**Interfaces:**
- Consumes: `MonthHighlightsCalculator.Calculate` (Task 1).
- Produces: `public class LoadMonthHighlightsUseCase(ITransactionRepository transactions, ICategoryRepository categories, IRecurringTransactionRepository recurring)` mit `Task<MonthHighlights> ExecuteAsync(DateTime month, CancellationToken cancellationToken = default)`; lädt mit einem Aufruf `GetTransactionsAsync(ersterTag − 6 Monate, Monatsende)`.
- [ ] **Step 1: Tests** `ExecuteAsync_LoadsMonthAndSixPreviousMonths` (Received `GetTransactionsAsync(2026-05-01, 2026-11-30)` bei Monat 15.11.2026), `ExecuteAsync_PassesDataToCalculator` (eine Ausgabe → LargestExpense gesetzt).
- [ ] **Step 2: Rot.** **Step 3: Implementieren + DI.** **Step 4: Grün**, Suite grün.
- [ ] **Step 5: Commit** `✨ feat(review): Use Case für „Aufgefallen“`

### Task 3: ViewModel, Seite und Texte

**Files:**
- Modify: `Finanzuebersicht.Presentation/ViewModels/MonthReviewViewModel.cs`, `Finanzuebersicht/Views/MonthReviewPage.xaml`, `ResourceKeys.cs`, resx ×4
- Test: `Finanzuebersicht.Tests/ViewModels/MonthReviewViewModelTests.cs`

**Interfaces:**
- Consumes: `LoadMonthHighlightsUseCase` (Task 2), `ILicenseService`, `IProOverviewService`.
- Produces in `MonthReviewViewModel` (neue optionale Konstruktorparameter `LoadMonthHighlightsUseCase? loadHighlights = null, ILicenseService? license = null, IProOverviewService? proOverview = null` vor `logger`):
  - `bool ShowHighlights` (HasData && loadHighlights != null), `bool IsHighlightsLocked` (!HasPro), `bool HasNoHighlights` (Pro, geladen, leer), `IReadOnlyList<MonthHighlightItem> Highlights`, `IAsyncRelayCommand OpenProOverviewCommand` (Grund `Pro_ReasonReviewHighlights`, Quelle `Gate`).
  - `public sealed record MonthHighlightItem(string Icon, string Label, string Title, string Value, string Detail)` mit `Description` (Label, Title, Value, Detail verbunden) für Barrierefreiheit.
  - Laden in `Load()` nach dem Free-Teil; Fehler im Highlights-Use-Case → loggen, `Highlights = []`, Free-Teil bleibt.
  - Formate: Betrag `"C"` mit `CurrencyCulture.Instance`; Datum `"d. MMMM"` (de) über `Culture`, sonst `"M"`-Muster der Kultur; Preis „{alt} → {neu}“.
- XAML: neue Karte direkt nach dem Ende von `ShareContent` und vor dem Teilen-Knopf (Stil `ReviewCard`), Titel + PRO-Abzeichen (Muster `RecurringTransactionFormView.xaml`), Liste per `BindableLayout`, Leerzeile, gesperrte Variante wie `FixedCostsView.xaml` mit `Pro_SeeWhatsIncluded`.
- Texte (neu):

| Key | de | en | es | fr |
|---|---|---|---|---|
| Review_HighlightsTitle | Aufgefallen | Worth noting | Destacado | À noter |
| Review_HighlightLargest | Größte Ausgabe | Largest expense | Mayor gasto | Plus grosse dépense |
| Review_HighlightPrice | Preis gestiegen | Price increased | Precio subido | Prix augmenté |
| Review_HighlightSpike | Mehr als üblich | More than usual | Más de lo habitual | Plus que d’habitude |
| Review_Fmt_PriceDetail | ab {0} · +{1} im Jahr | from {0} · +{1} a year | desde el {0} · +{1} al año | depuis le {0} · +{1} par an |
| Review_Fmt_SpikeDetail | +{0} ggü. Ø der letzten 6 Monate | +{0} vs. the 6-month average | +{0} frente a la media de 6 meses | +{0} par rapport à la moyenne sur 6 mois |
| Review_HighlightsEmpty | Diesen Monat ist nichts Ungewöhnliches aufgefallen. | Nothing unusual stood out this month. | Este mes no ha habido nada fuera de lo normal. | Rien d’inhabituel ce mois-ci. |
| Review_HighlightsLocked | Mit Pro siehst du hier deine größte Ausgabe, gestiegene Preise und Kategorien über dem Üblichen. | With Pro, you see your largest expense, price increases and categories above usual here. | Con Pro verás aquí tu mayor gasto, las subidas de precio y las categorías por encima de lo habitual. | Avec Pro, vous voyez ici votre plus grosse dépense, les hausses de prix et les catégories au-dessus de l’habitude. |
| Pro_ReasonReviewHighlights | „Aufgefallen“ im Monatsrückblick ist Teil von Pro. | “Worth noting” in the monthly review is part of Pro. | «Destacado» en el resumen mensual forma parte de Pro. | « À noter » dans le bilan mensuel fait partie de Pro. |

  Bezeichnungen der Rückblick-Seite in ES/FR („Resumen mensual“, „Bilan mensuel“) beibehalten. Falls das Pro-Blatt eine Funktionsliste mit Rückblick hat, dort nichts ändern (Spec: nur falls nötig).
- [ ] **Step 1: Tests**
  - `Load_WithoutPro_LockedAndHighlightsNotLoaded` (Use Case nie aufgerufen, `IsHighlightsLocked`)
  - `Load_WithPro_ListsHighlightsInOrder` (größte Ausgabe, Preis, Kategorie → 3 Items, Labels in Reihenfolge)
  - `Load_WithPro_NoHighlights_ShowsEmptyLine`
  - `Load_HighlightsFail_FreePartStays` (Use Case wirft → `HasData` true, `Highlights` leer)
  - `Load_SpikeWithEmptyCategory_UsesUncategorizedText`
  - `OpenProOverview_ShowsGateWithReason`
- [ ] **Step 2: Rot.** **Step 3: Implementieren** (VM, XAML, Texte). **Step 4: Grün**, Suite grün.
- [ ] **Step 5: iOS-Build** `dotnet build Finanzuebersicht/Finanzuebersicht.csproj -f net10.0-ios -c Debug -p:RuntimeIdentifier=iossimulator-x64 -p:SkipWidgetBuild=true` → `0 Fehler`; Simulator: Rückblick mit Pro ansehen (Karte unter Kategorien, Teilen-Bild ohne Karte).
- [ ] **Step 6: Commit** `✨ feat(review): Bereich „Aufgefallen“ im Monatsrückblick (Pro)`
