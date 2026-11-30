using Finanzuebersicht.Models;

namespace Finanzuebersicht.Application.UseCases.Transactions;

public class LoadTransactionsMonthUseCase(
    ITransactionRepository transactionRepository,
    ICategoryRepository categoryRepository,
    IAccountRepository accountRepository)
{
    private readonly ITransactionRepository _transactionRepository = transactionRepository;
    private readonly ICategoryRepository _categoryRepository = categoryRepository;
    private readonly IAccountRepository _accountRepository = accountRepository;

    public Task<TransactionsMonthData> ExecuteAsync(
        DateTime aktuellerMonat,
        string? accountId = null,
        CancellationToken cancellationToken = default)
        => ExecuteForAccountsAsync(aktuellerMonat, accountId == null ? null : [accountId], cancellationToken);

    /// <param name="accountIds">Only transactions of these accounts; null or empty = all accounts.</param>
    public async Task<TransactionsMonthData> ExecuteForAccountsAsync(
        DateTime aktuellerMonat,
        IReadOnlyCollection<string>? accountIds,
        CancellationToken cancellationToken = default)
    {
        var von = aktuellerMonat;
        var bis = aktuellerMonat.AddMonths(1).AddDays(-1);

        var vormonatVon = von.AddMonths(-1);

        // One read covering the previous month too, so the month comparison needs no second query.
        var alle = await _transactionRepository.GetTransactionsAsync(vormonatVon, bis);
        if (accountIds is { Count: > 0 })
            alle = alle.Where(t => t.AccountId != null && accountIds.Contains(t.AccountId)).ToList();

        var liste = alle.Where(t => t.Datum.Date >= von.Date && t.Datum.Date <= bis.Date).ToList();
        var vormonat = alle.Where(t => t.Datum.Date >= vormonatVon.Date && t.Datum.Date < von.Date);

        var gruppen = liste
            .GroupBy(t => t.Datum.Date)
            .OrderByDescending(g => g.Key)
            .Select(g => new TransactionGroup(g.Key, g.OrderByDescending(t => t.Datum)))
            .ToList();

        var categories = await _categoryRepository.GetCategoriesAsync();
        var iconMap = categories.ToDictionary(c => c.Id, c => c.Icon ?? "📁");
        var categoryNameMap = categories.ToDictionary(c => c.Id, c => c.Name);
        var colorMap = categories.ToDictionary(c => c.Id, c => string.IsNullOrWhiteSpace(c.Color) ? "#8E8E93" : c.Color);
        var accounts = await _accountRepository.GetAccountsAsync();
        var accountMap = accounts.ToDictionary(a => a.Id, a => a.Name);

        return new TransactionsMonthData
        {
            Gruppen = gruppen,
            IconMap = iconMap,
            CategoryNameMap = categoryNameMap,
            ColorMap = colorMap,
            AccountMap = accountMap,
            AusgabenMonat = SumExpenses(liste),
            AusgabenVormonat = SumExpenses(vormonat)
        };
    }

    /// <summary>Expenses only (no income, no transfers), as positive amount.</summary>
    private static decimal SumExpenses(IEnumerable<Transaction> transactions) => transactions
        .Where(t => !t.IsTransfer && t.Typ == TransactionType.Ausgabe)
        .Sum(t => Math.Abs(t.Betrag));
}

public class TransactionsMonthData
{
    public List<TransactionGroup> Gruppen { get; set; } = [];
    public Dictionary<string, string> IconMap { get; set; } = [];
    public Dictionary<string, string> CategoryNameMap { get; set; } = [];
    public Dictionary<string, string> ColorMap { get; set; } = [];
    public Dictionary<string, string> AccountMap { get; set; } = [];

    /// <summary>Expenses of the selected month (transfers excluded), positive.</summary>
    public decimal AusgabenMonat { get; set; }

    /// <summary>Expenses of the month before, same account filter.</summary>
    public decimal AusgabenVormonat { get; set; }
}