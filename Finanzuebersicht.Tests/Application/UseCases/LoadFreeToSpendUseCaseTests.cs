using Finanzuebersicht.Application.UseCases.Dashboard;
using Finanzuebersicht.Models;
using Finanzuebersicht.Tests.TestHelpers;

namespace Finanzuebersicht.Tests.Application.UseCases;

/// <summary>
/// Pins the definition of "Frei verfügbar" and the budget pace (see PR description):
/// plan = sum of this month's effective category budgets; fixed costs = recurring expenses
/// (booked or still open this month) in budgeted categories; free = plan − fixed − other
/// expenses in budgeted categories. The pace compares the variable spend with the share
/// of the month that has passed (today counts as passed).
/// </summary>
public class LoadFreeToSpendUseCaseTests
{
    private const string Food = "cat-food";
    private const string Fun = "cat-fun";
    private const string Housing = "cat-housing";
    private const string NoBudget = "cat-nobudget";

    private readonly List<CategoryBudget> _budgets = [];
    private readonly List<Transaction> _transactions = [];
    private readonly List<RecurringTransaction> _recurring = [];

    private LoadFreeToSpendUseCase CreateSut(DateTime today)
    {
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

        return new LoadFreeToSpendUseCase(budgetRepository, transactionRepository, recurringRepository, new FixedClock(today));
    }

    private void Budget(string categoryId, decimal amount, int? month = null, int? year = null)
        => _budgets.Add(new CategoryBudget { KategorieId = categoryId, Betrag = amount, Monat = month, Jahr = year });

    private void Expense(string categoryId, decimal amount, DateTime date, string? recurringId = null, bool transfer = false)
        => _transactions.Add(new Transaction
        {
            KategorieId = categoryId,
            Betrag = amount,
            Datum = date,
            Typ = TransactionType.Ausgabe,
            DauerauftragId = recurringId,
            IsTransfer = transfer
        });

    private RecurringTransaction Recurring(string id, string categoryId, decimal amount, DateTime start,
        RecurrenceInterval interval = RecurrenceInterval.Monthly, TransactionType type = TransactionType.Ausgabe)
    {
        var recurring = new RecurringTransaction
        {
            Id = id,
            Titel = id,
            KategorieId = categoryId,
            Betrag = amount,
            Startdatum = start,
            Interval = interval,
            Typ = type,
            Aktiv = true
        };
        _recurring.Add(recurring);
        return recurring;
    }

    [Fact]
    public async Task WithoutBudgets_ReportsNoBudgetAndZeroAmounts()
    {
        Expense(Food, 50m, new DateTime(2026, 12, 3));
        Recurring("rent", Housing, 850m, new DateTime(2026, 1, 23));

        var result = await CreateSut(new DateTime(2026, 12, 20)).ExecuteAsync();

        Assert.False(result.HasBudget);
        Assert.Equal(0m, result.BudgetTotal);
        Assert.Equal(0m, result.FreeToSpend);
        Assert.Equal(0m, result.DailyAllowance);
        Assert.Empty(result.Categories);
        Assert.Equal(new DateTime(2026, 12, 1), result.MonthStart);
        Assert.Equal(new DateTime(2026, 12, 31), result.MonthEnd);
    }

    [Fact]
    public async Task BudgetsOfZeroOrLess_CountAsNoBudget()
    {
        Budget(Food, 0m);
        Budget(Fun, -20m);

        var result = await CreateSut(new DateTime(2026, 12, 20)).ExecuteAsync();

        Assert.False(result.HasBudget);
    }

    [Fact]
    public async Task FreeToSpend_IsBudgetMinusFixedCostsMinusSpending()
    {
        Budget(Food, 400m);
        Budget(Housing, 900m);
        Expense(Food, 120m, new DateTime(2026, 12, 5));
        Expense(Food, 30m, new DateTime(2026, 12, 18));
        Recurring("rent", Housing, 850m, new DateTime(2026, 1, 23));

        var result = await CreateSut(new DateTime(2026, 12, 20)).ExecuteAsync();

        Assert.True(result.HasBudget);
        Assert.Equal(1300m, result.BudgetTotal);
        Assert.Equal(850m, result.FixedCosts);
        Assert.Equal(850m, result.OpenFixedCosts);
        Assert.Equal(450m, result.VariableBudget);
        Assert.Equal(150m, result.VariableSpent);
        Assert.Equal(300m, result.FreeToSpend);
    }

