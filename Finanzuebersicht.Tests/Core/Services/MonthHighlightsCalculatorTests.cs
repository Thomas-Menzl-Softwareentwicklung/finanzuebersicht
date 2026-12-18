using Finanzuebersicht.Core.Services;
using Finanzuebersicht.Models;

namespace Finanzuebersicht.Tests.Core.Services;

public class MonthHighlightsCalculatorTests
{
    private static readonly DateTime November = new(2026, 11, 1);

    private static readonly List<Category> Categories =
    [
        new() { Id = "haus", Name = "Haushalt", Icon = "🏠" },
        new() { Id = "rest", Name = "Restaurants", Icon = "🍽" },
        new() { Id = "auto", Name = "Auto", Icon = "🚗" },
        new() { Id = "kino", Name = "Kino", Icon = "🎬" },
        new() { Id = "reise", Name = "Reisen", Icon = "✈️" }
    ];

    private static Transaction Expense(decimal amount, DateTime date, string category = "haus", string title = "x") => new()
    {
        Betrag = amount, Datum = date, KategorieId = category, Titel = title, Typ = TransactionType.Ausgabe
    };

    private static MonthHighlights Calc(IEnumerable<Transaction> transactions, IEnumerable<RecurringTransaction>? recurring = null)
        => MonthHighlightsCalculator.Calculate(November, transactions.ToList(), Categories, (recurring ?? []).ToList());

    private static RecurringTransaction Order(string id, params (DateTime From, decimal Amount)[] history) => new()
    {
        Id = id, Titel = id, Betrag = history[^1].Amount, Typ = TransactionType.Ausgabe,
        Interval = RecurrenceInterval.Monthly, Startdatum = new DateTime(2025, 1, 3),
        PriceHistory = history.Select(h => new PriceChange { ValidFrom = h.From, Amount = h.Amount }).ToList()
    };

    // ---------- Largest expense ----------

    [Fact]
    public void LargestExpense_IgnoresTransfersIncomeAndRecurring()
    {
        var result = Calc(
        [
            Expense(649m, new DateTime(2026, 11, 14), title: "Waschmaschine"),
            new Transaction { Betrag = 900m, Datum = new DateTime(2026, 11, 1), Typ = TransactionType.Ausgabe, DauerauftragId = "miete", Titel = "Miete" },
            new Transaction { Betrag = 1000m, Datum = new DateTime(2026, 11, 2), Typ = TransactionType.Ausgabe, IsTransfer = true, Titel = "Umbuchung" },
            new Transaction { Betrag = 2000m, Datum = new DateTime(2026, 11, 3), Typ = TransactionType.Einnahme, Titel = "Gehalt" },
            Expense(5000m, new DateTime(2026, 10, 20), title: "Vormonat")
        ]);

        Assert.Equal(new LargestExpenseHighlight("Waschmaschine", 649m, new DateTime(2026, 11, 14), "Haushalt", "🏠"), result.LargestExpense);
    }

    [Fact]
    public void LargestExpense_Tie_PrefersEarlierThenTitle()
    {
        var result = Calc(
        [
            Expense(100m, new DateTime(2026, 11, 10), title: "B"),
            Expense(100m, new DateTime(2026, 11, 5), title: "C"),
            Expense(100m, new DateTime(2026, 11, 5), title: "A")
        ]);

        Assert.Equal("A", result.LargestExpense!.Title);
    }

    [Fact]
    public void LargestExpense_OnlyRecurringBookings_IsNull()
        => Assert.Null(Calc([new Transaction { Betrag = 900m, Datum = new DateTime(2026, 11, 1), Typ = TransactionType.Ausgabe, DauerauftragId = "m" }]).LargestExpense);

    [Fact]
    public void LargestExpense_EmptyTitle_UsesCategoryName()
        => Assert.Equal("Haushalt", Calc([Expense(10m, new DateTime(2026, 11, 3), title: "")]).LargestExpense!.Title);

