using Finanzuebersicht.Core.Services;
using Finanzuebersicht.Models;
using Xunit;

namespace Finanzuebersicht.Tests.Core.Services;

public class FixedCostHintCalculatorTests
{
    private static readonly DateTime Today = new(2026, 12, 10);

    private static RecurringTransaction Monthly(string title, decimal amount = 15.99m) => new()
    {
        Id = title,
        Titel = title,
        Betrag = amount,
        Typ = TransactionType.Ausgabe,
        Startdatum = new DateTime(2025, 1, 5),
        Interval = RecurrenceInterval.Monthly
    };

    private static RecurringTransaction WithIncrease(string title, DateTime since, decimal oldAmount = 13.99m, decimal newAmount = 15.99m)
    {
        var r = Monthly(title, newAmount);
        r.PriceHistory =
        [
            new PriceChange { ValidFrom = new DateTime(2025, 1, 5), Amount = oldAmount },
            new PriceChange { ValidFrom = since, Amount = newAmount }
        ];
        return r;
    }

    private static RecurringTransaction WithDeadline(string title, DateTime lastCancellationDay, int reminderDays = 14)
    {
        var r = Monthly(title, 39.90m);
        // 1 month notice: term end = last day + 1 month.
        r.Contract = new ContractTerms
        {
            MinimumTermEnd = lastCancellationDay.AddMonths(1),
            NoticePeriod = 1,
            NoticePeriodUnit = NoticePeriodUnit.Months,
            RenewalMonths = 12,
            CancellationReminderDays = reminderDays
        };
        return r;
    }

    private static RecurringTransaction Yearly(string title, DateTime nextDue, decimal amount = 78m)
    {
        var r = Monthly(title, amount);
        r.Interval = RecurrenceInterval.Yearly;
        r.Startdatum = nextDue.AddYears(-1);
        r.LetzteAusfuehrung = nextDue.AddYears(-1);
        return r;
    }

    [Fact]
    public void Increase_Within90Days_Hint()
    {
        var hint = Assert.Single(FixedCostHintCalculator.Build([WithIncrease("Netflix", new DateTime(2026, 9, 11))], Today));

        Assert.Equal(FixedCostHintKind.PriceIncrease, hint.Kind);
        Assert.Equal(13.99m, hint.Increase!.OldAmount);
        Assert.Equal(15.99m, hint.Increase.NewAmount);
        Assert.Equal(new DateTime(2026, 9, 11), hint.Date);
    }

    [Fact]
    public void Increase_91DaysAgo_NoHint()
    {
        Assert.Empty(FixedCostHintCalculator.Build([WithIncrease("Netflix", new DateTime(2026, 9, 10))], Today));
    }

    [Fact]
    public void Increase_InFuture_NoHint()
    {
        Assert.Empty(FixedCostHintCalculator.Build([WithIncrease("Netflix", new DateTime(2026, 12, 11))], Today));
    }

    [Fact]
    public void Decrease_NoHint()
    {
        Assert.Empty(FixedCostHintCalculator.Build([WithIncrease("Netflix", new DateTime(2026, 11, 1), 15.99m, 13.99m)], Today));
        Assert.Null(FixedCostHintCalculator.GetRecentIncrease(WithIncrease("Netflix", new DateTime(2026, 11, 1), 15.99m, 13.99m), Today));
    }

    [Fact]
    public void Increase_YearlyExtra_Monthly()
    {
        var increase = FixedCostHintCalculator.GetRecentIncrease(WithIncrease("Netflix", new DateTime(2026, 11, 1)), Today);

        Assert.Equal(24.00m, increase!.YearlyExtra);
    }

    [Fact]
    public void Deadline_Within30Days_Hint_WithFutureReminder()
    {
        var hint = Assert.Single(FixedCostHintCalculator.Build([WithDeadline("Fitnessstudio", new DateTime(2026, 12, 31))], Today));

        Assert.Equal(FixedCostHintKind.CancellationDeadline, hint.Kind);
        Assert.Equal(new DateTime(2026, 12, 31), hint.Date);
        Assert.Equal(21, hint.DaysUntil);
        Assert.Equal(new DateTime(2026, 12, 17), hint.ReminderDate);
    }

