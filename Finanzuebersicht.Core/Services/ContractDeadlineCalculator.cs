using Finanzuebersicht.Models;

namespace Finanzuebersicht.Core.Services;

public enum ContractDeadlineKind
{
    /// <summary>Es gibt einen letzten Kündigungstag.</summary>
    FixedDate,

    /// <summary>Nach der Mindestlaufzeit jederzeit mit Frist kündbar.</summary>
    AnyTime
}

/// <summary>Ergebnis von <see cref="ContractDeadlineCalculator.Calculate"/>.</summary>
/// <param name="LastCancellationDay">Nur bei <see cref="ContractDeadlineKind.FixedDate"/>.</param>
/// <param name="TermEnd">Laufzeitende, zu dem die Kündigung wirkt (bei AnyTime: heute + Frist).</param>
/// <param name="ReminderDate">Letzter Kündigungstag minus Erinnerungstage; fehlt bei AnyTime oder 0 Tagen.</param>
public sealed record ContractDeadline(
    ContractDeadlineKind Kind,
    DateTime? LastCancellationDay,
    DateTime TermEnd,
    DateTime? ReminderDate);

/// <summary>
/// Berechnet den letzten Kündigungstag eines Vertrags. Im Zweifel fällt der Tag früher, nie später.
/// </summary>
public static class ContractDeadlineCalculator
{
    /// <summary>Safety cap for the roll-forward loop (renewals of at least 1 month over 1000 years).</summary>
    private const int MaxRenewals = 12000;

    private static readonly DateTime MinPlausible = new(1900, 1, 1);
    private static readonly DateTime MaxPlausible = new(2200, 12, 31);

    /// <summary>False for contract data that cannot be meant (e.g. an end date 01.01.0001 from sync).</summary>
    public static bool IsPlausible(ContractTerms terms) =>
        terms.MinimumTermEnd.Date >= MinPlausible && terms.MinimumTermEnd.Date <= MaxPlausible;

    /// <summary>
    /// Like <see cref="Calculate"/>, but null for data that cannot be meant (implausible end date, a notice
    /// period that runs outside the calendar), so views never fail on contract data from sync or backups.
    /// </summary>
    public static ContractDeadline? TryCalculate(ContractTerms terms, DateTime today)
    {
        if (terms is null || !IsPlausible(terms))
            return null;
        try
        {
            return Calculate(terms, today);
        }
        catch (ArgumentOutOfRangeException)
        {
            return null;
        }
    }

    /// <summary>
    /// True when the standing order ends by the term end: the contract has already been cancelled, so there is
    /// no deadline left to point out.
    /// </summary>
    public static bool IsAlreadyCancelled(RecurringTransaction recurring, ContractDeadline deadline) =>
        recurring.Enddatum is { } end && end.Date <= deadline.TermEnd.Date;

    public static ContractDeadline Calculate(ContractTerms terms, DateTime today)
    {
        ArgumentNullException.ThrowIfNull(terms);
        today = today.Date;
        var termEnd = terms.MinimumTermEnd.Date;
        var notice = Math.Max(0, terms.NoticePeriod);
        var unit = terms.NoticePeriodUnit;

        var last = SubtractNotice(termEnd, notice, unit);
        if (today <= last)
            return FixedDate(last, termEnd, terms.CancellationReminderDays);

        if (terms.RenewalMonths > 0)
        {
            for (var k = 1; k <= MaxRenewals; k++)
            {
                // Always from the original end, so a 31st does not drift to the 28th via short months.
                var candidateEnd = termEnd.AddMonths(k * terms.RenewalMonths);
                var candidateLast = SubtractNotice(candidateEnd, notice, unit);
                if (candidateLast >= today)
                    return FixedDate(candidateLast, candidateEnd, terms.CancellationReminderDays);
            }
        }

        return new ContractDeadline(ContractDeadlineKind.AnyTime, null, AddNotice(today, notice, unit), null);
    }

    public static DateTime SubtractNotice(DateTime date, int notice, NoticePeriodUnit unit) => unit switch
    {
        NoticePeriodUnit.Days => date.Date.AddDays(-notice),
        NoticePeriodUnit.Weeks => date.Date.AddDays(-7 * notice),
        _ => date.Date.AddMonths(-notice)
    };

    public static DateTime AddNotice(DateTime date, int notice, NoticePeriodUnit unit) => unit switch
    {
        NoticePeriodUnit.Days => date.Date.AddDays(notice),
        NoticePeriodUnit.Weeks => date.Date.AddDays(7 * notice),
        _ => date.Date.AddMonths(notice)
    };

    private static ContractDeadline FixedDate(DateTime last, DateTime termEnd, int reminderDays)
        => new(
            ContractDeadlineKind.FixedDate,
            last,
            termEnd,
            reminderDays > 0 ? last.AddDays(-reminderDays) : null);
}