    [Fact]
    public async Task DailyAllowance_SplitsFreeAmountOverRemainingDaysIncludingToday()
    {
        Budget(Food, 360m);

        var result = await CreateSut(new DateTime(2026, 12, 20)).ExecuteAsync();

        Assert.Equal(20, result.DayOfMonth);
        Assert.Equal(31, result.DaysInMonth);
        Assert.Equal(12, result.RemainingDays);
        Assert.Equal(30m, result.DailyAllowance);
    }

    [Fact]
    public async Task ExpensesInCategoriesWithoutBudget_AreIgnored()
    {
        Budget(Food, 400m);
        Expense(NoBudget, 999m, new DateTime(2026, 12, 2));
        Expense(string.Empty, 50m, new DateTime(2026, 12, 2));
        Recurring("gym", NoBudget, 40m, new DateTime(2026, 1, 10));

        var result = await CreateSut(new DateTime(2026, 12, 20)).ExecuteAsync();

        Assert.Equal(0m, result.VariableSpent);
        Assert.Equal(0m, result.FixedCosts);
        Assert.Equal(400m, result.FreeToSpend);
    }

    [Fact]
    public async Task TransfersAndIncome_DoNotCountAsSpending()
    {
        Budget(Food, 400m);
        Expense(Food, 100m, new DateTime(2026, 12, 2), transfer: true);
        _transactions.Add(new Transaction
        {
            KategorieId = Food, Betrag = 25m, Datum = new DateTime(2026, 12, 3), Typ = TransactionType.Einnahme
        });
        Recurring("refund", Food, 10m, new DateTime(2026, 1, 25), type: TransactionType.Einnahme);

        var result = await CreateSut(new DateTime(2026, 12, 20)).ExecuteAsync();

        Assert.Equal(0m, result.VariableSpent);
        Assert.Equal(0m, result.FixedCosts);
        Assert.Equal(400m, result.FreeToSpend);
    }

    [Fact]
    public async Task NegativeStoredAmounts_AreTreatedAsAbsoluteExpenses()
    {
        Budget(Food, 400m);
        Expense(Food, -80m, new DateTime(2026, 12, 2));
        Recurring("box", Food, -20m, new DateTime(2026, 1, 28));

        var result = await CreateSut(new DateTime(2026, 12, 20)).ExecuteAsync();

        Assert.Equal(80m, result.VariableSpent);
        Assert.Equal(20m, result.FixedCosts);
        Assert.Equal(300m, result.FreeToSpend);
    }

    [Fact]
    public async Task Overspending_GivesNegativeFreeAmountAndZeroDailyAllowance()
    {
        Budget(Food, 200m);
        Expense(Food, 260m, new DateTime(2026, 12, 10));

        var result = await CreateSut(new DateTime(2026, 12, 20)).ExecuteAsync();

        Assert.Equal(-60m, result.FreeToSpend);
        Assert.Equal(0m, result.DailyAllowance);
        Assert.Equal(FreeToSpendPace.OverBudget, result.Pace);
        Assert.Equal(1.3m, result.SpentRatio);
    }

    [Fact]
    public async Task FixedCostsAboveBudget_GiveNegativeVariableBudgetAndFullSpentRatio()
    {
        Budget(Housing, 800m);
        Recurring("rent", Housing, 850m, new DateTime(2026, 1, 23));

        var result = await CreateSut(new DateTime(2026, 12, 20)).ExecuteAsync();

        Assert.Equal(-50m, result.VariableBudget);
        Assert.Equal(-50m, result.FreeToSpend);
        Assert.Equal(0m, result.ExpectedSpent);
        Assert.Equal(1m, result.SpentRatio);
        Assert.Equal(FreeToSpendPace.OverBudget, result.Pace);
    }

    [Fact]
    public async Task BookedRecurringExpense_CountsAsFixedWithBookedAmount_NotAsSpending()
    {
        Budget(Housing, 900m);
        Budget(Food, 300m);
        var rent = Recurring("rent", Housing, 850m, new DateTime(2026, 1, 3));
        rent.LetzteAusfuehrung = new DateTime(2026, 12, 3);
        Expense(Housing, 870m, new DateTime(2026, 12, 3), recurringId: "rent");

        var result = await CreateSut(new DateTime(2026, 12, 20)).ExecuteAsync();

        Assert.Equal(870m, result.FixedCosts);
        Assert.Equal(0m, result.OpenFixedCosts);
        Assert.Equal(0m, result.VariableSpent);
        Assert.Equal(330m, result.FreeToSpend);
    }

