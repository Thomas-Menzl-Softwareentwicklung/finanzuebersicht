using Finanzuebersicht.Core.Services;
using Finanzuebersicht.Models;

namespace Finanzuebersicht.Application.UseCases.RecurringTransactions;

/// <summary>One standing order counted as fixed cost.</summary>
public sealed record FixedCostItem(
    RecurringTransaction Recurring,
    decimal AmountPerOccurrence,
    decimal MonthlyAmount,
    decimal YearlyAmount,
    string? CategoryId,
    string? CategoryName,
    string? CategoryColor,
    PriceIncrease? RecentIncrease = null)
{
    public bool IsVariableAmount => Recurring.IsVariableAmount;
}

/// <summary>Fixed costs of one category; <see cref="CategoryId"/> is null for a missing or unknown category.</summary>
public sealed record FixedCostCategoryShare(
    string? CategoryId,
    string? CategoryName,
    string? CategoryColor,
    decimal MonthlyAmount,
    decimal Share);

public sealed record FixedCostsOverview(
    decimal MonthlyTotal,
    decimal YearlyTotal,
    IReadOnlyList<FixedCostCategoryShare> Categories,
    IReadOnlyList<FixedCostItem> Items,
    int NotCountedCount,
    int StandingOrderCount,
    IReadOnlyList<FixedCostHint>? Hints = null)
{
    /// <summary>Hints for Pro (1.29); empty when there are none.</summary>
    public IReadOnlyList<FixedCostHint> Hints { get; init; } = Hints ?? [];
}

/// <summary>Fixed costs from the existing standing orders (Free): totals, split by category, list.</summary>
public class LoadFixedCostsUseCase(
    IRecurringTransactionRepository recurringTransactionRepository,
    ICategoryRepository categoryRepository,
    IClock? clock = null)
{
    private readonly IClock _clock = clock ?? SystemClock.Instance;

    public async Task<FixedCostsOverview> ExecuteAsync(CancellationToken cancellationToken = default)
    {
        var today = _clock.Today;
        var recurringItems = await recurringTransactionRepository.GetRecurringTransactionsAsync();
        cancellationToken.ThrowIfCancellationRequested();
        var categories = (await categoryRepository.GetCategoriesAsync())
            .GroupBy(c => c.Id)
            .ToDictionary(g => g.Key, g => g.First());

        var counted = recurringItems.Where(r => FixedCostCalculator.IsFixedCost(r, today)).ToList();
        var notCounted = recurringItems.Count(r =>
            r.Typ == TransactionType.Ausgabe
            && (!r.Aktiv || (r.Enddatum.HasValue && r.Enddatum.Value.Date < today)));

        var items = counted
            .Select(r =>
            {
                categories.TryGetValue(r.KategorieId ?? string.Empty, out var category);
                return new FixedCostItem(
                    r,
                    FixedCostCalculator.AmountPerOccurrence(r),
                    FixedCostCalculator.MonthlyAmount(r),
                    FixedCostCalculator.YearlyAmount(r),
                    category?.Id,
                    category?.Name,
                    category?.Color,
                    SafeRecentIncrease(r, today));
            })
            .OrderByDescending(i => i.YearlyAmount)
            .ThenBy(i => i.Recurring.Titel, StringComparer.CurrentCultureIgnoreCase)
            .ToList();

        var totals = FixedCostCalculator.Summarize(counted, today);
        var sumOfRows = items.Sum(i => i.MonthlyAmount);

        var shares = items
            .GroupBy(i => i.CategoryId)
            .Select(g =>
            {
                var monthly = g.Sum(i => i.MonthlyAmount);
                var first = g.First();
                return new FixedCostCategoryShare(
                    g.Key,
                    first.CategoryName,
                    first.CategoryColor,
                    monthly,
                    sumOfRows == 0 ? 0 : Math.Round(monthly / sumOfRows, 4, MidpointRounding.AwayFromZero));
            })
            .OrderByDescending(s => s.MonthlyAmount)
            .ThenBy(s => s.CategoryName, StringComparer.CurrentCultureIgnoreCase)
            .ToList();

        return new FixedCostsOverview(totals.Monthly, totals.Yearly, shares, items, notCounted, recurringItems.Count,
            FixedCostHintCalculator.Build(counted, today));
    }

    private static PriceIncrease? SafeRecentIncrease(RecurringTransaction recurring, DateTime today)
    {
        try { return FixedCostHintCalculator.GetRecentIncrease(recurring, today); }
        catch (Exception) { return null; }
    }
}
