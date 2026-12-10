using Finanzuebersicht.Application.UseCases.Dashboard;
using Finanzuebersicht.Application.UseCases.SparZiele;
using Finanzuebersicht.Application.UseCases.Widgets;
using Finanzuebersicht.Models;
using Finanzuebersicht.Tests.TestHelpers;

namespace Finanzuebersicht.Tests.Application.UseCases;

public class BuildWidgetSnapshotUseCaseTests
{
    private const string Food = "cat-food";
    private const string Fun = "cat-fun";

    private static readonly WidgetSnapshotOptions Options = new("EUR", "de", HasPro: true, HideOnLockScreen: true);

    private readonly List<CategoryBudget> _budgets = [];
    private readonly List<Transaction> _transactions = [];
    private readonly List<RecurringTransaction> _recurring = [];
    private readonly List<Category> _categories =
    [
        new Category { Id = Food, Name = "Lebensmittel" },
        new Category { Id = Fun, Name = "Freizeit" }
    ];
    private readonly List<SparZiel> _goals = [];

    private (BuildWidgetSnapshotUseCase Sut, LoadFreeToSpendUseCase FreeToSpend) Create(DateTime today)
    {
        var clock = new FixedClock(today);
        var budgetRepository = Substitute.For<IBudgetRepository>();
        budgetRepository.GetBudgetsAsync().Returns(_ => _budgets.ToList());

        var transactionRepository = Substitute.For<ITransactionRepository>();
        transactionRepository.GetTransactionsAsync(Arg.Any<DateTime>(), Arg.Any<DateTime>())
            .Returns(call =>
            {
                var from = call.ArgAt<DateTime>(0).Date;
                var to = call.ArgAt<DateTime>(1).Date;
                return _transactions.Where(t => t.Datum.Date >= from && t.Datum.Date <= to).ToList();
            });

        var recurringRepository = Substitute.For<IRecurringTransactionRepository>();
        recurringRepository.GetRecurringTransactionsAsync().Returns(_ => _recurring.ToList());

        var categoryRepository = Substitute.For<ICategoryRepository>();
        categoryRepository.GetCategoriesAsync().Returns(_ => _categories.ToList());

        var goalRepository = Substitute.For<ISparZielRepository>();
        goalRepository.GetSparZieleAsync().Returns(_ => _goals.ToList());

        var freeToSpend = new LoadFreeToSpendUseCase(budgetRepository, transactionRepository, recurringRepository, clock);
        var goals = new LoadSparZieleUseCase(goalRepository, transactionRepository, clock);
        return (new BuildWidgetSnapshotUseCase(freeToSpend, goals, categoryRepository, recurringRepository, clock), freeToSpend);
    }

    private void Budget(string categoryId, decimal amount)
        => _budgets.Add(new CategoryBudget { KategorieId = categoryId, Betrag = amount });

    private void Expense(string categoryId, decimal amount, DateTime date, string? recurringId = null)
        => _transactions.Add(new Transaction
        {
            KategorieId = categoryId,
            Betrag = amount,
            Datum = date,
            Typ = TransactionType.Ausgabe,
            DauerauftragId = recurringId
        });

    private static RecurringTransaction Recurring(string title, decimal amount, DateTime start,
        DateTime? lastRun = null, TransactionType type = TransactionType.Ausgabe, string category = Food)
        => new()
        {
            Id = title,
            Titel = title,
            KategorieId = category,
            Betrag = amount,
            Startdatum = start,
            LetzteAusfuehrung = lastRun,
            Interval = RecurrenceInterval.Monthly,
            Typ = type,
            Aktiv = true
        };

    [Fact]
    public async Task Execute_MidMonth_HasOneDayPerRemainingDay()
    {
        Budget(Food, 300m);
        var (sut, _) = Create(new DateTime(2026, 12, 20));

        var snapshot = await sut.ExecuteAsync(Options);

        Assert.Equal(12, snapshot.Days.Count);
        Assert.Equal(new DateTime(2026, 12, 20), snapshot.Days[0].Date);
        Assert.Equal(new DateTime(2026, 12, 31), snapshot.Days[^1].Date);
        Assert.Equal(new DateTime(2026, 12, 31), snapshot.ValidUntil);
    }

