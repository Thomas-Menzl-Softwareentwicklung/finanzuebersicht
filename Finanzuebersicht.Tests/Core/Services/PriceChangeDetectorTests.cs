using Finanzuebersicht.Core.Services;
using Finanzuebersicht.Models;
using Xunit;

namespace Finanzuebersicht.Tests.Core.Services;

public class PriceChangeDetectorTests
{
    private static readonly DateTime Today = new(2026, 12, 10);

    private static DateTime D(int y, int m, int d = 1) => new(y, m, d);

    private static RecurringTransaction Recurring(params PriceChange[] history) => new()
    {
        Id = "r-1",
        Titel = "Netflix",
        Betrag = 13.99m,
        Startdatum = D(2025, 1),
        PriceHistory = [.. history]
    };

    /// <summary>Monthly bookings on the 1st, starting at <paramref name="first"/>.</summary>
    private static List<Transaction> Monthly(DateTime first, params decimal[] amounts)
        => amounts.Select((a, i) => new Transaction
        {
            Id = $"t-{first.AddMonths(i):yyyyMMdd}",
            DauerauftragId = "r-1",
            Datum = first.AddMonths(i),
            Betrag = a
        }).ToList();

    private static decimal[] Repeat(decimal amount, int count) => Enumerable.Repeat(amount, count).ToArray();

    [Fact]
    public void Detect_Netflix_TwoNewBookings_AddsBaselineAndChange()
    {
        var bookings = Monthly(D(2026, 1), [.. Repeat(13.99m, 10), 15.99m, 15.99m]);

        var result = PriceChangeDetector.Detect(Recurring(), bookings, Today);

        Assert.Equal(2, result.NewEntries.Count);
        Assert.Equal((D(2025, 1), 13.99m), (result.NewEntries[0].ValidFrom, result.NewEntries[0].Amount));
        Assert.Equal((D(2026, 11), 15.99m), (result.NewEntries[1].ValidFrom, result.NewEntries[1].Amount));
        Assert.Equal(D(2026, 12), result.CheckedUntil);
        Assert.True(result.HasChanges);
    }

    [Fact]
    public void Detect_FluctuatingVariable_NoChange()
    {
        var result = PriceChangeDetector.Detect(Recurring(), Monthly(D(2026, 8), 68m, 72m, 70m, 75m), Today);

        Assert.Empty(result.NewEntries);
    }

    [Fact]
    public void Detect_SingleOutlier_NoChange()
    {
        var result = PriceChangeDetector.Detect(Recurring(), Monthly(D(2026, 9), 13.99m, 13.99m, 15.99m, 13.99m), Today);

        Assert.Empty(result.NewEntries);
    }

    [Fact]
    public void Detect_ProratedFirstBooking_NoChange()
    {
        var result = PriceChangeDetector.Detect(Recurring(), Monthly(D(2026, 10), 5.00m, 13.99m, 13.99m), Today);

        Assert.Empty(result.NewEntries);
        Assert.Equal(D(2026, 12), result.CheckedUntil);
    }

    [Fact]
    public void Detect_NoPair_NoChange()
    {
        var result = PriceChangeDetector.Detect(Recurring(), Monthly(D(2026, 10), 10m, 11m, 12m), Today);

        Assert.Empty(result.NewEntries);
    }

    [Fact]
    public void Detect_WithHistory_UsesLastEntryAsCurrentPrice()
    {
        var recurring = Recurring(
            new PriceChange { ValidFrom = D(2025, 1), Amount = 13.99m },
            new PriceChange { ValidFrom = D(2026, 3), Amount = 15.99m });
        recurring.PriceCheckedUntil = D(2026, 9);
        var bookings = Monthly(D(2026, 3), [.. Repeat(15.99m, 8), 17.99m, 17.99m]);

        var result = PriceChangeDetector.Detect(recurring, bookings, Today);

        var entry = Assert.Single(result.NewEntries);
        Assert.Equal((D(2026, 11), 17.99m), (entry.ValidFrom, entry.Amount));
    }

    [Fact]
    public void Detect_AfterDeletedEntry_WithWatermark_NoChange()
    {
        var recurring = Recurring();
        recurring.PriceCheckedUntil = D(2026, 12);
        var bookings = Monthly(D(2026, 1), [.. Repeat(13.99m, 10), 15.99m, 15.99m]);

        var result = PriceChangeDetector.Detect(recurring, bookings, Today);

        Assert.Empty(result.NewEntries);
        Assert.False(result.HasChanges);
    }