    [Fact]
    public async Task BookedRecurring_WithoutUpdatedLastExecution_IsNotCountedTwice()
    {
        Budget(Housing, 900m);
        Recurring("rent", Housing, 850m, new DateTime(2026, 1, 3));
        Expense(Housing, 850m, new DateTime(2026, 12, 3), recurringId: "rent");

        var result = await CreateSut(new DateTime(2026, 12, 20)).ExecuteAsync();

        Assert.Equal(850m, result.FixedCosts);
        Assert.Equal(0m, result.OpenFixedCosts);
    }

    [Fact]
    public async Task RecurringBookedOnAnotherDayThanScheduled_IsNotCountedTwice()
    {
        Budget(Housing, 900m);
        Recurring("rent", Housing, 850m, new DateTime(2026, 1, 23));
        Expense(Housing, 850m, new DateTime(2026, 12, 19), recurringId: "rent");

        var result = await CreateSut(new DateTime(2026, 12, 20)).ExecuteAsync();

        Assert.Equal(850m, result.FixedCosts);
        Assert.Equal(0m, result.OpenFixedCosts);
    }

    [Fact]
    public async Task OverdueUnbookedInstanceOfThisMonth_StillCountsAsOpen()
    {
        Budget(Housing, 900m);
        Recurring("rent", Housing, 850m, new DateTime(2026, 1, 3));

        var result = await CreateSut(new DateTime(2026, 12, 20)).ExecuteAsync();

        Assert.Equal(850m, result.OpenFixedCosts);
    }

    [Fact]
    public async Task UnbookedInstanceFromPreviousMonth_IsNotCounted()
    {
        Budget(Housing, 900m);
        var rent = Recurring("rent", Housing, 850m, new DateTime(2026, 1, 30));
        rent.LetzteAusfuehrung = new DateTime(2026, 10, 30);
        // November 30 was never booked; December 30 is this month's instance.

        var result = await CreateSut(new DateTime(2026, 12, 2)).ExecuteAsync();

        Assert.Equal(850m, result.OpenFixedCosts);
    }

    [Fact]
    public async Task RecurringOccurringSeveralTimes_CountsEachOpenInstance()
    {
        Budget(Food, 400m);
        Recurring("veggie-box", Food, 25m, new DateTime(2026, 11, 2), RecurrenceInterval.Weekly);
        // Weekly from Mon Nov 2: December instances 7, 14, 21, 28.

        var result = await CreateSut(new DateTime(2026, 12, 1)).ExecuteAsync();

        Assert.Equal(100m, result.FixedCosts);
    }

    [Fact]
    public async Task SkippedAndShiftedInstances_FollowTheExceptions()
    {
        Budget(Housing, 2000m);
        var rent = Recurring("rent", Housing, 850m, new DateTime(2026, 1, 23));
        rent.Exceptions.Add(new RecurringException
        {
            InstanceDate = new DateTime(2026, 12, 23), Type = RecurringExceptionType.Skip
        });
        var insurance = Recurring("insurance", Housing, 100m, new DateTime(2026, 1, 28));
        insurance.Exceptions.Add(new RecurringException
        {
            InstanceDate = new DateTime(2026, 12, 28), Type = RecurringExceptionType.Shift,
            ShiftToDate = new DateTime(2027, 1, 4)
        });
        var phone = Recurring("phone", Housing, 30m, new DateTime(2026, 1, 5));
        phone.LetzteAusfuehrung = new DateTime(2026, 11, 5);
        phone.Exceptions.Add(new RecurringException
        {
            InstanceDate = new DateTime(2027, 1, 5), Type = RecurringExceptionType.Shift,
            ShiftToDate = new DateTime(2026, 12, 30)
        });

        var result = await CreateSut(new DateTime(2026, 12, 20)).ExecuteAsync();

        // rent skipped, insurance moved to January, phone: Dec 5 plus the January one moved into December.
        Assert.Equal(60m, result.FixedCosts);
    }

    [Fact]
    public async Task InactiveEndedOrNotYetStartedRecurring_IsIgnored()
    {
        Budget(Housing, 2000m);
        Recurring("inactive", Housing, 100m, new DateTime(2026, 1, 10)).Aktiv = false;
        Recurring("ended", Housing, 200m, new DateTime(2026, 1, 10)).Enddatum = new DateTime(2026, 11, 30);
        Recurring("future", Housing, 300m, new DateTime(2027, 1, 10));

        var result = await CreateSut(new DateTime(2026, 12, 20)).ExecuteAsync();

        Assert.Equal(0m, result.FixedCosts);
    }

