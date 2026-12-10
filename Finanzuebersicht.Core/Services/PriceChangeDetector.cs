using Finanzuebersicht.Models;

namespace Finanzuebersicht.Core.Services;

/// <summary>Result of <see cref="PriceChangeDetector.Detect"/>.</summary>
/// <param name="NewEntries">Entries to add to the price history, oldest first.</param>
/// <param name="CheckedUntil">New value for <see cref="RecurringTransaction.PriceCheckedUntil"/>.</param>
/// <param name="HasChanges">True when the standing order needs saving.</param>
public sealed record PriceDetectionResult(IReadOnlyList<PriceChange> NewEntries, DateTime? CheckedUntil, bool HasChanges);

/// <summary>
/// Erkennt Preisänderungen eines Dauerauftrags aus seinen Buchungen (1.29): zweimal hintereinander derselbe
/// neue Betrag. Ohne Verlauf gilt das erste Paar gleicher Buchungen als Ausgangspreis, damit eine anteilige
/// erste Abbuchung oder ein Ausreißer nie als Preiserhöhung zählt. Rein, ändert den Dauerauftrag nicht.
/// </summary>
public static class PriceChangeDetector
{
    public const int LookbackMonths = 12;

    public static PriceDetectionResult Detect(RecurringTransaction recurring, IEnumerable<Transaction> bookings, DateTime today)
    {
        ArgumentNullException.ThrowIfNull(recurring);
        today = today.Date;
        var cutoff = today.AddMonths(-LookbackMonths);
        var history = recurring.PriceHistory.OrderBy(p => p.ValidFrom).ToList();
        var watermark = recurring.PriceCheckedUntil?.Date;

        var linked = bookings
            .Where(b => b.DauerauftragId == recurring.Id && b.Datum.Date <= today && b.Datum.Date >= cutoff)
            .OrderBy(b => b.Datum)
            .ThenBy(b => b.Id, StringComparer.Ordinal)
            .ToList();

        // Bookings before the newest history entry were made at an older price; they say nothing new.
        if (history.Count > 0)
        {
            var lastFrom = history[^1].ValidFrom.Date;
            linked = linked.Where(b => b.Datum.Date >= lastFrom).ToList();
        }

        var considered = linked;
        if (watermark is { } wm)
        {
            var predecessor = linked.LastOrDefault(b => b.Datum.Date <= wm);
            considered = linked.Where(b => b.Datum.Date > wm).ToList();
            if (predecessor != null && considered.Count > 0)
                considered.Insert(0, predecessor);
        }

        var lastDate = considered.Count > 0 ? considered[^1].Datum.Date : (DateTime?)null;
        var checkedUntil = lastDate is { } d && (watermark is null || d > watermark) ? d : watermark;

        var newEntries = new List<PriceChange>();
        decimal? price = history.Count > 0
            ? Normalize(history[^1].Amount)
            : watermark is { } w ? LastPairAmount(linked.Where(b => b.Datum.Date <= w).ToList()) : null;
        for (var i = 0; i + 1 < considered.Count; i++)
        {
            var amount = Normalize(considered[i].Betrag);
            if (amount != Normalize(considered[i + 1].Betrag))
                continue;

            if (price is null)
            {
                price = amount; // first pair = starting price
                continue;
            }

            if (amount == price.Value)
                continue;

            if (history.Count == 0 && newEntries.Count == 0)
                AddIfNew(newEntries, history, recurring.Startdatum.Date, price.Value);
            AddIfNew(newEntries, history, considered[i].Datum.Date, amount);
            price = amount;
        }

        var hasChanges = newEntries.Count > 0 || checkedUntil != recurring.PriceCheckedUntil?.Date;
        return new PriceDetectionResult(newEntries, checkedUntil, hasChanges);
    }

    /// <summary>Amount of the last two consecutive equal bookings, or null.</summary>
    private static decimal? LastPairAmount(List<Transaction> ordered)
    {
        for (var i = ordered.Count - 1; i > 0; i--)
        {
            var amount = Normalize(ordered[i].Betrag);
            if (amount == Normalize(ordered[i - 1].Betrag))
                return amount;
        }
        return null;
    }

    private static decimal Normalize(decimal amount) => Math.Round(Math.Abs(amount), 2, MidpointRounding.AwayFromZero);

    private static void AddIfNew(List<PriceChange> target, List<PriceChange> history, DateTime validFrom, decimal amount)
    {
        bool Same(PriceChange p) => p.ValidFrom.Date == validFrom && Normalize(p.Amount) == amount;
        if (history.Any(Same) || target.Any(Same))
            return;
        target.Add(new PriceChange { ValidFrom = validFrom, Amount = amount });
    }
}
