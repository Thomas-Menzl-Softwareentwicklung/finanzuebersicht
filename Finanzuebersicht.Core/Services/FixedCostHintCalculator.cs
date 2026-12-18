using Finanzuebersicht.Models;

namespace Finanzuebersicht.Core.Services;

public enum FixedCostHintKind
{
    CancellationDeadline,
    YearlyPayment,
    PriceIncrease
}

/// <summary>Latest price rise of a standing order.</summary>
public sealed record PriceIncrease(DateTime Since, decimal OldAmount, decimal NewAmount, decimal YearlyExtra);

/// <summary>
/// One hint card in Planung → Fixkosten (1.29, Pro). <see cref="Date"/> is the last cancellation day, the due
/// date or the day of the price change; <see cref="Amount"/> the yearly payment or the new price.
/// </summary>
public sealed record FixedCostHint(
    FixedCostHintKind Kind,
    RecurringTransaction Recurring,
    DateTime Date,
    int DaysUntil,
    decimal Amount,
    PriceIncrease? Increase,
    DateTime? ReminderDate);

/// <summary>Hinweise zu Preiserhöhung, Kündigungsfrist und Jahreszahlung aus den gespeicherten Daten.</summary>
public static class FixedCostHintCalculator
{
    public const int PriceIncreaseDays = 90;
    public const int UpcomingDays = 30;
    public const int MaxHints = 5;

    /// <summary>The newest history entry when it is higher than the one before and at most 90 days old.</summary>
    public static PriceIncrease? GetRecentIncrease(RecurringTransaction recurring, DateTime today)
    {
        today = today.Date;
        var history = recurring.PriceHistory.OrderBy(p => p.ValidFrom).ToList();
        if (history.Count < 2)
            return null;

        var latest = history[^1];
        var previous = history[^2];
        var since = latest.ValidFrom.Date;
        var oldAmount = Math.Abs(previous.Amount);
        var newAmount = Math.Abs(latest.Amount);
        if (newAmount <= oldAmount || since > today || (today - since).TotalDays > PriceIncreaseDays)
            return null;

        var perOccurrence = FixedCostCalculator.AmountPerOccurrence(recurring);
        var occurrencesPerYear = perOccurrence == 0 ? 12m : FixedCostCalculator.YearlyAmount(recurring) / perOccurrence;
        var yearlyExtra = Math.Round((newAmount - oldAmount) * occurrencesPerYear, 2, MidpointRounding.AwayFromZero);
        return new PriceIncrease(since, oldAmount, newAmount, yearlyExtra);
    }

    public static IReadOnlyList<FixedCostHint> Build(IEnumerable<RecurringTransaction> fixedCosts, DateTime today)
    {
        today = today.Date;
        var deadlines = new List<FixedCostHint>();
        var yearly = new List<FixedCostHint>();
        var increases = new List<FixedCostHint>();

        foreach (var r in fixedCosts)
        {
            try
            {
                if (r.Contract is { } contract && ContractDeadlineCalculator.TryCalculate(contract, today) is { } deadline
                    && !ContractDeadlineCalculator.IsAlreadyCancelled(r, deadline))
                {
                    if (deadline.LastCancellationDay is { } last && Within(today, last, out var days))
                    {
                        var reminder = deadline.ReminderDate is { } rd && rd.Date >= today ? rd.Date : (DateTime?)null;
                        deadlines.Add(new FixedCostHint(FixedCostHintKind.CancellationDeadline, r, last, days, FixedCostCalculator.AmountPerOccurrence(r), null, reminder));
                    }
                }

                if (r.Interval == RecurrenceInterval.Yearly
                    && RecurringScheduleCalculator.GetNextDueDate(r, today) is { } due
                    && Within(today, due.Date, out var dueDays))
                {
                    yearly.Add(new FixedCostHint(FixedCostHintKind.YearlyPayment, r, due.Date, dueDays, FixedCostCalculator.AmountPerOccurrence(r), null, null));
                }

                if (GetRecentIncrease(r, today) is { } increase)
                {
                    increases.Add(new FixedCostHint(FixedCostHintKind.PriceIncrease, r, increase.Since,
                        -(int)(today - increase.Since).TotalDays, increase.NewAmount, increase, null));
                }
            }
            catch (Exception)
            {
                // Implausible data (e.g. from sync) skips only this standing order.
            }
        }

        return deadlines.OrderBy(h => h.Date)
            .Concat(yearly.OrderBy(h => h.Date))
            .Concat(increases.OrderByDescending(h => h.Date))
            .Take(MaxHints)
            .ToList();
    }

    private static bool Within(DateTime today, DateTime date, out int days)
    {
        days = (int)(date.Date - today).TotalDays;
        return days >= 0 && days <= UpcomingDays;
    }
}
