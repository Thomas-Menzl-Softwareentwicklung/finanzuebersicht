using Finanzuebersicht.Models;

namespace Finanzuebersicht.Core.Services;

/// <summary>Monthly and yearly fixed costs of a set of standing orders.</summary>
public readonly record struct FixedCostTotals(decimal Monthly, decimal Yearly);

/// <summary>
/// Converts standing orders (expenses) to fixed costs per month and per year.
/// A year has 52 weeks and 365 days; monthly values are the yearly value divided by 12.
/// Amounts stay in the single display currency and are never converted.
/// </summary>
public static class FixedCostCalculator
{
    private const int MonthsPerYear = 12;

    /// <summary>
    /// Active expense whose date range contains <paramref name="today"/>.
    /// Paused, ended, not yet started standing orders and income do not count.
    /// </summary>
    public static bool IsFixedCost(RecurringTransaction recurring, DateTime today)
    {
        if (!recurring.Aktiv || recurring.Typ != TransactionType.Ausgabe)
            return false;

        var day = today.Date;
        if (recurring.Startdatum.Date > day)
            return false;

        return !recurring.Enddatum.HasValue || recurring.Enddatum.Value.Date >= day;
    }

    /// <summary>Amount of one booking; a variable amount uses the last booked value when there is one.</summary>
    public static decimal AmountPerOccurrence(RecurringTransaction recurring)
    {
        var amount = recurring.IsVariableAmount
            ? recurring.LastBookedAmount ?? recurring.Betrag
            : recurring.Betrag;
        return Math.Abs(amount);
    }

    public static decimal YearlyAmount(RecurringTransaction recurring)
        => Round(ExactYearly(recurring));

    public static decimal MonthlyAmount(RecurringTransaction recurring)
        => Round(ExactYearly(recurring) / MonthsPerYear);

    /// <summary>
    /// Totals of the items that count as fixed costs. The monthly total comes from the exact yearly
    /// sum, so it does not drift by the rounding of single rows.
    /// </summary>
    public static FixedCostTotals Summarize(IEnumerable<RecurringTransaction> recurringItems, DateTime today)
    {
        var yearly = recurringItems
            .Where(item => IsFixedCost(item, today))
            .Sum(ExactYearly);
        return new FixedCostTotals(Round(yearly / MonthsPerYear), Round(yearly));
    }

    private static decimal ExactYearly(RecurringTransaction recurring)
    {
        var factor = Math.Max(1, recurring.IntervalFactor);
        decimal perYear = recurring.Interval switch
        {
            RecurrenceInterval.Daily => 365m,
            RecurrenceInterval.Weekly => 52m,
            RecurrenceInterval.Monthly => 12m,
            RecurrenceInterval.Quarterly => 4m,
            RecurrenceInterval.Yearly => 1m,
            _ => 12m
        };
        return AmountPerOccurrence(recurring) * perYear / factor;
    }

    private static decimal Round(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);
}