    [Fact]
    public void Deadline_31Days_NoHint()
    {
        Assert.Empty(FixedCostHintCalculator.Build([WithDeadline("Fitnessstudio", new DateTime(2027, 1, 10))], Today));
    }

    [Fact]
    public void Deadline_ReminderInPast_ReminderNull()
    {
        var hint = Assert.Single(FixedCostHintCalculator.Build([WithDeadline("Fitnessstudio", new DateTime(2026, 12, 20))], Today));

        Assert.Null(hint.ReminderDate);
    }

    [Fact]
    public void Yearly_DueIn30Days_Hint()
    {
        var hint = Assert.Single(FixedCostHintCalculator.Build([Yearly("Haftpflicht", new DateTime(2027, 1, 9))], Today));

        Assert.Equal(FixedCostHintKind.YearlyPayment, hint.Kind);
        Assert.Equal(30, hint.DaysUntil);
        Assert.Equal(78m, hint.Amount);
        Assert.Equal(new DateTime(2027, 1, 9), hint.Date);
    }

    [Fact]
    public void Yearly_DueIn31Days_NoHint()
    {
        Assert.Empty(FixedCostHintCalculator.Build([Yearly("Haftpflicht", new DateTime(2027, 1, 10))], Today));
    }

    [Fact]
    public void Yearly_DueToday_DaysUntil0()
    {
        var hint = Assert.Single(FixedCostHintCalculator.Build([Yearly("Haftpflicht", Today)], Today));

        Assert.Equal(0, hint.DaysUntil);
    }

    [Fact]
    public void Monthly_NoYearlyHint()
    {
        Assert.Empty(FixedCostHintCalculator.Build([Monthly("Netflix")], Today));
    }

    [Fact]
    public void Order_DeadlinesThenYearlyThenIncreasesNewestFirst_Max5()
    {
        var items = new[]
        {
            WithIncrease("Inc-old", new DateTime(2026, 10, 1)),
            WithIncrease("Inc-new", new DateTime(2026, 12, 1)),
            Yearly("Year-late", new DateTime(2027, 1, 5)),
            WithDeadline("Dead-late", new DateTime(2026, 12, 30)),
            Yearly("Year-early", new DateTime(2026, 12, 20)),
            WithDeadline("Dead-early", new DateTime(2026, 12, 15)),
        };

        var hints = FixedCostHintCalculator.Build(items, Today);

        Assert.Equal(
            ["Dead-early", "Dead-late", "Year-early", "Year-late", "Inc-new"],
            hints.Select(h => h.Recurring.Titel));
    }

    [Fact]
    public void Hints_InvalidContract_IgnoredWithoutException()
    {
        var r = Monthly("Kaputt");
        r.Contract = new ContractTerms { MinimumTermEnd = default, NoticePeriod = 3, NoticePeriodUnit = NoticePeriodUnit.Months, RenewalMonths = 12 };

        Assert.Empty(FixedCostHintCalculator.Build([r, Monthly("Ok")], Today));
        Assert.False(ContractDeadlineCalculator.IsPlausible(r.Contract));
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    public void Deadline_PaymentsEndByTermEnd_AlreadyCancelled_NoHint(int daysAfterTermEnd, bool expected)
    {
        var r = WithDeadline("Fitness", new DateTime(2026, 12, 31));
        r.Enddatum = r.Contract!.MinimumTermEnd.AddDays(daysAfterTermEnd);

        Assert.Equal(expected, FixedCostHintCalculator.Build([r], Today).Any(h => h.Kind == FixedCostHintKind.CancellationDeadline));
    }

    [Theory]
    [InlineData(19, false)]
    [InlineData(20, true)]
    public void Yearly_NextPaymentAfterEndDate_NoHint(int endDay, bool expected)
    {
        var r = Yearly("Kfz", new DateTime(2026, 12, 20));
        r.Enddatum = new DateTime(2026, 12, endDay);

        Assert.Equal(expected, FixedCostHintCalculator.Build([r], Today).Any(h => h.Kind == FixedCostHintKind.YearlyPayment));
    }
}