    [Fact]
    public async Task Execute_LastDayOfMonth_HasSingleDay()
    {
        Budget(Food, 300m);
        var (sut, _) = Create(new DateTime(2026, 12, 31));

        var snapshot = await sut.ExecuteAsync(Options);

        var day = Assert.Single(snapshot.Days);
        Assert.Equal(new DateTime(2026, 12, 31), day.Date);
    }

    [Fact]
    public async Task Execute_TodayMatchesFreeToSpendUseCase()
    {
        Budget(Food, 300m);
        Budget(Fun, 100m);
        Expense(Food, 120m, new DateTime(2026, 12, 5));
        Expense(Fun, 20m, new DateTime(2026, 12, 9));
        var today = new DateTime(2026, 12, 10);
        var (sut, freeToSpend) = Create(today);

        var snapshot = await sut.ExecuteAsync(Options);
        var expected = await freeToSpend.ExecuteAsync(today);

        var day = snapshot.Days[0];
        Assert.True(day.HasBudget);
        Assert.Equal(expected.FreeToSpend, day.FreeToSpend);
        Assert.Equal(expected.DailyAllowance, day.DailyAllowance);
        Assert.Equal(expected.SpentRatio, day.SpentRatio);
        Assert.Equal(expected.ExpectedRatio, day.ExpectedRatio);
        Assert.Equal(expected.PaceDifference, day.PaceDifference);
        Assert.Equal(expected.Pace, day.Pace);
        Assert.Equal(expected.RemainingDays, day.RemainingDays);
    }

    [Fact]
    public async Task Execute_LaterDay_DailyAllowanceUsesRemainingDays()
    {
        Budget(Food, 310m);
        var (sut, _) = Create(new DateTime(2026, 12, 1));

        var snapshot = await sut.ExecuteAsync(Options);

        var second = snapshot.Days[1];
        Assert.Equal(new DateTime(2026, 12, 2), second.Date);
        Assert.Equal(30, second.RemainingDays);
        Assert.Equal(310m, second.FreeToSpend);
        Assert.Equal(10.33m, second.DailyAllowance);
    }

    [Fact]
    public async Task Execute_NoBudget_DaysHaveNoBudget()
    {
        Expense(Food, 50m, new DateTime(2026, 12, 3));
        var (sut, _) = Create(new DateTime(2026, 12, 20));

        var snapshot = await sut.ExecuteAsync(Options);

        Assert.All(snapshot.Days, d =>
        {
            Assert.False(d.HasBudget);
            Assert.Empty(d.Categories);
        });
        Assert.Empty(snapshot.Categories);
    }

    [Fact]
    public async Task Execute_Categories_UseFreeToSpendRatioNamesAndOrder()
    {
        Budget(Food, 400m);
        Budget(Fun, 200m);
        // Fun: 100 € variable spend on day 10 of 31 → well ahead of plan.
        Expense(Fun, 100m, new DateTime(2026, 12, 4));
        // Food: rent-like fixed cost booked, plus a small variable spend → behind plan.
        var fixedCost = Recurring("Abo", 100m, new DateTime(2026, 1, 1), new DateTime(2026, 12, 1));
        _recurring.Add(fixedCost);
        Expense(Food, 100m, new DateTime(2026, 12, 1), fixedCost.Id);
        Expense(Food, 30m, new DateTime(2026, 12, 6));
        var today = new DateTime(2026, 12, 10);
        var (sut, freeToSpend) = Create(today);

        var snapshot = await sut.ExecuteAsync(Options);
        var expected = await freeToSpend.ExecuteAsync(today);

        var categories = snapshot.Days[0].Categories;
        Assert.Equal(["Freizeit", "Lebensmittel"], categories.Select(c => c.Name));
        Assert.Equal(expected.Categories.Single(c => c.CategoryId == Fun).SpentRatio, categories[0].SpentRatio);
        // Food ratio counts only the 30 € variable spend against 400 − 100.
        Assert.Equal(30m / 300m, categories[1].SpentRatio);
        Assert.Equal(["Freizeit", "Lebensmittel"], snapshot.Categories.Select(c => c.Name));
    }

