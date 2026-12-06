using Finanzuebersicht.Application.UseCases.Dashboard;
using Finanzuebersicht.Models;

namespace Finanzuebersicht.Tests.Application.UseCases;

public class LoadMonthReviewUseCaseTests
{
    private static readonly DateTime November = new(2026, 11, 1);
    private static readonly DateTime Today = new(2026, 12, 3);

    private readonly InMemoryFinanceStore _store = new();

    public LoadMonthReviewUseCaseTests()
    {
        _store.SetCategories(
        [
            new Category { Id = "gehalt", Name = "Gehalt", Typ = TransactionType.Einnahme },
            new Category { Id = "wohnen", Name = "Wohnen", Typ = TransactionType.Ausgabe },
            new Category { Id = "essen", Name = "Lebensmittel", Typ = TransactionType.Ausgabe },
            new Category { Id = "freizeit", Name = "Freizeit", Typ = TransactionType.Ausgabe },
            new Category { Id = "mobil", Name = "Mobilität", Typ = TransactionType.Ausgabe }
        ]);
    }

    [Fact]
    public async Task ExecuteAsync_ComputesSavingsRateAndChangeAgainstPreviousMonth()
    {
        _store.SetTransactions(
        [
            Income(new DateTime(2026, 11, 1), 2700m),
            Expense(new DateTime(2026, 11, 3), 2214m, "wohnen"),
            Income(new DateTime(2026, 10, 1), 2700m),
            Expense(new DateTime(2026, 10, 3), 2345m, "wohnen")
        ]);

        var review = await CreateSut().ExecuteAsync(November, Today);

        Assert.Equal(November, review.Month);
        Assert.True(review.HasData);
        Assert.Equal(2700m, review.Einnahmen);
        Assert.Equal(2214m, review.Ausgaben);
        Assert.Equal(486m, review.Gespart);
        Assert.Equal(18m, review.Sparquote);
        Assert.Equal(355m, review.GespartVormonat);
        Assert.Equal(131m, review.GespartDifferenz);
    }

    [Fact]
    public async Task ExecuteAsync_WithoutIncome_HasNoSavingsRate()
    {
        _store.SetTransactions([Expense(new DateTime(2026, 11, 5), 80m, "essen")]);

        var review = await CreateSut().ExecuteAsync(November, Today);

        Assert.Null(review.Sparquote);
        Assert.Equal(-80m, review.Gespart);
    }

    [Fact]
    public async Task ExecuteAsync_EmptyMonth_HasNoData()
    {
        _store.SetTransactions([Income(new DateTime(2026, 10, 1), 2700m)]);

        var review = await CreateSut().ExecuteAsync(November, Today);

        Assert.False(review.HasData);
    }

    [Fact]
    public async Task ExecuteAsync_CountsKeptBudgetsAndNamesTheOverspentOnes()
    {
        _store.SetBudgets(
        [
            new CategoryBudget { KategorieId = "wohnen", Betrag = 1000m },
            new CategoryBudget { KategorieId = "essen", Betrag = 450m },
            new CategoryBudget { KategorieId = "freizeit", Betrag = 200m },
            new CategoryBudget { KategorieId = "mobil", Betrag = 184m }
        ]);
        _store.SetTransactions(
        [
            Expense(new DateTime(2026, 11, 2), 922m, "wohnen"),
            Expense(new DateTime(2026, 11, 4), 512m, "essen"),
            Expense(new DateTime(2026, 11, 6), 298m, "freizeit"),
            Expense(new DateTime(2026, 11, 8), 184m, "mobil")
        ]);

        var review = await CreateSut().ExecuteAsync(November, Today);

        Assert.Equal(4, review.BudgetsGesamt);
        Assert.Equal(2, review.BudgetsEingehalten);
        Assert.Equal(["Freizeit", "Lebensmittel"], review.UeberschritteneBudgets);
    }

