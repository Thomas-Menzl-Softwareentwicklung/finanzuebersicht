using System.Globalization;
using Finanzuebersicht.Models;

namespace Finanzuebersicht.Tests.Core.Services;

public class FixedCostCalculatorTests
{
    private static readonly DateTime Today = new(2026, 12, 6);

    private static RecurringTransaction Expense(
        decimal betrag,
        RecurrenceInterval interval = RecurrenceInterval.Monthly,
        int factor = 1) => new()
    {
        Titel = "Test",
        Betrag = betrag,
        Typ = TransactionType.Ausgabe,
        Interval = interval,
        IntervalFactor = factor,
        Startdatum = new DateTime(2025, 1, 1),
        Aktiv = true
    };

    [Theory]
    [InlineData(RecurrenceInterval.Weekly, 1, 10, 520, "43.33")]
    [InlineData(RecurrenceInterval.Weekly, 2, 10, 260, "21.67")]
    [InlineData(RecurrenceInterval.Monthly, 1, 850, 10200, "850")]
    [InlineData(RecurrenceInterval.Monthly, 2, 30, 180, "15")]
    [InlineData(RecurrenceInterval.Quarterly, 1, 90, 360, "30")]
    [InlineData(RecurrenceInterval.Yearly, 1, 288, 288, "24")]
    [InlineData(RecurrenceInterval.Yearly, 2, 240, 120, "10")]
    [InlineData(RecurrenceInterval.Daily, 1, 1, 365, "30.42")]
    public void YearlyAndMonthly_ConvertEachInterval(
        RecurrenceInterval interval, int factor, double betrag, double yearly, string monthly)
    {
        var recurring = Expense((decimal)betrag, interval, factor);

        Assert.Equal((decimal)yearly, FixedCostCalculator.YearlyAmount(recurring));
        // String: since .NET 11 double -> decimal is exact, so 43.33 would not become 43.33m.
        Assert.Equal(decimal.Parse(monthly, CultureInfo.InvariantCulture), FixedCostCalculator.MonthlyAmount(recurring));
    }

    [Fact]
    public void IntervalFactorBelowOne_IsTreatedAsOne()
    {
        var recurring = Expense(50m, RecurrenceInterval.Monthly, factor: 0);

        Assert.Equal(50m, FixedCostCalculator.MonthlyAmount(recurring));
    }

    [Fact]
    public void NegativeStoredAmount_CountsAsPositiveCost()
    {
        var recurring = Expense(-19.99m);

        Assert.Equal(19.99m, FixedCostCalculator.MonthlyAmount(recurring));
    }

    [Fact]
    public void VariableAmount_UsesLastBookedAmount()
    {
        var recurring = Expense(70m);
        recurring.IsVariableAmount = true;
        recurring.LastBookedAmount = 82.40m;

        Assert.Equal(82.40m, FixedCostCalculator.AmountPerOccurrence(recurring));
        Assert.Equal(988.80m, FixedCostCalculator.YearlyAmount(recurring));
    }

    [Fact]
    public void VariableAmount_WithoutBooking_FallsBackToPlannedAmount()
    {
        var recurring = Expense(70m, RecurrenceInterval.Quarterly);
        recurring.IsVariableAmount = true;
        recurring.LastBookedAmount = null;

        Assert.Equal(70m, FixedCostCalculator.AmountPerOccurrence(recurring));
        Assert.Equal(23.33m, FixedCostCalculator.MonthlyAmount(recurring));
    }

    [Fact]
    public void FixedAmount_IgnoresLastBookedAmount()
    {
        var recurring = Expense(15.99m);
        recurring.LastBookedAmount = 13.99m;

        Assert.Equal(15.99m, FixedCostCalculator.AmountPerOccurrence(recurring));
    }

    [Fact]
    public void IsFixedCost_ActiveExpenseInRange_IsCounted()
    {
        Assert.True(FixedCostCalculator.IsFixedCost(Expense(10m), Today));
    }

    [Fact]
    public void IsFixedCost_PausedStandingOrder_IsNotCounted()
    {
        var recurring = Expense(10m);
        recurring.Aktiv = false;

        Assert.False(FixedCostCalculator.IsFixedCost(recurring, Today));
    }

    [Fact]
    public void IsFixedCost_EndedStandingOrder_IsNotCounted()
    {
        var recurring = Expense(10m);
        recurring.Enddatum = Today.AddDays(-1);

        Assert.False(FixedCostCalculator.IsFixedCost(recurring, Today));
    }

    [Fact]
    public void IsFixedCost_EndingToday_IsStillCounted()
    {
        var recurring = Expense(10m);
        recurring.Enddatum = Today;

        Assert.True(FixedCostCalculator.IsFixedCost(recurring, Today));
    }

    [Fact]
    public void IsFixedCost_NotYetStarted_IsNotCounted()
    {
        var recurring = Expense(10m);
        recurring.Startdatum = Today.AddDays(10);

        Assert.False(FixedCostCalculator.IsFixedCost(recurring, Today));
    }

    [Fact]
    public void IsFixedCost_Income_IsNotCounted()
    {
        var recurring = Expense(2500m);
        recurring.Typ = TransactionType.Einnahme;

        Assert.False(FixedCostCalculator.IsFixedCost(recurring, Today));
    }

    [Fact]
    public void Summarize_SumsOnlyCountedItems()
    {
        var paused = Expense(100m);
        paused.Aktiv = false;
        var ended = Expense(100m);
        ended.Enddatum = Today.AddMonths(-1);
        var income = Expense(100m);
        income.Typ = TransactionType.Einnahme;

        var totals = FixedCostCalculator.Summarize(
            [Expense(850m), Expense(288m, RecurrenceInterval.Yearly), paused, ended, income],
            Today);

        Assert.Equal(874m, totals.Monthly);
        Assert.Equal(10488m, totals.Yearly);
    }

    [Fact]
    public void Summarize_MonthlyTotalComesFromExactYearly_NotFromRoundedRows()
    {
        // Three weekly 10.00 items: each row shows 43.33, but 3 × 520 / 12 = 130.00.
        var items = Enumerable.Range(0, 3).Select(_ => Expense(10m, RecurrenceInterval.Weekly)).ToList();

        var totals = FixedCostCalculator.Summarize(items, Today);

        Assert.Equal(1560m, totals.Yearly);
        Assert.Equal(130m, totals.Monthly);
    }

    [Fact]
    public void Summarize_Empty_IsZero()
    {
        var totals = FixedCostCalculator.Summarize([], Today);

        Assert.Equal(0m, totals.Monthly);
        Assert.Equal(0m, totals.Yearly);
    }

    [Theory]
    [InlineData("de-DE")]
    [InlineData("en-US")]
    [InlineData("ja-JP")]
    [InlineData("fr-CH")]
    public void Calculation_DoesNotDependOnCultureOrDisplayCurrency(string cultureName)
    {
        // Amounts are stored in the single display currency; switching it (e.g. to USD or JPY)
        // never converts values, so the calculation must give identical numbers in every culture.
        var previous = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(cultureName);
            var totals = FixedCostCalculator.Summarize(
                [Expense(1234.56m), Expense(99.99m, RecurrenceInterval.Quarterly)],
                Today);

            Assert.Equal(15214.68m, totals.Yearly);
            Assert.Equal(1267.89m, totals.Monthly);
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }
}