    [Fact]
    public async Task VariableAmountRecurring_UsesLastBookedAmountForOpenInstances()
    {
        Budget(Housing, 500m);
        var power = Recurring("power", Housing, 70m, new DateTime(2026, 1, 28));
        power.IsVariableAmount = true;
        power.LastBookedAmount = 82m;

        var result = await CreateSut(new DateTime(2026, 12, 20)).ExecuteAsync();

        Assert.Equal(82m, result.OpenFixedCosts);
    }

    [Fact]
    public async Task MonthSpecificBudget_OverridesDefaultBudget()
    {
        Budget(Food, 400m);
        Budget(Food, 600m, month: 12);
        Budget(Food, 700m, month: 12, year: 2026);
        Budget(Fun, 100m, month: 11);

        var result = await CreateSut(new DateTime(2026, 12, 20)).ExecuteAsync();

        Assert.Equal(700m, result.BudgetTotal);
        var category = Assert.Single(result.Categories);
        Assert.Equal(Food, category.CategoryId);
    }

    [Fact]
    public async Task OnFirstDayOfMonth_ExpectedShareIsOneDayAndLastMonthIsIgnored()
    {
        Budget(Food, 310m);
        Expense(Food, 200m, new DateTime(2026, 11, 30));
        Expense(Food, 5m, new DateTime(2026, 12, 1));

        var result = await CreateSut(new DateTime(2026, 12, 1)).ExecuteAsync();

        Assert.Equal(1, result.DayOfMonth);
        Assert.Equal(31, result.RemainingDays);
        Assert.Equal(5m, result.VariableSpent);
        Assert.Equal(1m / 31m, result.ExpectedRatio);
        Assert.Equal(10m, result.ExpectedSpent);
        Assert.Equal(-5m, result.PaceDifference);
        Assert.Equal(FreeToSpendPace.UnderPlan, result.Pace);
    }

    [Fact]
    public async Task OnLastDayOfMonth_WholeBudgetIsExpectedAndOneDayRemains()
    {
        Budget(Food, 290m);
        Expense(Food, 200m, new DateTime(2027, 2, 27));
        Expense(Food, 50m, new DateTime(2027, 3, 1));

        var result = await CreateSut(new DateTime(2027, 2, 28)).ExecuteAsync();

        Assert.Equal(28, result.DaysInMonth);
        Assert.Equal(1, result.RemainingDays);
        Assert.Equal(1m, result.ExpectedRatio);
        Assert.Equal(290m, result.ExpectedSpent);
        Assert.Equal(90m, result.FreeToSpend);
        Assert.Equal(90m, result.DailyAllowance);
        Assert.Equal(new DateTime(2027, 2, 28), result.MonthEnd);
    }

    [Fact]
    public async Task LeapYearFebruary_Has29Days()
    {
        Budget(Food, 290m);

        var result = await CreateSut(new DateTime(2028, 2, 10)).ExecuteAsync();

        Assert.Equal(29, result.DaysInMonth);
        Assert.Equal(20, result.RemainingDays);
    }

    [Fact]
    public async Task Pace_ComparesVariableSpendingWithElapsedShareOfMonth()
    {
        Budget(Food, 310m);
        Budget(Fun, 310m);
        Expense(Food, 300m, new DateTime(2026, 12, 9));

        var result = await CreateSut(new DateTime(2026, 12, 10)).ExecuteAsync();

        Assert.Equal(200m, result.ExpectedSpent);
        Assert.Equal(100m, result.PaceDifference);
        Assert.Equal(FreeToSpendPace.OverPlan, result.Pace);
    }

    [Fact]
    public async Task Pace_WithinOneCurrencyUnit_IsOnPlan()
    {
        Budget(Food, 310m);
        Expense(Food, 100.40m, new DateTime(2026, 12, 9));

        var result = await CreateSut(new DateTime(2026, 12, 10)).ExecuteAsync();

        Assert.Equal(FreeToSpendPace.OnPlan, result.Pace);
    }

    [Fact]
    public async Task Pace_ExcludesFixedCostsFromPlanAndSpending()
    {
        Budget(Housing, 1000m);
        Budget(Food, 310m);
        Recurring("rent", Housing, 1000m, new DateTime(2026, 1, 1)).LetzteAusfuehrung = new DateTime(2026, 12, 1);
        Expense(Housing, 1000m, new DateTime(2026, 12, 1), recurringId: "rent");

        var result = await CreateSut(new DateTime(2026, 12, 10)).ExecuteAsync();

        Assert.Equal(310m, result.VariableBudget);
        Assert.Equal(0m, result.SpentRatio);
        Assert.Equal(FreeToSpendPace.UnderPlan, result.Pace);
    }

