using Finanzuebersicht.Core.Services;

namespace Finanzuebersicht.Application.UseCases.Dashboard;

/// <summary>
/// "Aufgefallen" in the monthly review (1.29, Pro): loads the month plus the
/// <see cref="MonthHighlightsCalculator.HistoryMonths"/> months before and lets the calculator pick what stood out.
/// </summary>
public class LoadMonthHighlightsUseCase(
    ITransactionRepository transactionRepository,
    ICategoryRepository categoryRepository,
    IRecurringTransactionRepository recurringTransactionRepository)
{
    public async Task<MonthHighlights> ExecuteAsync(DateTime month, CancellationToken cancellationToken = default)
    {
        var start = new DateTime(month.Year, month.Month, 1);
        var transactions = await transactionRepository.GetTransactionsAsync(
            start.AddMonths(-MonthHighlightsCalculator.HistoryMonths), start.AddMonths(1).AddDays(-1));
        var categories = await categoryRepository.GetCategoriesAsync();
        var recurring = await recurringTransactionRepository.GetRecurringTransactionsAsync();
        cancellationToken.ThrowIfCancellationRequested();
        return MonthHighlightsCalculator.Calculate(start, transactions, categories, recurring);
    }
}
