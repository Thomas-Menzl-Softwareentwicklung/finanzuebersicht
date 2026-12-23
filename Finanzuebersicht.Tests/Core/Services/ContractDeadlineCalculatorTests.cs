using Finanzuebersicht.Core.Services;
using Finanzuebersicht.Models;
using Xunit;

namespace Finanzuebersicht.Tests.Core.Services;

public class ContractDeadlineCalculatorTests
{
    private static ContractTerms T(DateTime end, int notice, NoticePeriodUnit unit, int renewal, int reminder) => new()
    {
        MinimumTermEnd = end,
        NoticePeriod = notice,
        NoticePeriodUnit = unit,
        RenewalMonths = renewal,
        CancellationReminderDays = reminder
    };

    private static DateTime D(int y, int m, int d) => new(y, m, d);

    [Fact]
    public void Calculate_DesignExample_ReturnsDec31AndReminderDec17()
    {
        var r = ContractDeadlineCalculator.Calculate(T(D(2027, 3, 31), 3, NoticePeriodUnit.Months, 12, 14), D(2026, 12, 10));
        Assert.Equal(ContractDeadlineKind.FixedDate, r.Kind);
        Assert.Equal(D(2026, 12, 31), r.LastCancellationDay);
        Assert.Equal(D(2026, 12, 17), r.ReminderDate);
        Assert.Equal(D(2027, 3, 31), r.TermEnd);
    }

    [Fact]
    public void Calculate_OnLastDay_StillThatDay()
    {
        var r = ContractDeadlineCalculator.Calculate(T(D(2027, 3, 31), 3, NoticePeriodUnit.Months, 12, 14), D(2026, 12, 31));
        Assert.Equal(D(2026, 12, 31), r.LastCancellationDay);
        Assert.Equal(D(2027, 3, 31), r.TermEnd);
    }

    [Fact]
    public void Calculate_DayAfter_RollsForwardOneRenewal()
    {
        var r = ContractDeadlineCalculator.Calculate(T(D(2027, 3, 31), 3, NoticePeriodUnit.Months, 12, 14), D(2027, 1, 1));
        Assert.Equal(ContractDeadlineKind.FixedDate, r.Kind);
        Assert.Equal(D(2027, 12, 31), r.LastCancellationDay);
        Assert.Equal(D(2028, 3, 31), r.TermEnd);
    }

    [Fact]
    public void Calculate_TermLongPast_RollsForwardToFutureDeadline()
    {
        var r = ContractDeadlineCalculator.Calculate(T(D(2019, 3, 31), 3, NoticePeriodUnit.Months, 12, 0), D(2026, 12, 10));
        Assert.Equal(D(2026, 12, 31), r.LastCancellationDay);
        Assert.Equal(D(2027, 3, 31), r.TermEnd);
        Assert.Null(r.ReminderDate);
    }

    [Fact]
    public void Calculate_DaysAndWeeks()
    {
        var days = ContractDeadlineCalculator.Calculate(T(D(2027, 3, 31), 14, NoticePeriodUnit.Days, 12, 0), D(2026, 12, 10));
        Assert.Equal(D(2027, 3, 17), days.LastCancellationDay);
        var weeks = ContractDeadlineCalculator.Calculate(T(D(2027, 3, 31), 4, NoticePeriodUnit.Weeks, 12, 0), D(2026, 12, 10));
        Assert.Equal(D(2027, 3, 3), weeks.LastCancellationDay);
    }

    [Theory]
    [InlineData(2027, 8, 31, 6, 2027, 2, 28)]
    [InlineData(2028, 8, 31, 6, 2028, 2, 29)]
    [InlineData(2027, 4, 30, 1, 2027, 3, 30)]
    public void SubtractNotice_MonthEnds(int y, int m, int d, int months, int ey, int em, int ed)
    {
        Assert.Equal(D(ey, em, ed), ContractDeadlineCalculator.SubtractNotice(D(y, m, d), months, NoticePeriodUnit.Months));
    }

    [Fact]
    public void Calculate_RollForwardFromOriginal_KeepsDay31()
    {
        var r = ContractDeadlineCalculator.Calculate(T(D(2020, 3, 31), 1, NoticePeriodUnit.Months, 12, 0), D(2026, 12, 10));
        Assert.Equal(D(2027, 3, 31), r.TermEnd);
    }

    [Fact]
    public void Calculate_MonthlyCancellable_BeforeTermEnd_IsFixedDate()
    {
        var r = ContractDeadlineCalculator.Calculate(T(D(2027, 3, 31), 1, NoticePeriodUnit.Months, 0, 7), D(2026, 12, 10));
        Assert.Equal(ContractDeadlineKind.FixedDate, r.Kind);
        Assert.Equal(D(2027, 2, 28), r.LastCancellationDay);
        Assert.Equal(D(2027, 2, 21), r.ReminderDate);
    }

    [Fact]
    public void Calculate_MonthlyCancellable_AfterTermEnd_IsAnyTime()
    {
        var r = ContractDeadlineCalculator.Calculate(T(D(2027, 3, 31), 1, NoticePeriodUnit.Months, 0, 7), D(2027, 6, 15));
        Assert.Equal(ContractDeadlineKind.AnyTime, r.Kind);
        Assert.Null(r.LastCancellationDay);
        Assert.Null(r.ReminderDate);
        Assert.Equal(D(2027, 7, 15), r.TermEnd);
    }

    [Fact]
    public void Calculate_IgnoresTimeOfDay()
    {
        var r = ContractDeadlineCalculator.Calculate(T(D(2027, 3, 31).AddHours(13), 3, NoticePeriodUnit.Months, 12, 0), D(2026, 12, 31).AddHours(23));
        Assert.Equal(D(2026, 12, 31), r.LastCancellationDay);
    }

    [Fact]
    public void TryCalculate_ImplausibleOrOverflowingTerms_ReturnsNull()
    {
        var today = new DateTime(2026, 12, 10);
        Assert.Null(ContractDeadlineCalculator.TryCalculate(
            new ContractTerms { MinimumTermEnd = default, NoticePeriod = 1, NoticePeriodUnit = NoticePeriodUnit.Months, RenewalMonths = 12 }, today));
        Assert.Null(ContractDeadlineCalculator.TryCalculate(
            new ContractTerms { MinimumTermEnd = new DateTime(2027, 3, 31), NoticePeriod = int.MaxValue, NoticePeriodUnit = NoticePeriodUnit.Months, RenewalMonths = 12 }, today));
        Assert.NotNull(ContractDeadlineCalculator.TryCalculate(
            new ContractTerms { MinimumTermEnd = new DateTime(2027, 3, 31), NoticePeriod = 3, NoticePeriodUnit = NoticePeriodUnit.Months, RenewalMonths = 12 }, today));
    }
}