    [Fact]
    public async Task Execute_CategoryPace_OverPlanWhenAheadByMoreThanOneUnit()
    {
        Budget(Fun, 310m);
        Expense(Fun, 150m, new DateTime(2026, 12, 2));
        var (sut, _) = Create(new DateTime(2026, 12, 10));

        var snapshot = await sut.ExecuteAsync(Options);

        Assert.Equal(FreeToSpendPace.OverPlan, Assert.Single(snapshot.Days[0].Categories).Pace);
    }

    [Fact]
    public async Task Execute_CategoryPace_OverBudgetWhenFreeNegative()
    {
        Budget(Fun, 100m);
        Expense(Fun, 150m, new DateTime(2026, 12, 2));
        var (sut, _) = Create(new DateTime(2026, 12, 10));

        var snapshot = await sut.ExecuteAsync(Options);

        Assert.Equal(FreeToSpendPace.OverBudget, Assert.Single(snapshot.Days[0].Categories).Pace);
    }

    [Fact]
    public async Task Execute_CategoryWithoutRepositoryEntry_HasEmptyName()
    {
        Budget("cat-deleted", 100m);
        var (sut, _) = Create(new DateTime(2026, 12, 10));

        var snapshot = await sut.ExecuteAsync(Options);

        Assert.Equal(string.Empty, Assert.Single(snapshot.Days[0].Categories).Name);
    }

    [Fact]
    public async Task Execute_Goals_IncludeLinkedTransactions()
    {
        _goals.Add(new SparZiel { Id = "g1", Titel = "Urlaub", Icon = "🏖", ZielBetrag = 3000m, AktuellerBetrag = 1000m });
        _goals.Add(new SparZiel { Id = "g2", Titel = "Leer", ZielBetrag = 0m });
        _transactions.Add(new Transaction
        {
            Betrag = 1040m,
            Datum = new DateTime(2026, 11, 2),
            Typ = TransactionType.Einnahme,
            SparZielId = "g1"
        });
        var (sut, _) = Create(new DateTime(2026, 12, 10));

        var snapshot = await sut.ExecuteAsync(Options);

        var goal = snapshot.Goals.Single(g => g.Id == "g1");
        Assert.Equal("Urlaub", goal.Title);
        Assert.Equal("🏖", goal.Icon);
        Assert.Equal(3000m, goal.Target);
        Assert.Equal(2040m, goal.Current);
        Assert.Equal(0m, snapshot.Goals.Single(g => g.Id == "g2").Target);
    }

    [Fact]
    public async Task Execute_NullTextsFromStorage_BecomeEmptyStrings()
    {
        // Legacy/synced JSON can carry null despite non-nullable declarations; Swift would reject the whole snapshot.
        _goals.Add(new SparZiel { Id = "g1", Titel = null!, Icon = null!, ZielBetrag = 100m });
        var rent = Recurring("Miete", 850m, new DateTime(2026, 1, 23), new DateTime(2026, 11, 23));
        rent.Titel = null!;
        _recurring.Add(rent);
        var (sut, _) = Create(new DateTime(2026, 12, 20));

        var snapshot = await sut.ExecuteAsync(Options);

        var goal = Assert.Single(snapshot.Goals);
        Assert.Equal(string.Empty, goal.Title);
        Assert.Equal(string.Empty, goal.Icon);
        Assert.Equal(string.Empty, snapshot.Days[0].NextFixedCost!.Title);
    }

    [Fact]
    public async Task Execute_Options_AreCopied()
    {
        var (sut, _) = Create(new DateTime(2026, 12, 10));

        var snapshot = await sut.ExecuteAsync(new WidgetSnapshotOptions("CHF", "fr", HasPro: false, HideOnLockScreen: false));

        Assert.Equal(1, snapshot.SchemaVersion);
        Assert.Equal("CHF", snapshot.CurrencyCode);
        Assert.Equal("fr", snapshot.LanguageCode);
        Assert.False(snapshot.HasPro);
        Assert.False(snapshot.HideOnLockScreen);
    }

