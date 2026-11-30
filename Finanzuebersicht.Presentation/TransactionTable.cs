using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using Finanzuebersicht.Models;

namespace Finanzuebersicht.Presentation;

/// <summary>Sortable columns of the desktop transactions table.</summary>
public enum TransactionSortColumn
{
    Datum,
    Titel,
    Kategorie,
    Konto,
    Betrag
}

/// <summary>One row of the desktop transactions table (Mac). Texts are precomputed so the row template stays flat.</summary>
public partial class TransactionTableRow(
    Transaction transaction,
    string dateText,
    string categoryName,
    string accountName,
    string amountText) : ObservableObject
{
    public Transaction Transaction { get; } = transaction;
    public string DateText { get; } = dateText;
    public string Titel => Transaction.Titel;
    public string CategoryName { get; } = categoryName;
    public string AccountName { get; } = accountName;
    public string AmountText { get; } = amountText;

    /// <summary>Income positive, expenses negative. Used for sorting by amount.</summary>
    public decimal SignedAmount => TransactionTable.SignedAmount(Transaction);

    [ObservableProperty]
    private bool isSelected;
}

/// <summary>Builds and sorts the rows of the desktop transactions table.</summary>
public static class TransactionTable
{
    public const string AscendingIndicator = "▲";
    public const string DescendingIndicator = "▼";

    public static decimal SignedAmount(Transaction t) =>
        t.Typ == TransactionType.Einnahme ? Math.Abs(t.Betrag) : -Math.Abs(t.Betrag);

    /// <summary>"+4.132,60 €" / "-58,19 €", same sign rule as the list rows.</summary>
    public static string FormatAmount(Transaction t, CultureInfo currencyCulture)
    {
        var sign = t.Typ == TransactionType.Einnahme ? "+" : "-";
        return $"{sign}{Math.Abs(t.Betrag).ToString("C", currencyCulture)}";
    }

    public static List<TransactionTableRow> BuildRows(
        IEnumerable<Transaction> transactions,
        IReadOnlyDictionary<string, string>? categoryNames,
        IReadOnlyDictionary<string, string>? accountNames,
        CultureInfo culture,
        CultureInfo currencyCulture)
    {
        return transactions
            .Select(t => new TransactionTableRow(
                t,
                t.Datum.ToString("d", culture),
                Lookup(categoryNames, t.KategorieId),
                Lookup(accountNames, t.AccountId),
                FormatAmount(t, currencyCulture)))
            .ToList();
    }

    /// <summary>
    /// Sorts by <paramref name="column"/>. Ties fall back to newest date first, then title,
    /// so the order stays stable when many rows share a category or account.
    /// </summary>
    public static List<TransactionTableRow> Sort(
        IEnumerable<TransactionTableRow> rows,
        TransactionSortColumn column,
        bool ascending,
        CultureInfo culture)
    {
        var comparer = StringComparer.Create(culture, ignoreCase: true);
        IOrderedEnumerable<TransactionTableRow> ordered = column switch
        {
            TransactionSortColumn.Titel => Order(rows, r => r.Titel, ascending, comparer),
            TransactionSortColumn.Kategorie => Order(rows, r => r.CategoryName, ascending, comparer),
            TransactionSortColumn.Konto => Order(rows, r => r.AccountName, ascending, comparer),
            TransactionSortColumn.Betrag => ascending
                ? rows.OrderBy(r => r.SignedAmount)
                : rows.OrderByDescending(r => r.SignedAmount),
            _ => ascending
                ? rows.OrderBy(r => r.Transaction.Datum)
                : rows.OrderByDescending(r => r.Transaction.Datum),
        };

        if (column != TransactionSortColumn.Datum)
            ordered = ordered.ThenByDescending(r => r.Transaction.Datum);

        return ordered.ThenBy(r => r.Titel, comparer).ToList();
    }

    /// <summary>
    /// A new column starts newest first for the date, largest expense first for the amount
    /// (ascending signed value) and A to Z for text columns.
    /// </summary>
    public static bool DefaultAscending(TransactionSortColumn column) =>
        column != TransactionSortColumn.Datum;

    public static string Indicator(TransactionSortColumn column, TransactionSortColumn active, bool ascending) =>
        column != active ? string.Empty : ascending ? AscendingIndicator : DescendingIndicator;

    private static IOrderedEnumerable<TransactionTableRow> Order(
        IEnumerable<TransactionTableRow> rows,
        Func<TransactionTableRow, string> key,
        bool ascending,
        IComparer<string> comparer) =>
        ascending ? rows.OrderBy(key, comparer) : rows.OrderByDescending(key, comparer);

    private static string Lookup(IReadOnlyDictionary<string, string>? map, string? id) =>
        id != null && map != null && map.TryGetValue(id, out var name) ? name : string.Empty;
}
