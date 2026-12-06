using Finanzuebersicht.Application.UseCases.SparZiele;
using Finanzuebersicht.Models;

namespace Finanzuebersicht.Application.UseCases.Dashboard;

/// <summary>
/// Monthly review (Free): savings rate, budgets kept, savings goals and expense categories
/// compared with the previous month. Always across all accounts.
/// </summary>
public class LoadMonthReviewUseCase(
    LoadDashboardMonthUseCase loadDashboardMonthUseCase,
    ISparZielRepository sparZielRepository,
    ITransactionRepository transactionRepository)
{
    public async Task<MonthReviewData> ExecuteAsync(DateTime month, DateTime today, CancellationToken cancellationToken = default)
    {
        var start = new DateTime(month.Year, month.Month, 1);
        var current = await loadDashboardMonthUseCase.ExecuteAsync(start, today, cancellationToken: cancellationToken);
        var previous = await loadDashboardMonthUseCase.ExecuteAsync(start.AddMonths(-1), today, cancellationToken: cancellationToken);

        var budgets = current.BudgetHinweise;
        var sparziele = await LoadGoalsAsync(start);

        return new MonthReviewData
        {
            Month = start,
            HasData = current.GesamtEinnahmen > 0 || current.GesamtAusgaben > 0,
            Einnahmen = current.GesamtEinnahmen,
            Ausgaben = current.GesamtAusgaben,
            GespartVormonat = previous.Bilanz,
            BudgetsGesamt = budgets.Count,
            BudgetsEingehalten = budgets.Count(b => b.Verbrauch <= b.BudgetBetrag),
            UeberschritteneBudgets = budgets
                .Where(b => b.Verbrauch > b.BudgetBetrag)
                .OrderByDescending(b => b.Verbrauch - b.BudgetBetrag)
                .Select(b => b.CategoryName)
                .ToList(),
            Sparziele = sparziele,
            Kategorien = CompareCategories(current.KategorieAusgaben, previous.KategorieAusgaben)
        };
    }

    private async Task<List<MonthReviewGoal>> LoadGoalsAsync(DateTime start)
    {
        var goals = await sparZielRepository.GetSparZieleAsync();
        if (goals.Count == 0)
            return [];

        var monthEnd = start.AddMonths(1).AddTicks(-1);
        var transactions = await transactionRepository.GetTransactionsAsync(new DateTime(1900, 1, 1), monthEnd);
        var linkedUntilMonthEnd = SparZielProgressCalculator.SumLinkedAmounts(transactions);
        var linkedInMonth = SparZielProgressCalculator.SumLinkedAmounts(transactions.Where(t => t.Datum >= start));

        return goals
            .Select(goal =>
            {
                linkedUntilMonthEnd.TryGetValue(goal.Id, out var linked);
                linkedInMonth.TryGetValue(goal.Id, out var contribution);
                var progress = goal.AktuellerBetrag + linked;
                return new MonthReviewGoal
                {
                    Titel = goal.Titel,
                    Icon = goal.Icon,
                    ZielBetrag = goal.ZielBetrag,
                    BeitragImMonat = contribution,
                    Fortschritt = progress,
                    ReachedBeforeMonth = goal.ZielBetrag > 0 && progress - contribution >= goal.ZielBetrag
                };
            })
            .Where(goal => !goal.ReachedBeforeMonth)
            .OrderByDescending(goal => goal.BeitragImMonat)
            .ThenByDescending(goal => goal.FortschrittProzent)
            .ToList();
    }

    private static List<MonthReviewCategory> CompareCategories(List<CategorySummary> current, List<CategorySummary> previous)
    {
        var largest = current.Count > 0 ? current.Max(c => c.Total) : 0m;
        return current
            .Select(category =>
            {
                var before = previous.FirstOrDefault(p => p.CategoryId == category.CategoryId)?.Total ?? 0m;
                return new MonthReviewCategory
                {
                    CategoryId = category.CategoryId,
                    Name = category.CategoryName,
                    Icon = category.Icon,
                    Color = category.Color,
                    Betrag = category.Total,
                    BetragVormonat = before,
                    AenderungProzent = before > 0 ? (category.Total - before) / before * 100 : null,
                    Anteil = largest > 0 ? (double)(category.Total / largest) : 0d
                };
            })
            .ToList();
    }
}

public sealed class MonthReviewData
{
    public DateTime Month { get; init; }
    public bool HasData { get; init; }
    public decimal Einnahmen { get; init; }
    public decimal Ausgaben { get; init; }
    public decimal Gespart => Einnahmen - Ausgaben;

    /// <summary>Share of income that was saved, in percent; null without income.</summary>
    public decimal? Sparquote => Einnahmen > 0 ? Gespart / Einnahmen * 100 : null;

    public decimal GespartVormonat { get; init; }
    public decimal GespartDifferenz => Gespart - GespartVormonat;

    public int BudgetsGesamt { get; init; }
    public int BudgetsEingehalten { get; init; }
    public IReadOnlyList<string> UeberschritteneBudgets { get; init; } = [];

    public IReadOnlyList<MonthReviewGoal> Sparziele { get; init; } = [];
    public IReadOnlyList<MonthReviewCategory> Kategorien { get; init; } = [];
}

public sealed class MonthReviewGoal
{
    public string Titel { get; init; } = string.Empty;
    public string Icon { get; init; } = string.Empty;
    public decimal ZielBetrag { get; init; }
    public decimal BeitragImMonat { get; init; }

    /// <summary>Saved amount at the end of the reviewed month.</summary>
    public decimal Fortschritt { get; init; }

    public decimal FortschrittProzent => ZielBetrag > 0 ? Math.Min(Fortschritt / ZielBetrag * 100, 100) : 0;
    public bool Erreicht => ZielBetrag > 0 && Fortschritt >= ZielBetrag;

    internal bool ReachedBeforeMonth { get; init; }
}

public sealed class MonthReviewCategory
{
    public string CategoryId { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public string Icon { get; init; } = string.Empty;
    public string? Color { get; init; }
    public decimal Betrag { get; init; }
    public decimal BetragVormonat { get; init; }

    /// <summary>Change against the previous month in percent; null when the category had no expenses then.</summary>
    public decimal? AenderungProzent { get; init; }

    /// <summary>Amount relative to the largest category (0–1), for the bar.</summary>
    public double Anteil { get; init; }
}
