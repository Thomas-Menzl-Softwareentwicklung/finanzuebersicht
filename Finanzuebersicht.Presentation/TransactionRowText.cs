using Finanzuebersicht.Models;

namespace Finanzuebersicht.Presentation;

/// <summary>
/// Builds the secondary line of a transaction row: category · account · recurring marker.
/// </summary>
public static class TransactionRowText
{
    public const string Separator = " · ";

    /// <param name="recurringLabel">Localized marker for rows booked from a standing order.</param>
    /// <remarks>The account is only shown when more than one account exists, otherwise it is noise.</remarks>
    public static string BuildSubtitle(
        Transaction transaction,
        IReadOnlyDictionary<string, string>? categoryNames,
        IReadOnlyDictionary<string, string>? accountNames,
        string recurringLabel)
    {
        var parts = new List<string>(3);

        if (categoryNames is not null
            && !string.IsNullOrEmpty(transaction.KategorieId)
            && categoryNames.TryGetValue(transaction.KategorieId, out var category)
            && !string.IsNullOrWhiteSpace(category))
            parts.Add(category);

        if (accountNames is { Count: > 1 }
            && !string.IsNullOrEmpty(transaction.AccountId)
            && accountNames.TryGetValue(transaction.AccountId, out var account)
            && !string.IsNullOrWhiteSpace(account))
            parts.Add(account);

        if (!string.IsNullOrEmpty(transaction.DauerauftragId) && !string.IsNullOrWhiteSpace(recurringLabel))
            parts.Add(recurringLabel);

        return string.Join(Separator, parts);
    }
}
