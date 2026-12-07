using System.Globalization;
using Finanzuebersicht.Application.UseCases.Dashboard;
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

    private static Transaction Tx(int y, int m, int d, decimal amount, string category, TransactionType type = TransactionType.Ausgabe)
        => new() { Datum = new DateTime(y, m, d), Betrag = amount, KategorieId = category, Typ = type };
}