    [Fact]
    public async Task Categories_ReportPerCategoryPlanAndSpend()
    {
        Budget(Food, 400m);
        Budget(Fun, 100m);
        Expense(Food, 312m, new DateTime(2026, 12, 4));
        Expense(Fun, 40m, new DateTime(2026, 12, 4));
        Recurring("streaming", Fun, 10m, new DateTime(2026, 1, 30));

        var result = await CreateSut(new DateTime(2026, 12, 20)).ExecuteAsync();

        var food = result.Categories.Single(c => c.CategoryId == Food);
        Assert.Equal(400m, food.Budget);
        Assert.Equal(0m, food.FixedCosts);
        Assert.Equal(312m, food.Spent);
        Assert.Equal(88m, food.FreeToSpend);
        Assert.Equal(0.78m, food.SpentRatio);

        var fun = result.Categories.Single(c => c.CategoryId == Fun);
        Assert.Equal(10m, fun.FixedCosts);
        Assert.Equal(50m, fun.FreeToSpend);
    }

    [Fact]
    public async Task UsesClockToday_ByDefault_AndAcceptsExplicitDate()
    {
        Budget(Food, 300m);
        var sut = CreateSut(new DateTime(2026, 12, 20, 23, 30, 0));

        var byClock = await sut.ExecuteAsync();
        var explicitDate = await sut.ExecuteAsync(new DateTime(2027, 1, 1));

        Assert.Equal(new DateTime(2026, 12, 20), byClock.Today);
        Assert.Equal(new DateTime(2027, 1, 1), explicitDate.MonthStart);
        Assert.Equal(31, explicitDate.RemainingDays);
    }

    [Fact]
    public async Task WeeklyRecurring_AlreadyExecutedBookings_DoNotCoverOpenInstances()
    {
        Budget(Food, 400m);
        var box = Recurring("veggie-box", Food, 25m, new DateTime(2026, 12, 7), RecurrenceInterval.Weekly);
        box.LetzteAusfuehrung = new DateTime(2026, 12, 14);
        Expense(Food, 25m, new DateTime(2026, 12, 7), recurringId: "veggie-box");
        Expense(Food, 25m, new DateTime(2026, 12, 14), recurringId: "veggie-box");

        var result = await CreateSut(new DateTime(2026, 12, 18)).ExecuteAsync();

        // December 21 and 28 are still to come.
        Assert.Equal(50m, result.OpenFixedCosts);
        Assert.Equal(300m, result.FreeToSpend);
    }

    [Fact]
    public async Task WeeklyRecurring_ExecutedInstanceShiftedLater_DoesNotCoverOpenInstances()
    {
        Budget(Food, 400m);
        var box = Recurring("veggie-box", Food, 25m, new DateTime(2026, 12, 14), RecurrenceInterval.Weekly);
        box.LetzteAusfuehrung = new DateTime(2026, 12, 14);
        box.Exceptions.Add(new RecurringException
        {
            InstanceDate = new DateTime(2026, 12, 14), Type = RecurringExceptionType.Shift, ShiftToDate = new DateTime(2026, 12, 16)
        });
        Expense(Food, 25m, new DateTime(2026, 12, 16), recurringId: "veggie-box");

        var result = await CreateSut(new DateTime(2026, 12, 18)).ExecuteAsync();

        Assert.Equal(50m, result.OpenFixedCosts);
    }

    [Fact]
    public async Task WeeklyRecurring_ExecutedBookingMovedToAnotherDay_IsRecognizedByItsInstanceId()
    {
        Budget(Food, 400m);
        var box = Recurring("veggie-box", Food, 25m, new DateTime(2026, 12, 14), RecurrenceInterval.Weekly);
        box.LetzteAusfuehrung = new DateTime(2026, 12, 14);
        Expense(Food, 25m, new DateTime(2026, 12, 17), recurringId: "veggie-box");
        _transactions[^1].Id = Finanzuebersicht.Core.Sync.RecurringInstanceIds.For("veggie-box", new DateTime(2026, 12, 14));

        var result = await CreateSut(new DateTime(2026, 12, 18)).ExecuteAsync();

        Assert.Equal(50m, result.OpenFixedCosts);
    }
}