    [Fact]
    public void Detect_EmptyHistory_WatermarkSet_TakesStartingPriceFromBeforeWatermark()
    {
        var recurring = Recurring();
        recurring.PriceCheckedUntil = D(2026, 10, 31);
        var bookings = Monthly(D(2026, 7), 13.99m, 13.99m, 13.99m, 13.99m, 15.99m, 15.99m);

        var result = PriceChangeDetector.Detect(recurring, bookings, Today);

        Assert.Equal([13.99m, 15.99m], result.NewEntries.Select(e => e.Amount));
        Assert.Equal(D(2026, 11), result.NewEntries[^1].ValidFrom);
    }

    [Fact]
    public void Detect_PairAcrossWatermark_Detected()
    {
        var recurring = Recurring(new PriceChange { ValidFrom = D(2025, 1), Amount = 13.99m });
        recurring.PriceCheckedUntil = D(2026, 11);
        var bookings = Monthly(D(2026, 1), [.. Repeat(13.99m, 10), 15.99m, 15.99m]);

        var result = PriceChangeDetector.Detect(recurring, bookings, Today);

        var entry = Assert.Single(result.NewEntries);
        Assert.Equal((D(2026, 11), 15.99m), (entry.ValidFrom, entry.Amount));
    }

    [Fact]
    public void Detect_IgnoresOlderThan12MonthsAndFuture()
    {
        var bookings = Monthly(D(2025, 11), 9.99m, 9.99m);
        bookings.AddRange(Monthly(D(2026, 1), Repeat(13.99m, 10)));
        bookings.AddRange(Monthly(D(2027, 1), 20m, 20m));

        var result = PriceChangeDetector.Detect(Recurring(), bookings, Today);

        Assert.Empty(result.NewEntries);
        Assert.Equal(D(2026, 10), result.CheckedUntil);
    }

    [Fact]
    public void Detect_DuplicateEntry_NotAddedTwice()
    {
        var recurring = Recurring(
            new PriceChange { ValidFrom = D(2025, 1), Amount = 13.99m },
            new PriceChange { ValidFrom = D(2026, 11), Amount = 15.99m });
        var bookings = Monthly(D(2026, 1), [.. Repeat(13.99m, 10), 15.99m, 15.99m]);

        var result = PriceChangeDetector.Detect(recurring, bookings, Today);

        Assert.Empty(result.NewEntries);
    }

    [Fact]
    public void Detect_FormEntry_IgnoresBookingsBeforeIt()
    {
        // Amount changed in the form today, detection never ran: older bookings at the old price
        // must not be read as a change back.
        var recurring = Recurring(
            new PriceChange { ValidFrom = D(2025, 1), Amount = 13.99m },
            new PriceChange { ValidFrom = Today, Amount = 15.99m });
        var bookings = Monthly(D(2026, 1), Repeat(13.99m, 12));

        var result = PriceChangeDetector.Detect(recurring, bookings, Today);

        Assert.Empty(result.NewEntries);
    }

    [Fact]
    public void Detect_NegativeAmounts_UsesAbsolute()
    {
        var bookings = Monthly(D(2026, 1), [.. Repeat(-13.99m, 10), -15.99m, -15.99m]);

        var result = PriceChangeDetector.Detect(Recurring(), bookings, Today);

        Assert.Equal(15.99m, result.NewEntries[^1].Amount);
        Assert.Equal(13.99m, result.NewEntries[0].Amount);
    }

    [Fact]
    public void Detect_IgnoresOtherRecurrings()
    {
        var bookings = Monthly(D(2026, 1), [.. Repeat(13.99m, 10), 15.99m, 15.99m]);
        bookings.ForEach(b => b.DauerauftragId = "other");

        var result = PriceChangeDetector.Detect(Recurring(), bookings, Today);

        Assert.Empty(result.NewEntries);
        Assert.False(result.HasChanges);
    }

    [Fact]
    public void Detect_NoBookings_NothingToDo()
    {
        var result = PriceChangeDetector.Detect(Recurring(), [], Today);

        Assert.Empty(result.NewEntries);
        Assert.Null(result.CheckedUntil);
        Assert.False(result.HasChanges);
    }
}
