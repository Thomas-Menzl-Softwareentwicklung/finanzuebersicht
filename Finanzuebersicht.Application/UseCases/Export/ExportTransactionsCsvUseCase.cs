using System.Globalization;
using System.Text;
using Finanzuebersicht.Application.Results;
using Finanzuebersicht.Core.Services;
using Finanzuebersicht.Models;

namespace Finanzuebersicht.Application.UseCases.Export;

/// <summary>Filter for the transaction export (#64). <see cref="AccountId"/> / <see cref="KategorieId"/> null = all.</summary>
public sealed record TransactionExportFilter(DateTime From, DateTime To, string? AccountId = null, string? KategorieId = null);

/// <summary>Column titles and type words in the app language; the caller fills them from the resources.</summary>
public sealed record TransactionExportTexts(
    string Datum,
    string Titel,
    string Betrag,
    string Typ,
    string Kategorie,
    string Konto,
    string Verwendungszweck,
    string Einnahme,
    string Ausgabe,
    string SummeProKategorie,
    string Summe);

public sealed record TransactionExportResult(Stream Csv, int Count);

/// <summary>
/// Filtered CSV export for tax purposes (#64, Pro): period, account and category, transfers left out.
/// Separator and decimal mark follow the culture so Excel and Numbers open the file directly
/// (de/fr/es: ";" and ",", en: "," and ".").
/// </summary>
public class ExportTransactionsCsvUseCase(
    ITransactionRepository transactionRepository,
    ICategoryRepository categoryRepository,
    IAccountRepository accountRepository)
{
    /// <summary>Accounts (archived ones too, a tax year may include them) and categories, sorted by name, for the filter pickers.</summary>
    public async Task<(IReadOnlyList<Account> Accounts, IReadOnlyList<Category> Categories)> LoadOptionsAsync()
    {
        var accounts = await accountRepository.GetAccountsAsync().ConfigureAwait(false);
        var categories = await categoryRepository.GetCategoriesAsync().ConfigureAwait(false);
        return (
            accounts.OrderBy(a => a.IsArchived).ThenBy(a => a.Name, StringComparer.CurrentCulture).ToList(),
            categories.OrderBy(c => c.Name, StringComparer.CurrentCulture).ToList());
    }

    public async Task<UseCaseResult<TransactionExportResult>> ExecuteAsync(
        TransactionExportFilter filter,
        TransactionExportTexts texts,
        CultureInfo culture,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        try
        {
            var from = filter.From.Date;
            var to = filter.To.Date.AddDays(1).AddTicks(-1);
            if (to < from)
                (from, to) = (filter.To.Date, filter.From.Date.AddDays(1).AddTicks(-1));

            var transactions = (await transactionRepository.GetTransactionsAsync(from, to).ConfigureAwait(false))
                .Where(t => !t.IsTransfer)
                .Where(t => filter.AccountId is null || t.AccountId == filter.AccountId)
                .Where(t => filter.KategorieId is null || t.KategorieId == filter.KategorieId)
                .OrderBy(t => t.Datum)
                .ThenBy(t => t.Titel, StringComparer.CurrentCulture)
                .ToList();
            cancellationToken.ThrowIfCancellationRequested();

            var categories = (await categoryRepository.GetCategoriesAsync().ConfigureAwait(false))
                .ToDictionary(c => c.Id, c => c.Name);
            var accounts = (await accountRepository.GetAccountsAsync().ConfigureAwait(false))
                .ToDictionary(a => a.Id, a => a.Name);

            var csv = BuildCsv(transactions, categories, accounts, texts, culture);
            var stream = new MemoryStream(new UTF8Encoding(encoderShouldEmitUTF8Identifier: true).GetPreamble()
                .Concat(Encoding.UTF8.GetBytes(csv)).ToArray());
            return UseCaseResult.Ok(new TransactionExportResult(stream, transactions.Count));
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception)
        {
            return UseCaseResult.Fail<TransactionExportResult>(UseCaseErrorCode.BackupExportFailed);
        }
    }

    /// <summary>Separator for the culture: ";" where "," is the decimal mark, else ",".</summary>
    public static string Separator(CultureInfo culture)
        => culture.NumberFormat.NumberDecimalSeparator == "," ? ";" : ",";

    internal static string BuildCsv(
        IReadOnlyList<Transaction> transactions,
        IReadOnlyDictionary<string, string> categories,
        IReadOnlyDictionary<string, string> accounts,
        TransactionExportTexts texts,
        CultureInfo culture)
    {
        var sep = Separator(culture);
        var sb = new StringBuilder();
        void Row(params string[] cells) => sb.Append(string.Join(sep, cells.Select(c => Escape(c, sep)))).Append("\r\n");
        string Amount(decimal value) => value.ToString("0.00", culture);
        string CategoryName(string id) => categories.TryGetValue(id, out var name) ? name : string.Empty;

        Row(texts.Datum, texts.Titel, texts.Betrag, texts.Typ, texts.Kategorie, texts.Konto, texts.Verwendungszweck);
        foreach (var t in transactions)
        {
            // Signed amount: expenses negative, so a spreadsheet sum gives the balance.
            var signed = t.Typ == TransactionType.Ausgabe ? -Math.Abs(t.Betrag) : Math.Abs(t.Betrag);
            Row(
                t.Datum.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                t.Titel,
                Amount(signed),
                t.Typ == TransactionType.Ausgabe ? texts.Ausgabe : texts.Einnahme,
                CategoryName(t.KategorieId),
                t.AccountId is { } accountId && accounts.TryGetValue(accountId, out var account) ? account : string.Empty,
                t.Verwendungszweck ?? string.Empty);
        }

        if (transactions.Count == 0)
            return sb.ToString();

        sb.Append("\r\n");
        Row(texts.SummeProKategorie, texts.Betrag);
        foreach (var group in transactions
                     .GroupBy(t => CategoryName(t.KategorieId))
                     .OrderBy(g => g.Key, StringComparer.CurrentCulture))
        {
            var sum = group.Sum(t => t.Typ == TransactionType.Ausgabe ? -Math.Abs(t.Betrag) : Math.Abs(t.Betrag));
            Row(group.Key, Amount(sum));
        }
        Row(texts.Summe, Amount(transactions.Sum(t => t.Typ == TransactionType.Ausgabe ? -Math.Abs(t.Betrag) : Math.Abs(t.Betrag))));
        return sb.ToString();
    }

    private static string Escape(string value, string sep)
    {
        value ??= string.Empty;
        // Formula injection: a cell starting with = + - @ would run as a formula in Excel.
        if (value.Length > 0 && "=+@".Contains(value[0]))
            value = "'" + value;
        var needsQuotes = value.Contains(sep) || value.Contains('"') || value.Contains('\n') || value.Contains('\r');
        return needsQuotes ? "\"" + value.Replace("\"", "\"\"") + "\"" : value;
    }
}