    [Fact]
    public async Task Execute_Days_CarryNextFixedCost()
    {
        _recurring.Add(Recurring("Miete", 850m, new DateTime(2026, 1, 23), new DateTime(2026, 11, 23)));
        var (sut, _) = Create(new DateTime(2026, 12, 20));

        var snapshot = await sut.ExecuteAsync(Options);

        var next = snapshot.Days[0].NextFixedCost;
        Assert.NotNull(next);
        Assert.Equal("Miete", next.Title);
        Assert.Equal(3, next.DaysUntil);
        Assert.Equal(0, snapshot.Days[3].NextFixedCost!.DaysUntil);
    }

    [Fact]
    public void FindNextFixedCost_ReturnsNextOpenInstanceOnOrAfterDay()
    {
        var rent = Recurring("Miete", -850m, new DateTime(2026, 1, 23), new DateTime(2026, 11, 23));

        var next = BuildWidgetSnapshotUseCase.FindNextFixedCost([rent], new DateTime(2026, 12, 20));

        Assert.NotNull(next);
        Assert.Equal(new DateTime(2026, 12, 23), next.Date);
        Assert.Equal(3, next.DaysUntil);
        Assert.Equal(850m, next.Amount);
    }

    [Fact]
    public void FindNextFixedCost_CrossesMonthEnd()
    {
        var power = Recurring("Strom", 72m, new DateTime(2026, 1, 2), new DateTime(2026, 12, 2));

        var next = BuildWidgetSnapshotUseCase.FindNextFixedCost([power], new DateTime(2026, 12, 28));

        Assert.Equal(new DateTime(2027, 1, 2), next!.Date);
        Assert.Equal(5, next.DaysUntil);
    }

    [Fact]
    public void FindNextFixedCost_SkipsSkippedInstanceAndUsesShiftDate()
    {
        var skipped = Recurring("Gym", 30m, new DateTime(2026, 1, 22), new DateTime(2026, 11, 22));
        skipped.Exceptions.Add(new RecurringException { InstanceDate = new DateTime(2026, 12, 22), Type = RecurringExceptionType.Skip });
        var shifted = Recurring("Netflix", 15.99m, new DateTime(2026, 1, 21), new DateTime(2026, 11, 21));
        shifted.Exceptions.Add(new RecurringException
        {
            InstanceDate = new DateTime(2026, 12, 21),
            Type = RecurringExceptionType.Shift,
            ShiftToDate = new DateTime(2026, 12, 30)
        });

        var next = BuildWidgetSnapshotUseCase.FindNextFixedCost([skipped, shifted], new DateTime(2026, 12, 20));

        Assert.Equal("Netflix", next!.Title);
        Assert.Equal(new DateTime(2026, 12, 30), next.Date);
    }

    [Fact]
    public void FindNextFixedCost_IgnoresInactiveIncomeAndEnded()
    {
        var inactive = Recurring("Inaktiv", 10m, new DateTime(2026, 1, 21), new DateTime(2026, 11, 21));
        inactive.Aktiv = false;
        var income = Recurring("Gehalt", 2000m, new DateTime(2026, 1, 21), new DateTime(2026, 11, 21), TransactionType.Einnahme);
        var ended = Recurring("Alt", 10m, new DateTime(2026, 1, 21), new DateTime(2026, 11, 21));
        ended.Enddatum = new DateTime(2026, 12, 1);

        Assert.Null(BuildWidgetSnapshotUseCase.FindNextFixedCost([inactive, income, ended], new DateTime(2026, 12, 20)));
    }

    [Fact]
    public void FindNextFixedCost_VariableUsesLastBookedAmountAndTieBreaksByTitle()
    {
        var power = Recurring("Strom", 70m, new DateTime(2026, 1, 23), new DateTime(2026, 11, 23));
        power.IsVariableAmount = true;
        power.LastBookedAmount = -81.5m;
        var water = Recurring("Abwasser", 20m, new DateTime(2026, 1, 23), new DateTime(2026, 11, 23));

        var next = BuildWidgetSnapshotUseCase.FindNextFixedCost([power, water], new DateTime(2026, 12, 20));
        Assert.Equal("Abwasser", next!.Title);

        var onlyPower = BuildWidgetSnapshotUseCase.FindNextFixedCost([power], new DateTime(2026, 12, 20));
        Assert.Equal(81.5m, onlyPower!.Amount);
    }
}
