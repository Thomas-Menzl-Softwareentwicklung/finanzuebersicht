using System.Globalization;
using Finanzuebersicht.Core.Sync;
using Finanzuebersicht.Models;

namespace Finanzuebersicht.Application.UseCases.Dashboard;

/// <summary>
/// Calculates "Frei verfügbar" and the budget pace for the current month from category budgets,
/// booked expenses and recurring transactions. Shared by the dashboard and the home-screen widget.
/// <para>
/// Definition: only categories with a positive budget for the month count. Recurring expenses in
/// those categories are fixed costs (booked amount once booked, planned amount while open). Every
/// other expense in those categories is variable spending. Free = budgets − fixed costs − variable
/// spending. Income, transfers, categories without budget and the account filter play no part.
/// </para>
/// </summary>
public class LoadFreeToSpendUseCase(
    IBudgetRepository budgetRepository,
    ITransactionRepository transactionRepository,
    IRecurringTransactionRepository recurringTransactionRepository,
    IClock? clock = null)
{
    private const decimal OnPlanTolerance = 1m;

    private readonly IClock _clock = clock ?? SystemClock.Instance;

    public async Task<FreeToSpendResult> ExecuteAsync(DateTime? today = null, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var day = (today ?? _clock.Today).Date;
        var monthStart = new DateTime(day.Year, day.Month, 1);
        var daysInMonth = DateTime.DaysInMonth(day.Year, day.Month);
        var monthEnd = monthStart.AddDays(daysInMonth - 1);
        var remainingDays = daysInMonth - day.Day + 1;
        var expectedRatio = (decimal)day.Day / daysInMonth;

        var empty = new FreeToSpendResult
        {
            Today = day,
            MonthStart = monthStart,
            MonthEnd = monthEnd,
            DayOfMonth = day.Day,
            DaysInMonth = daysInMonth,
            RemainingDays = remainingDays,
            ExpectedRatio = expectedRatio,
            Pace = FreeToSpendPace.OnPlan
        };

        var budgets = EffectiveBudgets(await budgetRepository.GetBudgetsAsync() ?? [], day.Year, day.Month);
        if (budgets.Count == 0)
            return empty;

        cancellationToken.ThrowIfCancellationRequested();
        var expenses = (await transactionRepository.GetTransactionsAsync(monthStart, monthEnd) ?? [])
            .Where(t => !t.IsTransfer
                && t.Typ == TransactionType.Ausgabe
                && t.Datum.Date >= monthStart
                && t.Datum.Date <= monthEnd
                && budgets.ContainsKey(t.KategorieId))
            .ToList();

        var fixedBooked = new Dictionary<string, decimal>();
        var fixedOpen = new Dictionary<string, decimal>();
        var spent = new Dictionary<string, decimal>();
        foreach (var expense in expenses)
        {
            var target = string.IsNullOrWhiteSpace(expense.DauerauftragId) ? spent : fixedBooked;
            Add(target, expense.KategorieId, Math.Abs(expense.Betrag));
        }

        cancellationToken.ThrowIfCancellationRequested();
        var recurringItems = await recurringTransactionRepository.GetRecurringTransactionsAsync() ?? [];
        foreach (var recurring in recurringItems.Where(r => r.Aktiv
                     && r.Typ == TransactionType.Ausgabe
                     && budgets.ContainsKey(r.KategorieId)))
        {
            var booked = expenses.Where(t => t.DauerauftragId == recurring.Id).ToList();
            var openInstances = CountOpenInstances(recurring, monthStart, monthEnd, booked);
            if (openInstances == 0)
                continue;

            var amount = Math.Abs(recurring.IsVariableAmount
                ? recurring.LastBookedAmount ?? recurring.Betrag
                : recurring.Betrag);
            Add(fixedOpen, recurring.KategorieId, amount * openInstances);
        }

        var categories = budgets
            .Select(b =>
            {
                var fixedCosts = Get(fixedBooked, b.Key) + Get(fixedOpen, b.Key);
                var categorySpent = Get(spent, b.Key);
                var variableBudget = b.Value - fixedCosts;
                return new FreeToSpendCategory(
                    b.Key,
                    b.Value,
                    fixedCosts,
                    categorySpent,
                    variableBudget - categorySpent,
                    SpentRatio(categorySpent, variableBudget));
            })
            .OrderBy(c => c.CategoryId, StringComparer.Ordinal)
            .ToList();

        var budgetTotal = categories.Sum(c => c.Budget);
        var fixedTotal = categories.Sum(c => c.FixedCosts);
        var openFixed = fixedOpen.Values.Sum();
        var variableSpent = categories.Sum(c => c.Spent);
        var variableBudgetTotal = budgetTotal - fixedTotal;
        var free = variableBudgetTotal - variableSpent;
        var expectedSpent = RoundCents(Math.Max(0m, variableBudgetTotal) * day.Day / daysInMonth);
        var paceDifference = variableSpent - expectedSpent;

        return empty with
        {
            HasBudget = true,
            BudgetTotal = budgetTotal,
            FixedCosts = fixedTotal,
            OpenFixedCosts = openFixed,
            VariableBudget = variableBudgetTotal,
            VariableSpent = variableSpent,
            FreeToSpend = free,
            DailyAllowance = RoundCents(Math.Max(0m, free) / remainingDays),
            ExpectedSpent = expectedSpent,
            PaceDifference = paceDifference,
            SpentRatio = SpentRatio(variableSpent, variableBudgetTotal),
            Pace = PaceFor(free, paceDifference),
            Categories = categories
        };
    }

    /// <summary>
    /// Instances of <paramref name="recurring"/> whose effective date (after skip/shift exceptions) falls
    /// into the month and that are not booked yet. Instances due in an earlier month are not counted.
    /// </summary>
    internal static int CountOpenInstances(
        RecurringTransaction recurring,
        DateTime monthStart,
        DateTime monthEnd,
        IReadOnlyCollection<Transaction> bookings)
    {
        var start = recurring.Startdatum.Date;
        var end = recurring.Enddatum?.Date;
        var first = recurring.LetzteAusfuehrung.HasValue
            ? RecurringScheduleCalculator.GetNextInstance(recurring, recurring.LetzteAusfuehrung.Value)
            : start;
        if (first < start)
            first = start;

        var effectiveDates = new List<DateTime>();
        var candidate = first;
        while (candidate <= monthEnd && (end is null || candidate <= end))
        {
            if (TryGetEffectiveDate(recurring, candidate, out var effective) && effective >= monthStart && effective <= monthEnd)
                effectiveDates.Add(effective);

            var next = RecurringScheduleCalculator.GetNextInstance(recurring, candidate);
            if (next <= candidate)
                break;
            candidate = next;
        }

        // Later instances moved into this month by a shift exception.
        effectiveDates.AddRange((recurring.Exceptions ?? [])
            .Where(e => e.Type == RecurringExceptionType.Shift
                && e.ShiftToDate.HasValue
                && e.InstanceDate.Date > monthEnd
                && (end is null || e.InstanceDate.Date <= end)
                && e.ShiftToDate.Value.Date >= monthStart
                && e.ShiftToDate.Value.Date <= monthEnd)
            .Select(e => e.ShiftToDate!.Value.Date));

        // Instances up to the last execution are already left out above, so their bookings must not cover
        // an open one. A booking matches the instance on its date; bookings on other dates (booked early
        // or late) cover the remaining instances one by one so nothing is counted twice.
        var unmatchedBookings = bookings
            .Where(b => !BelongsToExecutedInstance(recurring, b))
            .Select(b => b.Datum.Date)
            .ToList();
        var open = 0;
        foreach (var date in effectiveDates)
        {
            var match = unmatchedBookings.FindIndex(d => d == date);
            if (match >= 0)
                unmatchedBookings.RemoveAt(match);
            else
                open++;
        }

        return Math.Max(0, open - unmatchedBookings.Count);
    }

    /// <summary>True when the booking stands for an instance up to <see cref="RecurringTransaction.LetzteAusfuehrung"/>.</summary>
    private static bool BelongsToExecutedInstance(RecurringTransaction recurring, Transaction booking)
    {
        if (recurring.LetzteAusfuehrung?.Date is not { } last)
            return false;

        // Auto-booked instances carry their scheduled date in the id, also after the user moved the booking.
        var prefix = RecurringInstanceIds.PrefixFor(recurring.Id);
        if (booking.Id.StartsWith(prefix, StringComparison.Ordinal)
            && DateTime.TryParseExact(booking.Id[prefix.Length..], RecurringInstanceIds.DateFormat,
                CultureInfo.InvariantCulture, DateTimeStyles.None, out var instance))
            return instance <= last;

        var date = booking.Datum.Date;
        return date <= last || (recurring.Exceptions ?? []).Any(e => e.Type == RecurringExceptionType.Shift
            && e.InstanceDate.Date <= last
            && e.ShiftToDate?.Date == date);
    }

    internal static bool TryGetEffectiveDate(RecurringTransaction recurring, DateTime candidate, out DateTime effective)
    {
        effective = candidate.Date;
        var exception = recurring.Exceptions?.FirstOrDefault(e => e.InstanceDate.Date == candidate.Date);
        if (exception is null)
            return true;

        if (exception.Type == RecurringExceptionType.Skip)
            return false;

        if (exception.Type == RecurringExceptionType.Shift && exception.ShiftToDate.HasValue)
            effective = exception.ShiftToDate.Value.Date;

        return true;
    }

    private static Dictionary<string, decimal> EffectiveBudgets(IEnumerable<CategoryBudget> budgets, int year, int month)
    {
        var result = new Dictionary<string, decimal>();
        foreach (var group in budgets.Where(b => !string.IsNullOrWhiteSpace(b.KategorieId)).GroupBy(b => b.KategorieId))
        {
            var effective = group.FirstOrDefault(b => b.Jahr == year && b.Monat == month)
                ?? group.FirstOrDefault(b => b.Jahr == null && b.Monat == month)
                ?? group.FirstOrDefault(b => b.Jahr == null && b.Monat == null);
            if (effective is { Betrag: > 0 })
                result[group.Key] = effective.Betrag;
        }

        return result;
    }

    internal static decimal RoundCents(decimal amount)
        => Math.Round(amount, 2, MidpointRounding.AwayFromZero);

    private static decimal SpentRatio(decimal spent, decimal variableBudget)
        => variableBudget > 0 ? spent / variableBudget : 1m;

    internal static FreeToSpendPace PaceFor(decimal free, decimal paceDifference)
    {
        if (free < 0)
            return FreeToSpendPace.OverBudget;
        if (paceDifference >= OnPlanTolerance)
            return FreeToSpendPace.OverPlan;
        if (paceDifference <= -OnPlanTolerance)
            return FreeToSpendPace.UnderPlan;
        return FreeToSpendPace.OnPlan;
    }

    private static void Add(Dictionary<string, decimal> target, string key, decimal amount)
        => target[key] = Get(target, key) + amount;

    private static decimal Get(Dictionary<string, decimal> source, string key)
        => source.TryGetValue(key, out var value) ? value : 0m;
}
