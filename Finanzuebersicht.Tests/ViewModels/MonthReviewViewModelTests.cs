using System.Globalization;
using Finanzuebersicht.Application.UseCases.Dashboard;
using Finanzuebersicht.Core.Licensing;
using Finanzuebersicht.Models;
using Finanzuebersicht.Navigation;
using Finanzuebersicht.Resources.Strings;
using Finanzuebersicht.ViewModels;

namespace Finanzuebersicht.Tests.ViewModels;

public class MonthReviewViewModelTests
{
    private static readonly CultureInfo German = CultureInfo.GetCultureInfo("de-DE");
    private readonly InMemoryFinanceStore _store = new();
    private readonly FixedClock _clock = new(new DateTime(2026, 12, 3));

    public MonthReviewViewModelTests()
    {
        _store.SetCategories(
        [
            new Category { Id = "gehalt", Name = "Gehalt", Typ = TransactionType.Einnahme },
            new Category { Id = "essen", Name = "Lebensmittel", Typ = TransactionType.Ausgabe },
            new Category { Id = "mobil", Name = "Mobilität", Typ = TransactionType.Ausgabe }
        ]);
        _store.SetTransactions(
        [
            Tx(2026, 11, 1, 2000m, "gehalt", TransactionType.Einnahme),
            Tx(2026, 11, 4, 456m, "essen"),
            Tx(2026, 11, 6, 78m, "mobil"),
            Tx(2026, 10, 1, 2000m, "gehalt", TransactionType.Einnahme),
            Tx(2026, 10, 4, 400m, "essen"),
            Tx(2026, 10, 6, 100m, "mobil")
        ]);
    }

    [Fact]
    public async Task Load_ShowsSavingsAndComparison()
    {
        var sut = await OpenAsync(new DateTime(2026, 11, 1));

        Assert.True(sut.HasData);
        Assert.Equal("November 2026", sut.MonthTitle);
        Assert.Equal(1466m, sut.Gespart);
        Assert.True(sut.SavedPositive);
        Assert.Equal($"{ResourceKeys.Review_Fmt_SavingsRate}|73", sut.SavingsRateText);
        Assert.Equal($"{ResourceKeys.Review_Fmt_SavedLess}|{34m.ToString("C", CurrencyCulture.Instance)}|Oktober", sut.ComparisonText);
        Assert.False(sut.IsMonthInProgress);
    }

    [Fact]
    public async Task Load_FormatsCategoryChanges()
    {
        var sut = await OpenAsync(new DateTime(2026, 11, 1));

        Assert.Equal(["Lebensmittel", "Mobilität"], sut.Kategorien.Select(k => k.Name));
        Assert.Equal("+14 %", sut.Kategorien[0].ChangeText);
        Assert.True(sut.Kategorien[0].IsIncrease);
        Assert.Equal("−22 %", sut.Kategorien[1].ChangeText);
        Assert.True(sut.Kategorien[1].IsDecrease);
    }

    [Fact]
    public async Task Load_MarksNewCategoriesAndUnchangedOnes()
    {
        _store.SetTransactions(
        [
            Tx(2026, 11, 4, 400m, "essen"),
            Tx(2026, 11, 6, 78m, "mobil"),
            Tx(2026, 10, 4, 400m, "essen")
        ]);

        var sut = await OpenAsync(new DateTime(2026, 11, 1));

        Assert.Equal("±0 %", sut.Kategorien[0].ChangeText);
        Assert.False(sut.Kategorien[0].IsIncrease);
        Assert.Equal(ResourceKeys.Review_CategoryNew, sut.Kategorien[1].ChangeText);
        Assert.Equal(ResourceKeys.Review_Overspent, sut.SavedLabel);
        Assert.Equal(string.Empty, sut.SavingsRateText);
    }

    [Fact]
    public async Task Load_DescribesBudgets()
    {
        _store.SetBudgets(
        [
            new CategoryBudget { KategorieId = "essen", Betrag = 400m },
            new CategoryBudget { KategorieId = "mobil", Betrag = 100m }
        ]);

        var sut = await OpenAsync(new DateTime(2026, 11, 1));

        Assert.True(sut.HasBudgets);
        Assert.Equal($"{ResourceKeys.Review_Fmt_BudgetsKept}|1|2", sut.BudgetsValue);
        Assert.Equal($"{ResourceKeys.Review_Fmt_BudgetsOver}|Lebensmittel", sut.BudgetsDetail);
        Assert.True(sut.BudgetsOverspent);
    }

    [Fact]
    public async Task Load_WithoutBudgets_PointsToCategories()
    {
        var sut = await OpenAsync(new DateTime(2026, 11, 1));

        Assert.False(sut.HasBudgets);
        Assert.Equal(ResourceKeys.Review_NoBudgets, sut.BudgetsDetail);
    }

