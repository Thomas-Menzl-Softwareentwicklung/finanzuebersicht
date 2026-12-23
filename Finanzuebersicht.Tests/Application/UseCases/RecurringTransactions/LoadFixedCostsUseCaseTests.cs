using Finanzuebersicht.Application.UseCases.RecurringTransactions;
using Finanzuebersicht.Models;

namespace Finanzuebersicht.Tests.Application.UseCases.RecurringTransactions;

public class LoadFixedCostsUseCaseTests
{
    private static readonly DateTime Today = new(2026, 12, 6);

    private static RecurringTransaction Expense(
        string titel,
        decimal betrag,
        string kategorieId,
        RecurrenceInterval interval = RecurrenceInterval.Monthly) => new()
    {
        Titel = titel,
        Betrag = betrag,
        KategorieId = kategorieId,
        Typ = TransactionType.Ausgabe,
        Interval = interval,
        Startdatum = new DateTime(2025, 1, 1),
        Aktiv = true
    };

    private static LoadFixedCostsUseCase CreateSut(List<RecurringTransaction> recurring, List<Category>? categories = null)
    {
        var recurringRepository = Substitute.For<IRecurringTransactionRepository>();
        recurringRepository.GetRecurringTransactionsAsync().Returns(recurring);
        var categoryRepository = Substitute.For<ICategoryRepository>();
        categoryRepository.GetCategoriesAsync().Returns(categories ?? []);
        return new LoadFixedCostsUseCase(recurringRepository, categoryRepository, new FixedClock(Today));
    }

    private static readonly List<Category> Categories =
    [
        new() { Id = "wohnen", Name = "Wohnen", Color = "#007AFF" },
        new() { Id = "abos", Name = "Abos", Color = "#5856D6" }
    ];

    [Fact]
    public async Task ExecuteAsync_ReturnsTotalsPerMonthAndYear()
    {
        var sut = CreateSut(
        [
            Expense("Miete", 850m, "wohnen"),
            Expense("Zeitung", 288m, "abos", RecurrenceInterval.Yearly)
        ], Categories);

        var result = await sut.ExecuteAsync();

        Assert.Equal(874m, result.MonthlyTotal);
        Assert.Equal(10488m, result.YearlyTotal);
    }

    [Fact]
    public async Task ExecuteAsync_ListsItemsByMonthlyAmountDescending()
    {
        var sut = CreateSut(
        [
            Expense("Netflix", 15.99m, "abos"),
            Expense("Miete", 850m, "wohnen"),
            Expense("Zeitung", 288m, "abos", RecurrenceInterval.Yearly)
        ], Categories);

        var result = await sut.ExecuteAsync();

        Assert.Equal(["Miete", "Zeitung", "Netflix"], result.Items.Select(i => i.Recurring.Titel));
        var zeitung = result.Items[1];
        Assert.Equal(288m, zeitung.AmountPerOccurrence);
        Assert.Equal(24m, zeitung.MonthlyAmount);
        Assert.Equal(288m, zeitung.YearlyAmount);
        Assert.Equal("Abos", zeitung.CategoryName);
        Assert.Equal("#5856D6", zeitung.CategoryColor);
    }

    [Fact]
    public async Task ExecuteAsync_GroupsByCategoryWithShares()
    {
        var sut = CreateSut(
        [
            Expense("Miete", 750m, "wohnen"),
            Expense("Netflix", 150m, "abos"),
            Expense("Spotify", 100m, "abos")
        ], Categories);

        var result = await sut.ExecuteAsync();

        Assert.Equal(2, result.Categories.Count);
        Assert.Equal("Wohnen", result.Categories[0].CategoryName);
        Assert.Equal(750m, result.Categories[0].MonthlyAmount);
        Assert.Equal(0.75m, result.Categories[0].Share);
        Assert.Equal("Abos", result.Categories[1].CategoryName);
        Assert.Equal(250m, result.Categories[1].MonthlyAmount);
        Assert.Equal(0.25m, result.Categories[1].Share);
    }

    [Fact]
    public async Task ExecuteAsync_UnknownCategory_IsGroupedWithoutName()
    {
        var sut = CreateSut([Expense("Handy", 20m, "geloescht"), Expense("Ohne", 10m, "")], Categories);

        var result = await sut.ExecuteAsync();

        var group = Assert.Single(result.Categories);
        Assert.Null(group.CategoryId);
        Assert.Null(group.CategoryName);
        Assert.Equal(30m, group.MonthlyAmount);
        Assert.All(result.Items, item => Assert.Null(item.CategoryName));
    }

    [Fact]
    public async Task ExecuteAsync_LeavesOutPausedEndedAndIncome_AndCountsPausedAndEnded()
    {
        var paused = Expense("Fitness", 39.90m, "abos");
        paused.Aktiv = false;
        var ended = Expense("Alter Vertrag", 20m, "abos");
        ended.Enddatum = Today.AddMonths(-2);
        var income = Expense("Gehalt", 3000m, "");
        income.Typ = TransactionType.Einnahme;

        var sut = CreateSut([Expense("Miete", 850m, "wohnen"), paused, ended, income], Categories);

        var result = await sut.ExecuteAsync();

        Assert.Equal(["Miete"], result.Items.Select(i => i.Recurring.Titel));
        Assert.Equal(850m, result.MonthlyTotal);
        Assert.Equal(2, result.NotCountedCount);
    }

    [Fact]
    public async Task ExecuteAsync_VariableAmount_UsesLastBookedAmount()
    {
        var strom = Expense("Strom", 70m, "wohnen");
        strom.IsVariableAmount = true;
        strom.LastBookedAmount = 72m;

        var sut = CreateSut([strom], Categories);

        var result = await sut.ExecuteAsync();

        Assert.Equal(72m, result.MonthlyTotal);
        Assert.True(Assert.Single(result.Items).IsVariableAmount);
    }

    [Fact]
    public async Task ExecuteAsync_NoStandingOrders_IsEmpty()
    {
        var sut = CreateSut([]);

        var result = await sut.ExecuteAsync();

        Assert.Equal(0m, result.MonthlyTotal);
        Assert.Empty(result.Items);
        Assert.Empty(result.Categories);
    }

    [Fact]
    public async Task LoadFixedCosts_ReturnsHintsAndRecentIncreaseOnItem()
    {
        var netflix = new RecurringTransaction
        {
            Id = "n", Titel = "Netflix", Betrag = 15.99m, Typ = TransactionType.Ausgabe,
            Startdatum = Today.AddYears(-1),
            PriceHistory =
            [
                new PriceChange { ValidFrom = Today.AddYears(-1), Amount = 13.99m },
                new PriceChange { ValidFrom = Today.AddDays(-10), Amount = 15.99m }
            ]
        };

        var overview = await CreateSut([netflix]).ExecuteAsync();

        var hint = Assert.Single(overview.Hints);
        Assert.Equal(Finanzuebersicht.Core.Services.FixedCostHintKind.PriceIncrease, hint.Kind);
        Assert.Equal(2.00m, overview.Items.Single().RecentIncrease!.NewAmount - overview.Items.Single().RecentIncrease!.OldAmount);
    }
}
