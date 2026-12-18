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

    /// <summary>
    /// Lookback for one standing order: 12 months, or four bookings for long intervals so that a yearly or
    /// half-yearly order still has an old and a new pair.
    /// </summary>
    public static int LookbackMonthsFor(RecurringTransaction recurring)
    {
        var factor = Math.Max(1, recurring.IntervalFactor);
        var intervalMonths = recurring.Interval switch
        {
            RecurrenceInterval.Monthly => factor,
            RecurrenceInterval.Quarterly => 3 * factor,
            RecurrenceInterval.Yearly => 12 * factor,
            _ => 0
        };
        return Math.Clamp(4 * intervalMonths, LookbackMonths, MaxLookbackMonths);
    }

    /// <summary>Upper bound for <see cref="LookbackMonthsFor"/>.</summary>
    public const int MaxLookbackMonths = 60;

    public static PriceDetectionResult Detect(RecurringTransaction recurring, IEnumerable<Transaction> bookings, DateTime today)
    {
        ArgumentNullException.ThrowIfNull(recurring);
        today = today.Date;
        var cutoff = today.AddMonths(-LookbackMonthsFor(recurring));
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
        // With a watermark, the price the bookings already showed wins over the history: an entry the user
        // deleted must not come back with the next booking at the same amount.
        decimal? price = watermark is { } w ? LastPairAmount(linked.Where(b => b.Datum.Date <= w).ToList()) : null;
        price ??= history.Count > 0 ? Normalize(history[^1].Amount) : null;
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
