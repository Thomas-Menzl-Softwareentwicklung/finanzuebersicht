using Finanzuebersicht.Core.Services;
using Finanzuebersicht.Models;

namespace Finanzuebersicht.Tests.Core.Services;

public class RecurringScheduleCalculatorOpenOccurrencesTests
{
    private static readonly DateTime From = new(2026, 12, 10);
    private static readonly DateTime To = new(2026, 12, 23);

    private static RecurringTransaction Monthly(DateTime? lastRun = null, params RecurringException[] exceptions) => new()
    {
        Id = "r1",
        Titel = "Strom",
        Interval = RecurrenceInterval.Monthly,
        Startdatum = new DateTime(2026, 9, 15),
        LetzteAusfuehrung = lastRun ?? new DateTime(2026, 11, 15),
        Aktiv = true,
        Exceptions = exceptions.ToList()
    };

    private static RecurringException Skip(DateTime instance) => new() { InstanceDate = instance, Type = RecurringExceptionType.Skip };

    private static RecurringException Shift(DateTime instance, DateTime to) => new() { InstanceDate = instance, Type = RecurringExceptionType.Shift, ShiftToDate = to };

    [Fact]
    public void GetOpenOccurrences_MonthlyInWindow_ReturnsInstance()
        => Assert.Equal([new DateTime(2026, 12, 15)], RecurringScheduleCalculator.GetOpenOccurrences(Monthly(), From, To));

    [Fact]
    public void GetOpenOccurrences_BookedToday_NotReturned()
    {
        var day = new DateTime(2026, 12, 15);
        Assert.Empty(RecurringScheduleCalculator.GetOpenOccurrences(Monthly(lastRun: day), day, day));
    }

    [Fact]
    public void GetOpenOccurrences_SkippedInstance_NotReturned()
        => Assert.Empty(RecurringScheduleCalculator.GetOpenOccurrences(Monthly(null, Skip(new DateTime(2026, 12, 15))), From, To));

    [Fact]
    public void GetOpenOccurrences_ShiftedIntoWindow_ReturnsNewDate()
    {
        var recurring = Monthly(new DateTime(2026, 10, 15),
            Shift(new DateTime(2026, 11, 15), new DateTime(2026, 12, 20)),
            Skip(new DateTime(2026, 12, 15)));

        Assert.Equal([new DateTime(2026, 12, 20)], RecurringScheduleCalculator.GetOpenOccurrences(recurring, From, To));
    }

    [Fact]
    public void GetOpenOccurrences_ShiftedOutOfWindow_NotReturned()
        => Assert.Empty(RecurringScheduleCalculator.GetOpenOccurrences(
            Monthly(null, Shift(new DateTime(2026, 12, 15), new DateTime(2027, 1, 5))), From, To));

    [Fact]
    public void GetOpenOccurrences_Weekly_ReturnsEveryOccurrence()
    {
        var weekly = new RecurringTransaction
        {
            Interval = RecurrenceInterval.Weekly,
            Startdatum = new DateTime(2026, 12, 7),
            Aktiv = true
        };

        Assert.Equal([new DateTime(2026, 12, 14), new DateTime(2026, 12, 21)],
            RecurringScheduleCalculator.GetOpenOccurrences(weekly, From, To));
    }

    [Fact]
    public void GetOpenOccurrences_Inactive_ReturnsEmpty()
    {
        var recurring = Monthly();
        recurring.Aktiv = false;
        Assert.Empty(RecurringScheduleCalculator.GetOpenOccurrences(recurring, From, To));
    }

    [Fact]
    public void GetOpenOccurrences_EndBeforeInstance_ReturnsEmpty()
    {
        var recurring = Monthly();
        recurring.Enddatum = new DateTime(2026, 12, 1);
        Assert.Empty(RecurringScheduleCalculator.GetOpenOccurrences(recurring, From, To));
    }
}
