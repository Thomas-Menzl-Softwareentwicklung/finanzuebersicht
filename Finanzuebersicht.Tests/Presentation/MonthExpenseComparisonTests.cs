using System.Globalization;
using Finanzuebersicht.Presentation;

namespace Finanzuebersicht.Tests.Presentation;

public class MonthExpenseComparisonTests
{
    private static readonly CultureInfo De = CultureInfo.GetCultureInfo("de-DE");
    private static readonly CultureInfo En = CultureInfo.GetCultureInfo("en-US");

    private static string Plain(string s) => s.Replace(' ', ' ').Replace(' ', ' ');

    [Fact]
    public void LowerThanPreviousMonth_NegativePercentAndIsLower()
    {
        var c = new MonthExpenseComparison(1107.99m, 2051.83m);

        Assert.Equal(-46m, c.ChangePercent);
        Assert.True(c.IsLower);
        Assert.Equal("−46 %", Plain(c.FormatChange(De)));
        Assert.Equal("−46%", Plain(c.FormatChange(En)));
    }

    [Fact]
    public void HigherThanPreviousMonth_PositivePercent()
    {
        var c = new MonthExpenseComparison(1120m, 1000m);

        Assert.Equal(12m, c.ChangePercent);
        Assert.False(c.IsLower);
        Assert.Equal("+12 %", Plain(c.FormatChange(De)));
    }

    [Fact]
    public void Unchanged_NoSign()
    {
        var c = new MonthExpenseComparison(500m, 500m);

        Assert.Equal(0m, c.ChangePercent);
        Assert.Equal("0 %", Plain(c.FormatChange(De)));
    }

    [Fact]
    public void NoPreviousMonth_NoPercent()
    {
        var c = new MonthExpenseComparison(250m, 0m);

        Assert.False(c.HasVormonat);
        Assert.Null(c.ChangePercent);
        Assert.Equal(string.Empty, c.FormatChange(De));
        Assert.True(c.HasData);
    }

    [Fact]
    public void NoData_HiddenAndZeroRatios()
    {
        var c = new MonthExpenseComparison(0m, 0m);

        Assert.False(c.HasData);
        Assert.Equal(0d, c.AktuellRatio);
        Assert.Equal(0d, c.VormonatRatio);
    }

    [Fact]
    public void Ratios_RelativeToLargerMonth()
    {
        var c = new MonthExpenseComparison(500m, 1000m);

        Assert.Equal(0.5d, c.AktuellRatio, 3);
        Assert.Equal(1d, c.VormonatRatio, 3);
    }
}
