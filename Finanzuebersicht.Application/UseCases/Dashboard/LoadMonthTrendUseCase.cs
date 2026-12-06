using Finanzuebersicht.Models;

namespace Finanzuebersicht.Application.UseCases.Dashboard;

/// <summary>
/// Lädt Einnahmen und Ausgaben der letzten sechs Monate bis einschließlich des gewählten Monats
/// (gebuchte Transaktionen, ohne Umbuchungen) und berechnet daraus die Dashboard-Kennzahlen.
/// </summary>
public class LoadMonthTrendUseCase(ITransactionRepository transactionRepository)
{
    public const int MonthCount = 6;

    private readonly ITransactionRepository _transactionRepository = transactionRepository;

    public async Task<MonthTrendData> ExecuteAsync(DateTime selectedMonth, string? accountId = null, CancellationToken cancellationToken = default)
    {
        var lastMonth = new DateTime(selectedMonth.Year, selectedMonth.Month, 1);
        var firstMonth = lastMonth.AddMonths(-(MonthCount - 1));
        var to = lastMonth.AddMonths(1).AddSeconds(-1);

        var transactions = await _transactionRepository.GetTransactionsAsync(firstMonth, to);
        var relevant = transactions
            .Where(t => !t.IsTransfer)
            .Where(t => string.IsNullOrWhiteSpace(accountId) || t.AccountId == accountId)
            .ToList();

        var months = Enumerable.Range(0, MonthCount)
            .Select(i =>
            {
                var month = firstMonth.AddMonths(i);
                var items = relevant.Where(t => t.Datum.Year == month.Year && t.Datum.Month == month.Month).ToList();
                return new MonthIncomeExpense
                {
                    Year = month.Year,
                    Month = month.Month,
                    Einnahmen = items.Where(t => t.Typ == TransactionType.Einnahme).Sum(t => Math.Abs(t.Betrag)),
                    Ausgaben = items.Where(t => t.Typ == TransactionType.Ausgabe).Sum(t => Math.Abs(t.Betrag))
                };
            })
            .ToList();

        return MonthTrendCalculator.Calculate(months);
    }
}
