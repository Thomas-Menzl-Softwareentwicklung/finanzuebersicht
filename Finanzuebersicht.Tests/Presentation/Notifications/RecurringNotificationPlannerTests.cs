using System.Globalization;
using Finanzuebersicht.Models;
using Finanzuebersicht.Presentation.Services.Notifications;
using Finanzuebersicht.Resources.Strings;

namespace Finanzuebersicht.Tests.Presentation.Notifications;

public class RecurringNotificationPlannerTests
{
    private static readonly DateTime Morning = new(2026, 12, 10, 8, 0, 0);
    private static readonly RecurringNotificationOptions All = new(DueEnabled: true, ContractsEnabled: true, MaxCount: 59);
    private readonly RecurringNotificationPlanner _sut;

    public RecurringNotificationPlannerTests()
    {
        var loc = Substitute.For<ILocalizationService>();
        loc.GetString(Arg.Any<string>()).Returns(c => c.ArgAt<string>(0));
        loc.GetString(Arg.Any<string>(), Arg.Any<object[]>())
            .Returns(c => $"{c.ArgAt<string>(0)}:{string.Join(",", c.ArgAt<object[]>(1))}");
        _sut = new RecurringNotificationPlanner(loc);
    }

    private static RecurringTransaction Order(string title, DateTime due, bool variable = true, int reminderDays = 0) => new()
    {
        Id = title,
        Titel = title,
        IsVariableAmount = variable,
        Interval = RecurrenceInterval.Monthly,
        Startdatum = due.AddMonths(-2),
        LetzteAusfuehrung = due.AddMonths(-1),
        ReminderDaysBefore = reminderDays,
        Aktiv = true
    };

    private static RecurringTransaction WithContract(string title, DateTime termEnd, int reminderDays)
    {
        var order = Order(title, new DateTime(2026, 12, 28), variable: false);
        order.Contract = new ContractTerms
        {
            MinimumTermEnd = termEnd,
            NoticePeriod = 1,
            NoticePeriodUnit = NoticePeriodUnit.Months,
            CancellationReminderDays = reminderDays
        };
        return order;
    }

    [Fact]
    public void Due_BundlesVariableOrdersPerDay()
    {
        var day = new DateTime(2026, 12, 15);
        var result = _sut.Build([Order("Strom", day), Order("Kreditkarte", day), Order("Miete", day, variable: false)], Morning, All);

        var due = Assert.Single(result);
        Assert.Equal("recurring-due-2026-12-15", due.Id);
        Assert.Equal(ResourceKeys.Notif_RecurringDue_Title, due.Title);
        Assert.Equal("Kreditkarte, Strom", due.Body);
        Assert.Equal(LocalNotificationSchedule.Once(day.AddHours(9)), due.Schedule);
        Assert.Equal(RecurringNotificationPlanner.KindDue, due.Data[LocalNotification.KindKey]);
    }

    [Fact]
    public void Due_TodayAfterNine_Skipped()
        => Assert.Empty(_sut.Build([Order("Strom", Morning.Date)], Morning.Date.AddHours(10), All));

    [Fact]
    public void Due_TodayBeforeNine_Planned()
        => Assert.Equal("recurring-due-2026-12-10", Assert.Single(_sut.Build([Order("Strom", Morning.Date)], Morning, All)).Id);

    [Fact]
    public void Due_OutsideWindow_NotPlanned()
        => Assert.Empty(_sut.Build([Order("Strom", Morning.Date.AddDays(14))], Morning, All));

    [Fact]
    public void Due_FourOrMore_Truncated()
    {
        var day = new DateTime(2026, 12, 15);
        var result = _sut.Build([Order("A", day), Order("B", day), Order("C", day), Order("D", day)], Morning, All);

        Assert.Equal($"{ResourceKeys.Notif_ListMore}:A, B,2", Assert.Single(result).Body);
    }

    [Fact]
    public void Soon_UsesReminderDaysForAllOrders()
    {
        var result = _sut.Build([Order("Miete", new DateTime(2026, 12, 20), variable: false, reminderDays: 3)], Morning, All);

        var soon = Assert.Single(result);
        Assert.Equal("recurring-soon-2026-12-17", soon.Id);
        Assert.Equal(ResourceKeys.Notif_RecurringSoon_Title, soon.Title);
        Assert.Equal($"{ResourceKeys.Notif_SoonInDays}:Miete,3", soon.Body);
        Assert.Equal(RecurringNotificationPlanner.KindSoon, soon.Data[LocalNotification.KindKey]);
    }

