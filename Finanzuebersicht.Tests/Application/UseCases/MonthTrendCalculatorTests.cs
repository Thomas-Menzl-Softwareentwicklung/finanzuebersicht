using Finanzuebersicht.Application.UseCases.Dashboard;

namespace Finanzuebersicht.Tests.Application.UseCases;

public class MonthTrendCalculatorTests
{
    private static MonthIncomeExpense M(int month, decimal income, decimal expenses)
        => new() { Year = 2026, Month = month, Einnahmen = income, Ausgaben = expenses };

    [Fact]
    public void Calculate_SavedIsNetOfLastMonth_WithSavingsRate()
    {
        var result = MonthTrendCalculator.Calculate([M(10, 3000m, 2500m), M(11, 2700m, 2214m)]);

        Assert.Equal(486m, result.Gespart);
        Assert.Equal(18m, Math.Round(result.SparQuote!.Value));
    }

    [Fact]
    public void Calculate_SavingsRateIsNull_WhenLastMonthHasNoIncome()
    {
        var result = MonthTrendCalculator.Calculate([M(11, 0m, 120m)]);

        Assert.Equal(-120m, result.Gespart);
        Assert.Null(result.SparQuote);
    }

    [Fact]
    public void Calculate_AverageExpenses_IgnoresMonthsWithoutAnyBookings()
    {
        var result = MonthTrendCalculator.Calculate(
        [
            M(6, 0m, 0m),
            M(7, 0m, 0m),
            M(8, 2000m, 1000m),
            M(9, 2000m, 2000m),
            M(10, 0m, 0m),
            M(11, 2000m, 3000m)
        ]);

        Assert.Equal(2000m, result.DurchschnittAusgaben);
        Assert.Equal(3, result.MonateMitDaten);
    }

    [Fact]
    public void Calculate_BestMonth_IsMonthWithHighestNet()
    {
        var result = MonthTrendCalculator.Calculate([M(7, 3000m, 2600m), M(8, 3000m, 2490m), M(9, 3000m, 2700m)]);

        Assert.NotNull(result.BesterMonat);
        Assert.Equal(8, result.BesterMonat!.Month);
        Assert.Equal(510m, result.BesterMonat.Netto);
    }

    [Fact]
    public void Calculate_BestMonth_IsNull_WhenNoMonthSavedMoney()
    {
        var result = MonthTrendCalculator.Calculate([M(8, 1000m, 1200m), M(9, 0m, 0m)]);

        Assert.Null(result.BesterMonat);
    }

    [Fact]
    public void Calculate_EmptyMonths_YieldsZeroesAndNoBestMonth()
    {
        var result = MonthTrendCalculator.Calculate([M(10, 0m, 0m), M(11, 0m, 0m)]);

        Assert.Equal(0m, result.Gespart);
        Assert.Null(result.SparQuote);
        Assert.Equal(0m, result.DurchschnittAusgaben);
        Assert.Equal(0, result.MonateMitDaten);
        Assert.Null(result.BesterMonat);
        Assert.False(result.HasData);
    }

    [Fact]
    public void Calculate_KeepsMonthsInGivenOrder()
    {
        var result = MonthTrendCalculator.Calculate([M(10, 1m, 0m), M(11, 2m, 0m)]);

        Assert.Equal([10, 11], result.Monate.Select(m => m.Month));
        Assert.True(result.HasData);
    }
}