    [Fact]
    public async Task Load_ListsSavingsGoals()
    {
        _store.SetSparZiele([new SparZiel { Id = "urlaub", Titel = "Urlaub", ZielBetrag = 1000m, AktuellerBetrag = 430m }]);
        _store.SetTransactions([new Transaction
        {
            Datum = new DateTime(2026, 11, 15), Betrag = 250m, Typ = TransactionType.Einnahme, KategorieId = "gehalt", SparZielId = "urlaub"
        }]);

        var sut = await OpenAsync(new DateTime(2026, 11, 1));

        var goal = Assert.Single(sut.Sparziele);
        Assert.Equal("Urlaub", goal.Titel);
        Assert.Equal("+" + 250m.ToString("C", CurrencyCulture.Instance), goal.ContributionText);
        Assert.Equal($"{ResourceKeys.Review_Fmt_GoalProgress}|68", goal.ProgressText);
        Assert.Equal(0.68, goal.Progress, 6);
        Assert.True(goal.HasContribution);
        Assert.True(sut.HasGoals);
    }

    [Fact]
    public async Task Load_GoalWithoutContributionInMonth_ShowsNoAmount()
    {
        _store.SetSparZiele([new SparZiel { Id = "urlaub", Titel = "Urlaub", ZielBetrag = 1000m, AktuellerBetrag = 430m }]);

        var sut = await OpenAsync(new DateTime(2026, 11, 1));

        var goal = Assert.Single(sut.Sparziele);
        Assert.False(goal.HasContribution);
        Assert.Equal(string.Empty, goal.ContributionText);
        Assert.Equal($"{ResourceKeys.Review_Fmt_GoalProgress}|43", goal.ProgressText);
    }

    [Fact]
    public async Task PreviousMonth_LoadsItAndNextMonthStopsAtTheCurrentMonth()
    {
        var sut = await OpenAsync(new DateTime(2026, 11, 1));

        Assert.Equal($"{ResourceKeys.Review_Fmt_Btn_ViewMonth}|Oktober", sut.PreviousMonthText);
        await sut.PreviousMonthCommand.ExecuteAsync(null);

        Assert.Equal("Oktober 2026", sut.MonthTitle);
        Assert.True(sut.CanGoNext);
        await sut.NextMonthCommand.ExecuteAsync(null);
        await sut.NextMonthCommand.ExecuteAsync(null);
        Assert.Equal("Dezember 2026", sut.MonthTitle);
        Assert.True(sut.IsMonthInProgress);
        Assert.False(sut.CanGoNext);
    }

    [Fact]
    public async Task EmptyMonth_HasNoData()
    {
        var sut = await OpenAsync(new DateTime(2026, 8, 1));

        Assert.False(sut.HasData);
    }

    private async Task<MonthReviewViewModel> OpenAsync(DateTime month)
    {
        var loc = Substitute.For<ILocalizationService>();
        loc.GetString(Arg.Any<string>()).Returns(c => c.ArgAt<string>(0));
        loc.GetString(Arg.Any<string>(), Arg.Any<object[]>())
            .Returns(c => $"{c.ArgAt<string>(0)}|{string.Join("|", c.ArgAt<object[]>(1))}");
        var sut = new MonthReviewViewModel(
            new LoadMonthReviewUseCase(new LoadDashboardMonthUseCase(_store, _store, _store, _store), _store, _store),
            loc, _clock, culture: German);
        sut.ApplyQueryAttributes(new Dictionary<string, object> { [NavigationQueryKeys.Month] = month });
        await sut.LoadCommand.ExecuteAsync(null);
        return sut;
    }

    // ---------- "Aufgefallen" (Pro) ----------

    private async Task<MonthReviewViewModel> OpenWithHighlightsAsync(
        bool hasPro, ITransactionRepository? highlightTransactions = null, IProOverviewService? proOverview = null)
    {
        var loc = Substitute.For<ILocalizationService>();
        loc.GetString(Arg.Any<string>()).Returns(c => c.ArgAt<string>(0));
        loc.GetString(Arg.Any<string>(), Arg.Any<object[]>())
            .Returns(c => $"{c.ArgAt<string>(0)}|{string.Join("|", c.ArgAt<object[]>(1))}");
        var license = Substitute.For<ILicenseService>();
        license.HasPro.Returns(hasPro);
        var sut = new MonthReviewViewModel(
            new LoadMonthReviewUseCase(new LoadDashboardMonthUseCase(_store, _store, _store, _store), _store, _store),
            loc, _clock,
            new LoadMonthHighlightsUseCase(highlightTransactions ?? _store, _store, _store),
            license, proOverview,
            culture: German);
        sut.ApplyQueryAttributes(new Dictionary<string, object> { [NavigationQueryKeys.Month] = new DateTime(2026, 11, 1) });
        await sut.LoadCommand.ExecuteAsync(null);
        return sut;
    }