    [Fact]
    public void Soon_OneDayBefore_SaysTomorrow()
    {
        var result = _sut.Build([Order("Miete", new DateTime(2026, 12, 20), variable: false, reminderDays: 1)], Morning, All);

        Assert.Equal($"{ResourceKeys.Notif_SoonTomorrow}:Miete", Assert.Single(result).Body);
    }

    [Fact]
    public void Soon_DueJustAfterWindow_StillRemindsInsideWindow()
    {
        // Due on day 16 (outside the 14-day window), reminder 5 days before = day 11 (inside).
        var result = _sut.Build([Order("Kfz", new DateTime(2026, 12, 26), variable: false, reminderDays: 5)], Morning, All);

        Assert.Equal("recurring-soon-2026-12-21", Assert.Single(result).Id);
    }

    [Fact]
    public void Soon_ReminderZero_NoSoon()
        => Assert.Empty(_sut.Build([Order("Miete", new DateTime(2026, 12, 20), variable: false)], Morning, All));

    [Fact]
    public void Contract_PlannedOnReminderDate()
    {
        // Term ends 28.02.2027, 1 month notice → last day 28.01.2027, reminder 14 days before → 14.01.2027.
        var gym = WithContract("Fitness", new DateTime(2027, 2, 28), reminderDays: 14);

        var result = _sut.Build([gym], Morning, All);

        var contract = Assert.Single(result);
        Assert.Equal("contract-Fitness", contract.Id);
        Assert.Equal($"{ResourceKeys.Notif_Contract_Title}:Fitness", contract.Title);
        Assert.Equal($"{ResourceKeys.Notif_Contract_Body}:{new DateTime(2027, 1, 28).ToString("d", CultureInfo.CurrentCulture)}", contract.Body);
        Assert.Equal(LocalNotificationSchedule.Once(new DateTime(2027, 1, 14, 9, 0, 0)), contract.Schedule);
        Assert.Equal(RecurringNotificationPlanner.KindContract, contract.Data[LocalNotification.KindKey]);
        Assert.Equal("Fitness", contract.Data[RecurringNotificationPlanner.DataRecurringId]);
    }

    [Fact]
    public void Contract_Disabled_NotPlanned()
        => Assert.Empty(_sut.Build([WithContract("Fitness", new DateTime(2027, 2, 28), 14)], Morning, All with { ContractsEnabled = false }));

    [Fact]
    public void Contract_WithoutReminderDays_NotPlanned()
        => Assert.Empty(_sut.Build([WithContract("Fitness", new DateTime(2027, 2, 28), 0)], Morning, All));

    [Fact]
    public void Due_Disabled_NotPlanned()
        => Assert.Empty(_sut.Build([Order("Strom", new DateTime(2026, 12, 15), reminderDays: 2)], Morning, All with { DueEnabled = false }));

    [Fact]
    public void BrokenContract_SkipsOnlyThatOrder()
    {
        var broken = WithContract("Kaputt", default, 14);

        var result = _sut.Build([broken, Order("Strom", new DateTime(2026, 12, 15))], Morning, All);

        Assert.Equal("recurring-due-2026-12-15", Assert.Single(result).Id);
    }

    [Fact]
    public void MaxCount_TrimsContractsLast()
    {
        var orders = new List<RecurringTransaction> { Order("Strom", new DateTime(2026, 12, 15)) };
        orders.Add(WithContract("Spät", new DateTime(2027, 6, 30), 10));
        orders.Add(WithContract("Früh", new DateTime(2027, 2, 28), 10));

        var result = _sut.Build(orders, Morning, All with { MaxCount = 2 });

        Assert.Equal(["recurring-due-2026-12-15", "contract-Früh"], result.Select(n => n.Id));
    }

    [Fact]
    public void Contract_OrderAlreadyEnded_NotPlanned()
    {
        var gym = WithContract("Fitness", new DateTime(2027, 2, 28), 14);
        gym.Enddatum = new DateTime(2026, 11, 30);

        Assert.Empty(_sut.Build([gym], Morning, All));
    }

    [Fact]
    public void Contract_OrderEndsByTermEnd_NotPlanned()
    {
        // Payments stop at the term end: the contract was already cancelled.
        var gym = WithContract("Fitness", new DateTime(2027, 2, 28), 14);
        gym.Enddatum = new DateTime(2027, 2, 28);

        Assert.Empty(_sut.Build([gym], Morning, All));
    }
}