    [Fact]
    public async Task ExecuteAsync_ComparesExpenseCategoriesWithPreviousMonth()
    {
        _store.SetTransactions(
        [
            Expense(new DateTime(2026, 11, 2), 922m, "wohnen"),
            Expense(new DateTime(2026, 11, 4), 456m, "essen"),
            Expense(new DateTime(2026, 11, 6), 100m, "freizeit"),
            Expense(new DateTime(2026, 10, 2), 922m, "wohnen"),
            Expense(new DateTime(2026, 10, 4), 400m, "essen"),
            Expense(new DateTime(2026, 10, 9), 50m, "mobil")
        ]);

        var review = await CreateSut().ExecuteAsync(November, Today);

        Assert.Equal(["Wohnen", "Lebensmittel", "Freizeit"], review.Kategorien.Select(k => k.Name));
        var wohnen = review.Kategorien[0];
        Assert.Equal(922m, wohnen.Betrag);
        Assert.Equal(922m, wohnen.BetragVormonat);
        Assert.Equal(0m, wohnen.AenderungProzent);
        Assert.Equal(1d, wohnen.Anteil);
        var essen = review.Kategorien[1];
        Assert.Equal(14m, essen.AenderungProzent);
        Assert.Equal((double)(456m / 922m), essen.Anteil, 6);
        Assert.Null(review.Kategorien[2].AenderungProzent);
    }

    [Fact]
    public async Task ExecuteAsync_ReportsSavingsGoalContributionAndProgressAtMonthEnd()
    {
        _store.SetSparZiele(
        [
            new SparZiel { Id = "urlaub", Titel = "Urlaub", Icon = "🏖", ZielBetrag = 2000m, AktuellerBetrag = 500m },
            new SparZiel { Id = "auto", Titel = "Auto", ZielBetrag = 10000m }
        ]);
        _store.SetTransactions(
        [
            Saving(new DateTime(2026, 10, 15), 610m, "urlaub"),
            Saving(new DateTime(2026, 11, 15), 250m, "urlaub"),
            Saving(new DateTime(2026, 12, 2), 300m, "urlaub")
        ]);

        var review = await CreateSut().ExecuteAsync(November, Today);

        var urlaub = review.Sparziele[0];
        Assert.Equal("Urlaub", urlaub.Titel);
        Assert.Equal("🏖", urlaub.Icon);
        Assert.Equal(250m, urlaub.BeitragImMonat);
        Assert.Equal(68m, urlaub.FortschrittProzent);
        Assert.False(urlaub.Erreicht);
        var auto = review.Sparziele[1];
        Assert.Equal(0m, auto.BeitragImMonat);
        Assert.Equal(0m, auto.FortschrittProzent);
    }

    [Fact]
    public async Task ExecuteAsync_LeavesOutGoalsReachedBeforeTheMonth()
    {
        _store.SetSparZiele(
        [
            new SparZiel { Id = "alt", Titel = "Alt", ZielBetrag = 100m, AktuellerBetrag = 100m },
            new SparZiel { Id = "neu", Titel = "Neu", ZielBetrag = 100m, AktuellerBetrag = 60m }
        ]);
        _store.SetTransactions([Saving(new DateTime(2026, 11, 20), 40m, "neu")]);

        var review = await CreateSut().ExecuteAsync(November, Today);

        var neu = Assert.Single(review.Sparziele);
        Assert.Equal("Neu", neu.Titel);
        Assert.True(neu.Erreicht);
        Assert.Equal(100m, neu.FortschrittProzent);
    }

    private LoadMonthReviewUseCase CreateSut()
        => new(new LoadDashboardMonthUseCase(_store, _store, _store, _store), _store, _store);

    private static Transaction Income(DateTime date, decimal amount)
        => new() { Datum = date, Betrag = amount, Typ = TransactionType.Einnahme, KategorieId = "gehalt" };

    private static Transaction Expense(DateTime date, decimal amount, string categoryId)
        => new() { Datum = date, Betrag = amount, Typ = TransactionType.Ausgabe, KategorieId = categoryId };

    private static Transaction Saving(DateTime date, decimal amount, string goalId)
        => new() { Datum = date, Betrag = amount, Typ = TransactionType.Einnahme, KategorieId = "gehalt", SparZielId = goalId };
}