    private static string Money(decimal value) => value.ToString("C", CurrencyCulture.Instance);

    [Fact]
    public async Task Load_WithoutPro_LockedAndHighlightsNotLoaded()
    {
        var transactions = Substitute.For<ITransactionRepository>();

        var sut = await OpenWithHighlightsAsync(hasPro: false, transactions);

        Assert.True(sut.ShowHighlights);
        Assert.True(sut.IsHighlightsLocked);
        Assert.Empty(sut.Highlights);
        Assert.False(sut.HasNoHighlights);
        await transactions.DidNotReceiveWithAnyArgs().GetTransactionsAsync(default, default);
    }

    [Fact]
    public async Task Load_WithPro_ListsHighlightsInOrder()
    {
        var restaurants = new Category { Id = "rest", Name = "Restaurants", Icon = "🍽", Typ = TransactionType.Ausgabe };
        _store.SetCategories([new Category { Id = "essen", Name = "Lebensmittel", Icon = "🛒" }, restaurants]);
        _store.SetTransactions(
        [
            new Transaction { Datum = new DateTime(2026, 11, 14), Betrag = 649m, KategorieId = "essen", Titel = "Waschmaschine", Typ = TransactionType.Ausgabe },
            Tx(2026, 8, 5, 120m, "rest"), Tx(2026, 9, 5, 130m, "rest"), Tx(2026, 10, 5, 140m, "rest"),
            Tx(2026, 11, 20, 310m, "rest")
        ]);
        _store.SetRecurring(
        [
            new RecurringTransaction
            {
                Id = "netflix", Titel = "Netflix", Betrag = 15.99m, Typ = TransactionType.Ausgabe,
                Interval = RecurrenceInterval.Monthly, Startdatum = new DateTime(2025, 1, 3),
                PriceHistory =
                [
                    new PriceChange { ValidFrom = new DateTime(2026, 5, 3), Amount = 13.99m },
                    new PriceChange { ValidFrom = new DateTime(2026, 11, 3), Amount = 15.99m }
                ]
            }
        ]);

        var sut = await OpenWithHighlightsAsync(hasPro: true);

        Assert.False(sut.IsHighlightsLocked);
        Assert.False(sut.HasNoHighlights);
        Assert.Equal(
            [ResourceKeys.Review_HighlightLargest, ResourceKeys.Review_HighlightPrice, ResourceKeys.Review_HighlightSpike],
            sut.Highlights.Select(h => h.Label));
        var largest = sut.Highlights[0];
        Assert.Equal(("Waschmaschine", Money(649m), "Lebensmittel · 14. November"), (largest.Title, largest.Value, largest.Detail));
        var price = sut.Highlights[1];
        Assert.Equal(("Netflix", $"{Money(13.99m)} → {Money(15.99m)}", $"{ResourceKeys.Review_Fmt_PriceDetail}|3. November|{Money(24m)}"),
            (price.Title, price.Value, price.Detail));
        var spike = sut.Highlights[2];
        Assert.Equal(("🍽 Restaurants", Money(310m), $"{ResourceKeys.Review_Fmt_SpikeDetail}|{Money(180m)}"),
            (spike.Title, spike.Value, spike.Detail));
    }

    [Fact]
    public async Task Load_WithPro_NoHighlights_ShowsEmptyLine()
    {
        _store.SetTransactions([Tx(2026, 11, 1, 2000m, "gehalt", TransactionType.Einnahme)]);

        var sut = await OpenWithHighlightsAsync(hasPro: true);

        Assert.Empty(sut.Highlights);
        Assert.True(sut.HasNoHighlights);
    }

    [Fact]
    public async Task Load_HighlightsFail_FreePartStays()
    {
        var transactions = Substitute.For<ITransactionRepository>();
        transactions.GetTransactionsAsync(default, default).ReturnsForAnyArgs<List<Transaction>>(_ => throw new InvalidOperationException("boom"));

        var sut = await OpenWithHighlightsAsync(hasPro: true, transactions);

        Assert.True(sut.HasData);
        Assert.Empty(sut.Highlights);
        Assert.False(sut.HasNoHighlights);
        Assert.False(sut.ShowHighlights);
    }

