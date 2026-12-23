using Finanzuebersicht.Application.UseCases.Dashboard;
using Finanzuebersicht.Application.UseCases.SparZiele;
using Finanzuebersicht.Models;

namespace Finanzuebersicht.Application.UseCases.Widgets;

/// <summary>
/// Builds the widget snapshot: for every day from today to the end of the month the values of
/// <see cref="LoadFreeToSpendUseCase"/> for that day (so today matches the dashboard exactly), per-category
/// ratios and pace, the next fixed cost, plus savings goals. No I/O besides the repositories.
/// </summary>
public class BuildWidgetSnapshotUseCase(
    LoadFreeToSpendUseCase freeToSpend,
    LoadSparZieleUseCase goals,
    ICategoryRepository categoryRepository,
    IRecurringTransactionRepository recurringTransactionRepository,
    IClock? clock = null)
{
    private const int FixedCostHorizonDays = 400;

    private readonly IClock _clock = clock ?? SystemClock.Instance;

    public async Task<WidgetSnapshot> ExecuteAsync(WidgetSnapshotOptions options, CancellationToken cancellationToken = default)
    {
        var today = _clock.Today.Date;
        var monthEnd = new DateTime(today.Year, today.Month, DateTime.DaysInMonth(today.Year, today.Month));

        var names = (await categoryRepository.GetCategoriesAsync() ?? [])
            .GroupBy(c => c.Id)
            .ToDictionary(g => g.Key, g => g.First().Name ?? string.Empty);
        var recurring = await recurringTransactionRepository.GetRecurringTransactionsAsync() ?? [];

        var days = new List<WidgetDay>();
        IReadOnlyList<FreeToSpendCategory> todaysCategories = [];
        for (var day = today; day <= monthEnd; day = day.AddDays(1))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var result = await freeToSpend.ExecuteAsync(day, cancellationToken);
            if (day == today)
                todaysCategories = result.Categories;

            days.Add(new WidgetDay(
                day,
                result.HasBudget,
                result.FreeToSpend,
                result.DailyAllowance,
                result.RemainingDays,
                result.SpentRatio,
                result.ExpectedRatio,
                result.PaceDifference,
                result.Pace,
                BuildCategories(result, names),
                FindNextFixedCost(recurring, day)));
        }

        var goalSummaries = await goals.ExecuteAsync(cancellationToken);

        return new WidgetSnapshot
        {
            GeneratedAt = DateTime.UtcNow,
            ValidUntil = monthEnd,
            CurrencyCode = options.CurrencyCode,
            LanguageCode = options.LanguageCode,
            HasPro = options.HasPro,
            HideOnLockScreen = options.HideOnLockScreen,
            Days = days,
            Goals = goalSummaries
                .Select(g => new WidgetGoal(g.SparZiel.Id, g.SparZiel.Titel ?? string.Empty, g.SparZiel.Icon ?? string.Empty, g.SparZiel.ZielBetrag, g.GesamtFortschritt))
                .ToList(),
            Categories = todaysCategories
                .Select(c => new WidgetCategoryOption(c.CategoryId, NameOf(names, c.CategoryId)))
                .OrderBy(c => c.Name, StringComparer.CurrentCulture)
                .ThenBy(c => c.Id, StringComparer.Ordinal)
                .ToList()
        };
    }

    private static IReadOnlyList<WidgetCategoryDay> BuildCategories(FreeToSpendResult result, IReadOnlyDictionary<string, string> names)
    {
        if (!result.HasBudget)
            return [];

        return result.Categories
            .Select(c =>
            {
                var variableBudget = c.Budget - c.FixedCosts;
                var expected = LoadFreeToSpendUseCase.RoundCents(Math.Max(0m, variableBudget) * result.DayOfMonth / result.DaysInMonth);
                var difference = c.Spent - expected;
                return (Day: new WidgetCategoryDay(c.CategoryId, NameOf(names, c.CategoryId), c.SpentRatio,
                    LoadFreeToSpendUseCase.PaceFor(c.FreeToSpend, difference)), Difference: difference);
            })
            .OrderByDescending(x => x.Difference)
            .ThenBy(x => x.Day.Name, StringComparer.CurrentCulture)
            .ThenBy(x => x.Day.Id, StringComparer.Ordinal)
            .Select(x => x.Day)
            .ToList();
    }

    /// <summary>
    /// Next instance (after skip/shift exceptions) of an active recurring expense that falls on or after
    /// <paramref name="day"/> and is not booked yet (instances up to <c>LetzteAusfuehrung</c> count as booked).
    /// Earliest date wins, ties by title.
    /// </summary>
    internal static WidgetFixedCost? FindNextFixedCost(IEnumerable<RecurringTransaction> recurring, DateTime day)
    {
        day = day.Date;
        var horizon = day.AddDays(FixedCostHorizonDays);
        WidgetFixedCost? best = null;

        foreach (var item in recurring.Where(r => r.Aktiv && r.Typ == TransactionType.Ausgabe))
        {
            var next = NextEffectiveDate(item, day, horizon);
            if (next is null)
                continue;

            var candidate = new WidgetFixedCost(
                item.Titel ?? string.Empty,
                next.Value,
                Math.Abs(item.IsVariableAmount ? item.LastBookedAmount ?? item.Betrag : item.Betrag),
                (next.Value - day).Days);

            if (best is null
                || candidate.Date < best.Date
                || (candidate.Date == best.Date && string.CompareOrdinal(candidate.Title, best.Title) < 0))
                best = candidate;
        }

        return best;
    }

    private static DateTime? NextEffectiveDate(RecurringTransaction recurring, DateTime day, DateTime horizon)
    {
        var start = recurring.Startdatum.Date;
        var end = recurring.Enddatum?.Date;
        var candidate = recurring.LetzteAusfuehrung.HasValue
            ? RecurringScheduleCalculator.GetNextInstance(recurring, recurring.LetzteAusfuehrung.Value)
            : start;
        if (candidate < start)
            candidate = start;

        DateTime? best = null;
        while (candidate <= horizon && (end is null || candidate <= end))
        {
            if (LoadFreeToSpendUseCase.TryGetEffectiveDate(recurring, candidate, out var effective)
                && effective >= day
                && (best is null || effective < best))
                best = effective;

            // Shifts move an instance by a few days at most in practice; stop once candidates are past the best date
            // by more than a month so a later shift moved earlier is still seen.
            if (best is not null && candidate > best.Value.AddDays(31))
                break;

            var next = RecurringScheduleCalculator.GetNextInstance(recurring, candidate);
            if (next <= candidate)
                break;
            candidate = next;
        }

        return best;
    }

    private static string NameOf(IReadOnlyDictionary<string, string> names, string id)
        => names.TryGetValue(id, out var name) ? name : string.Empty;
}