    // ---------- Price increases ----------

    [Fact]
    public void PriceIncrease_InMonth_Listed()
    {
        var netflix = Order("Netflix", (new DateTime(2026, 5, 1), 13.99m), (new DateTime(2026, 11, 3), 15.99m));

        var increase = Assert.Single(Calc([], [netflix]).PriceIncreases);

        Assert.Equal(new PriceIncreaseHighlight("Netflix", "Netflix", 13.99m, 15.99m, new DateTime(2026, 11, 3), 24.00m), increase);
    }

    [Fact]
    public void PriceIncrease_OutsideMonth_NotListed()
        => Assert.Empty(Calc([], [Order("N", (new DateTime(2026, 5, 1), 13.99m), (new DateTime(2026, 10, 30), 15.99m))]).PriceIncreases);

    [Fact]
    public void PriceDecrease_NotListed()
        => Assert.Empty(Calc([], [Order("N", (new DateTime(2026, 5, 1), 15.99m), (new DateTime(2026, 11, 3), 13.99m))]).PriceIncreases);

    [Fact]
    public void PriceIncrease_SingleHistoryEntry_NotListed()
        => Assert.Empty(Calc([], [Order("N", (new DateTime(2026, 11, 3), 15.99m))]).PriceIncreases);

    [Fact]
    public void PriceIncrease_NoHistory_NotListed()
    {
        var legacy = Order("Alt", (new DateTime(2026, 1, 1), 10m));
        legacy.PriceHistory = [];

        Assert.Empty(Calc([], [legacy]).PriceIncreases);
    }

    [Fact]
    public void PriceIncrease_IncomeRecurring_NotListed()
    {
        var salary = Order("Gehalt", (new DateTime(2026, 1, 1), 3000m), (new DateTime(2026, 11, 1), 3200m));
        salary.Typ = TransactionType.Einnahme;

        Assert.Empty(Calc([], [salary]).PriceIncreases);
    }

    [Fact]
    public void PriceIncrease_TwoInMonth_FirstOldToLastNew()
    {
        var order = Order("Strom", (new DateTime(2026, 1, 1), 10m), (new DateTime(2026, 11, 5), 12m), (new DateTime(2026, 11, 20), 14m));

        var increase = Assert.Single(Calc([], [order]).PriceIncreases);

        Assert.Equal((10m, 14m, new DateTime(2026, 11, 5)), (increase.OldAmount, increase.NewAmount, increase.Since));
    }

    [Fact]
    public void PriceIncrease_InCreationMonth_ComparedWithEarlierEntry()
    {
        var order = Order("Neu", (new DateTime(2026, 11, 1), 13.99m), (new DateTime(2026, 11, 20), 15.99m));

        var increase = Assert.Single(Calc([], [order]).PriceIncreases);

        Assert.Equal((13.99m, 15.99m, new DateTime(2026, 11, 20)), (increase.OldAmount, increase.NewAmount, increase.Since));
    }

    [Fact]
    public void PriceIncrease_ImplausibleOrder_SkipsOnlyThatOrder()
    {
        // e.g. a corrupt amount from sync: the yearly extra overflows
        var broken = Order("Kaputt", (new DateTime(2026, 1, 1), 0m), (new DateTime(2026, 11, 5), decimal.MaxValue));
        var fine = Order("Netflix", (new DateTime(2026, 5, 1), 13.99m), (new DateTime(2026, 11, 3), 15.99m));

        var result = Calc([Expense(649m, new DateTime(2026, 11, 14), title: "Waschmaschine")], [broken, fine]);

        Assert.Equal(["Netflix"], result.PriceIncreases.Select(p => p.Title));
        Assert.NotNull(result.LargestExpense);
    }