    [Fact]
    public async Task Load_MonthChangedWhileHighlightsLoad_DropsStaleResult()
    {
        var gate = new TaskCompletionSource<List<Transaction>>();
        var transactions = Substitute.For<ITransactionRepository>();
        var calls = 0;
        transactions.GetTransactionsAsync(default, default).ReturnsForAnyArgs(_ => ++calls == 1
            ? gate.Task
            : Task.FromResult(new List<Transaction>()));
        var loc = Substitute.For<ILocalizationService>();
        loc.GetString(Arg.Any<string>()).Returns(c => c.ArgAt<string>(0));
        loc.GetString(Arg.Any<string>(), Arg.Any<object[]>()).Returns(c => c.ArgAt<string>(0));
        var license = Substitute.For<ILicenseService>();
        license.HasPro.Returns(true);
        var sut = new MonthReviewViewModel(
            new LoadMonthReviewUseCase(new LoadDashboardMonthUseCase(_store, _store, _store, _store), _store, _store),
            loc, _clock, new LoadMonthHighlightsUseCase(transactions, _store, _store), license, culture: German);
        sut.ApplyQueryAttributes(new Dictionary<string, object> { [NavigationQueryKeys.Month] = new DateTime(2026, 11, 1) });

        var first = sut.LoadCommand.ExecuteAsync(null);          // November, highlights pending
        await sut.PreviousMonthCommand.ExecuteAsync(null);       // October, completes
        gate.SetResult([new Transaction { Datum = new DateTime(2026, 11, 4), Betrag = 999m, KategorieId = "essen", Titel = "Alt", Typ = TransactionType.Ausgabe }]);
        await first;

        Assert.Equal("Oktober 2026", sut.MonthTitle);
        Assert.DoesNotContain(sut.Highlights, h => h.Title == "Alt");
    }

    [Fact]
    public async Task Load_SpikeWithEmptyCategory_UsesUncategorizedText()
    {
        _store.SetTransactions(
        [
            Tx(2026, 8, 5, 100m, ""), Tx(2026, 9, 5, 100m, ""), Tx(2026, 10, 5, 100m, ""),
            new Transaction { Datum = new DateTime(2026, 11, 5), Betrag = 400m, KategorieId = "", Typ = TransactionType.Ausgabe, DauerauftragId = "x" }
        ]);

        var sut = await OpenWithHighlightsAsync(hasPro: true);

        Assert.Equal($"❓ {ResourceKeys.Btn_UnkategorisiertFilterZero}", Assert.Single(sut.Highlights).Title);
    }

    [Fact]
    public async Task Load_SpikeCategoryWithoutIcon_HasNoLeadingSpace()
    {
        _store.SetCategories([new Category { Id = "rest", Name = "Restaurants", Icon = "" }]);
        _store.SetTransactions(
        [
            Tx(2026, 8, 5, 100m, "rest"), Tx(2026, 9, 5, 100m, "rest"), Tx(2026, 10, 5, 100m, "rest"),
            new Transaction { Datum = new DateTime(2026, 11, 5), Betrag = 400m, KategorieId = "rest", Typ = TransactionType.Ausgabe, DauerauftragId = "x" }
        ]);

        var sut = await OpenWithHighlightsAsync(hasPro: true);

        Assert.Equal("Restaurants", Assert.Single(sut.Highlights).Title);
    }

    [Fact]
    public async Task Load_LargestExpenseUnknownCategoryEmptyTitle_ShowsUncategorized()
    {
        _store.SetTransactions([new Transaction { Datum = new DateTime(2026, 11, 14), Betrag = 80m, KategorieId = "weg", Titel = "", Typ = TransactionType.Ausgabe }]);

        var sut = await OpenWithHighlightsAsync(hasPro: true);

        var largest = Assert.Single(sut.Highlights);
        Assert.Equal(ResourceKeys.Btn_UnkategorisiertFilterZero, largest.Title);
        Assert.Equal($"{ResourceKeys.Btn_UnkategorisiertFilterZero} · 14. November", largest.Detail);
    }

    [Fact]
    public async Task OpenProOverview_ShowsGateWithReason()
    {
        var proOverview = Substitute.For<IProOverviewService>();
        var sut = await OpenWithHighlightsAsync(hasPro: false, proOverview: proOverview);

        await sut.OpenProOverviewCommand.ExecuteAsync(null);

        await proOverview.Received(1).ShowAsync(new ProOverviewRequest(ProOverviewSource.Gate, ResourceKeys.Pro_ReasonReviewHighlights));
    }

    private static Transaction Tx(int y, int m, int d, decimal amount, string category, TransactionType type = TransactionType.Ausgabe)
        => new() { Datum = new DateTime(y, m, d), Betrag = amount, KategorieId = category, Typ = type };
}
