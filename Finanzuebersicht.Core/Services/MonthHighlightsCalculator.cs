using Finanzuebersicht.Models;

namespace Finanzuebersicht.Core.Services;

/// <summary>The month's largest expense that did not come from a standing order.</summary>
public sealed record LargestExpenseHighlight(string Title, decimal Amount, DateTime Date, string CategoryName, string CategoryIcon);

/// <summary>A standing order whose price rose within the month (first old to last new amount).</summary>
public sealed record PriceIncreaseHighlight(string RecurringId, string Title, decimal OldAmount, decimal NewAmount, DateTime Since, decimal YearlyExtra);

/// <summary>A category clearly above its average of the previous months. Empty id/name: uncategorized.</summary>
public sealed record CategorySpikeHighlight(string CategoryId, string CategoryName, string CategoryIcon, decimal Amount, decimal Average, decimal Extra);

/// <summary>Result of <see cref="MonthHighlightsCalculator.Calculate"/> ("Aufgefallen", 1.29 Pro).</summary>
public sealed record MonthHighlights(
    LargestExpenseHighlight? LargestExpense,
    IReadOnlyList<PriceIncreaseHighlight> PriceIncreases,
    IReadOnlyList<CategorySpikeHighlight> CategorySpikes)
{
    public bool IsEmpty => LargestExpense is null && PriceIncreases.Count == 0 && CategorySpikes.Count == 0;
}

/// <summary>
/// What stood out in a month: the largest one-off expense, price increases of expense standing orders and
/// categories clearly above their usual level. Pure; only booked transactions, transfers excluded.
/// </summary>
public static class MonthHighlightsCalculator
{
    public const int HistoryMonths = 6;
    public const int MinHistoryMonths = 3;
    public const decimal SpikeFactor = 1.5m;
    public const decimal MinExtra = 50m;
    public const int MaxSpikes = 3;

    private const string UnknownIcon = "❓";

    /// <param name="transactions">Bookings of the month and of the <see cref="HistoryMonths"/> months before.</param>
    public static MonthHighlights Calculate(
        DateTime month,
        IReadOnlyList<Transaction> transactions,
        IReadOnlyList<Category> categories,
        IReadOnlyList<RecurringTransaction> recurring)
    {
        var start = new DateTime(month.Year, month.Month, 1);
        var end = start.AddMonths(1);
        var byId = categories.GroupBy(c => c.Id).ToDictionary(g => g.Key, g => g.First());

        var expenses = transactions.Where(t => !t.IsTransfer && t.Typ == TransactionType.Ausgabe).ToList();
        var inMonth = expenses.Where(t => t.Datum >= start && t.Datum < end).ToList();

        return new MonthHighlights(
            Largest(inMonth, byId),
            PriceIncreases(recurring, start, end),
            Spikes(expenses, inMonth, start, byId));
    }

    private static LargestExpenseHighlight? Largest(List<Transaction> inMonth, Dictionary<string, Category> categories)
    {
        var largest = inMonth
            .Where(t => string.IsNullOrEmpty(t.DauerauftragId))
            .OrderByDescending(t => Math.Abs(t.Betrag))
            .ThenBy(t => t.Datum)
            .ThenBy(t => t.Titel, StringComparer.OrdinalIgnoreCase)
            .FirstOrDefault();
        if (largest is null)
            return null;

        var (_, name, icon) = Resolve(largest.KategorieId, categories);
        var title = string.IsNullOrWhiteSpace(largest.Titel) ? name : largest.Titel;
        return new LargestExpenseHighlight(title, Math.Abs(largest.Betrag), largest.Datum.Date, name, icon);
    }

    private static List<PriceIncreaseHighlight> PriceIncreases(IReadOnlyList<RecurringTransaction> recurring, DateTime start, DateTime end)
    {
        var result = new List<PriceIncreaseHighlight>();
        foreach (var order in recurring.Where(r => r.Typ == TransactionType.Ausgabe))
        {
            try
            {
                if (PriceIncrease(order, start, end) is { } increase)
                    result.Add(increase);
            }
            catch (Exception ex) when (ex is ArithmeticException or ArgumentException or InvalidOperationException)
            {
                // Implausible data (e.g. from sync) skips only this standing order, like FixedCostHintCalculator.Build.
            }
        }

        return result.OrderByDescending(p => p.YearlyExtra).ThenBy(p => p.Title, StringComparer.OrdinalIgnoreCase).ToList();
    }

    private static PriceIncreaseHighlight? PriceIncrease(RecurringTransaction order, DateTime start, DateTime end)
    {
        var history = order.PriceHistory.OrderBy(p => p.ValidFrom).ToList();
        if (history.Count < 2)
            return null;
        // First change within the month that has an earlier entry to compare with
        // (an order created this month compares with its starting price).
        var firstInMonth = history.FindIndex(1, p => p.ValidFrom >= start && p.ValidFrom < end);
        if (firstInMonth < 1)
            return null;

        var lastInMonth = history.FindLastIndex(p => p.ValidFrom >= start && p.ValidFrom < end);
        var oldAmount = Math.Abs(history[firstInMonth - 1].Amount);
        var newAmount = Math.Abs(history[lastInMonth].Amount);
        if (newAmount <= oldAmount)
            return null;

        var perOccurrence = FixedCostCalculator.AmountPerOccurrence(order);
        var occurrencesPerYear = perOccurrence == 0 ? 12m : FixedCostCalculator.YearlyAmount(order) / perOccurrence;
        var yearlyExtra = Math.Round((newAmount - oldAmount) * occurrencesPerYear, 2, MidpointRounding.AwayFromZero);
        return new PriceIncreaseHighlight(order.Id, order.Titel, oldAmount, newAmount, history[firstInMonth].ValidFrom.Date, yearlyExtra);
    }

    private static List<CategorySpikeHighlight> Spikes(
        List<Transaction> expenses, List<Transaction> inMonth, DateTime start, Dictionary<string, Category> categories)
    {
        var historyStart = start.AddMonths(-HistoryMonths);
        var history = expenses.Where(t => t.Datum >= historyStart && t.Datum < start).ToList();

        string Key(Transaction t) => categories.ContainsKey(t.KategorieId ?? string.Empty) ? t.KategorieId! : string.Empty;

        var result = new List<CategorySpikeHighlight>();
        foreach (var group in inMonth.GroupBy(Key))
        {
            var amount = group.Sum(t => Math.Abs(t.Betrag));
            var monthly = history
                .Where(t => Key(t) == group.Key)
                .GroupBy(t => (t.Datum.Year, t.Datum.Month))
                .Select(g => g.Sum(t => Math.Abs(t.Betrag)))
                .Where(sum => sum > 0)
                .ToList();
            if (monthly.Count < MinHistoryMonths)
                continue;

            var average = monthly.Average();
            var extra = amount - average;
            if (amount < average * SpikeFactor || extra < MinExtra)
                continue;

            var (id, name, icon) = Resolve(group.Key, categories);
            result.Add(new CategorySpikeHighlight(id, name, icon, amount, average, extra));
        }

        return result.OrderByDescending(s => s.Extra).Take(MaxSpikes).ToList();
    }

    private static (string Id, string Name, string Icon) Resolve(string? categoryId, Dictionary<string, Category> categories)
        => categoryId is not null && categories.TryGetValue(categoryId, out var category)
            ? (category.Id, category.Name, category.Icon)
            : (string.Empty, string.Empty, UnknownIcon);
}