    [Fact]
    public void PriceIncreases_SortedByYearlyExtra()
    {
        var small = Order("Klein", (new DateTime(2026, 1, 1), 10m), (new DateTime(2026, 11, 5), 11m));
        var big = Order("Groß", (new DateTime(2026, 1, 1), 10m), (new DateTime(2026, 11, 5), 20m));

        Assert.Equal(["Groß", "Klein"], Calc([], [small, big]).PriceIncreases.Select(p => p.Title));
    }

    // ---------- Category spikes ----------

    private static IEnumerable<Transaction> History(string category, params decimal[] perMonthOldestFirst)
    {
        // perMonthOldestFirst covers May..October 2026 (6 months) or fewer, ending in October.
        var first = November.AddMonths(-perMonthOldestFirst.Length);
        for (var i = 0; i < perMonthOldestFirst.Length; i++)
        {
            if (perMonthOldestFirst[i] > 0)
                yield return Expense(perMonthOldestFirst[i], first.AddMonths(i).AddDays(9), category);
        }
    }

    [Fact]
    public void Spike_AboveThresholds_Listed()
    {
        var result = Calc(History("rest", 120m, 130m, 140m).Append(Expense(310m, new DateTime(2026, 11, 12), "rest")));

        Assert.Equal(new CategorySpikeHighlight("rest", "Restaurants", "🍽", 310m, 130m, 180m), Assert.Single(result.CategorySpikes));
    }

    [Fact]
    public void Spike_FewerThanThreeHistoryMonths_NotListed()
        => Assert.Empty(Calc(History("rest", 100m, 100m).Append(Expense(500m, new DateTime(2026, 11, 12), "rest"))).CategorySpikes);

    [Fact]
    public void Spike_BelowFactor_NotListed()
        => Assert.Empty(Calc(History("rest", 200m, 200m, 200m).Append(Expense(290m, new DateTime(2026, 11, 12), "rest"))).CategorySpikes);

    [Fact]
    public void Spike_BelowMinExtra_NotListed()
        => Assert.Empty(Calc(History("rest", 40m, 40m, 40m).Append(Expense(80m, new DateTime(2026, 11, 12), "rest"))).CategorySpikes);

    [Fact]
    public void Spike_AverageOnlyOverMonthsWithExpenses()
    {
        var result = Calc(History("rest", 0m, 100m, 0m, 100m, 0m, 100m).Append(Expense(300m, new DateTime(2026, 11, 12), "rest")));

        Assert.Equal(100m, Assert.Single(result.CategorySpikes).Average);
    }

    [Fact]
    public void Spike_OlderThanSixMonths_Ignored()
    {
        // 100 € in each of the 3 months before the window: no history inside the 6 months.
        var old = new[] { 2, 3, 4 }.Select(m => Expense(100m, new DateTime(2026, m, 10), "rest"));

        Assert.Empty(Calc(old.Append(Expense(500m, new DateTime(2026, 11, 12), "rest"))).CategorySpikes);
    }

    [Fact]
    public void Spikes_MaxThree_SortedByExtra()
    {
        var tx = new List<Transaction>();
        var extras = new Dictionary<string, decimal> { ["haus"] = 100m, ["rest"] = 400m, ["auto"] = 200m, ["kino"] = 300m };
        foreach (var (category, extra) in extras)
        {
            tx.AddRange(History(category, 100m, 100m, 100m));
            tx.Add(Expense(100m + extra, new DateTime(2026, 11, 12), category));
        }

        Assert.Equal(["rest", "kino", "auto"], Calc(tx).CategorySpikes.Select(s => s.CategoryId));
    }

    [Fact]
    public void Spike_UnknownCategory_GroupedWithEmptyName()
    {
        var tx = History("weg", 50m, 50m, 50m).Concat(History("", 50m)).ToList();
        tx.Add(Expense(200m, new DateTime(2026, 11, 3), "weg"));

        var spike = Assert.Single(Calc(tx).CategorySpikes);

        Assert.Equal(("", ""), (spike.CategoryId, spike.CategoryName));
    }

    [Fact]
    public void NoData_IsEmpty()
        => Assert.True(Calc([]).IsEmpty);
}
