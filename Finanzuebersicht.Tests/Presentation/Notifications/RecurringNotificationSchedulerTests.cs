using Finanzuebersicht.Core.Licensing;
using Finanzuebersicht.Core.Services;
using Finanzuebersicht.Models;
using Finanzuebersicht.Presentation.Services.Notifications;

namespace Finanzuebersicht.Tests.Presentation.Notifications;

public class RecurringNotificationSchedulerTests
{
    private static readonly DateTime Now = new(2026, 12, 10, 8, 0, 0);
    private readonly Dictionary<string, string> _store = new();
    private readonly FakeNotifications _notifications = new();
    private readonly IRecurringTransactionRepository _repository = Substitute.For<IRecurringTransactionRepository>();
    private readonly ILicenseService _license = Substitute.For<ILicenseService>();
    private readonly List<RecurringTransaction> _orders = [];
    private readonly RecurringNotificationScheduler _sut;

    public RecurringNotificationSchedulerTests()
    {
        var loc = Substitute.For<ILocalizationService>();
        loc.GetString(Arg.Any<string>()).Returns(c => c.ArgAt<string>(0));
        loc.GetString(Arg.Any<string>(), Arg.Any<object[]>()).Returns(c => c.ArgAt<string>(0));
        var clock = Substitute.For<IClock>();
        clock.Now.Returns(Now);
        clock.Today.Returns(Now.Date);
        _repository.GetRecurringTransactionsAsync().Returns(_ => Task.FromResult(_orders.ToList()));
        _license.HasFeature(AppFeature.Contracts).Returns(true);
        _sut = new RecurringNotificationScheduler(_notifications, InMemorySettings.Create(_store), _repository, _license,
            new RecurringNotificationPlanner(loc), clock, debounce: TimeSpan.FromMilliseconds(50));
    }

    private static RecurringTransaction Variable(string title, DateTime due) => new()
    {
        Id = title, Titel = title, IsVariableAmount = true, Interval = RecurrenceInterval.Monthly,
        Startdatum = due.AddMonths(-2), LetzteAusfuehrung = due.AddMonths(-1), Aktiv = true
    };

    private static RecurringTransaction Contract(string title) => new()
    {
        Id = title, Titel = title, Interval = RecurrenceInterval.Monthly,
        Startdatum = new DateTime(2026, 1, 28), LetzteAusfuehrung = new DateTime(2026, 11, 28), Aktiv = true,
        Contract = new ContractTerms
        {
            MinimumTermEnd = new DateTime(2027, 2, 28), NoticePeriod = 1,
            NoticePeriodUnit = NoticePeriodUnit.Months, CancellationReminderDays = 14
        }
    };

    [Fact]
    public void Defaults_AreOff()
    {
        Assert.False(_sut.IsDueEnabled);
        Assert.False(_sut.IsContractsEnabled);
    }

    [Fact]
    public async Task Enable_PermissionGranted_SavesAndSchedules()
    {
        _notifications.Grant = true;
        _orders.Add(Variable("Strom", new DateTime(2026, 12, 15)));

        Assert.True(await _sut.SetDueEnabledAsync(true));

        Assert.True(_sut.IsDueEnabled);
        Assert.Contains("recurring-due-2026-12-15", _notifications.Pending.Keys);
    }

    [Fact]
    public async Task Enable_PermissionDenied_StaysOffAndReturnsFalse()
    {
        Assert.False(await _sut.SetDueEnabledAsync(true));

        Assert.False(_sut.IsDueEnabled);
        Assert.Empty(_notifications.Pending);
    }

    [Fact]
    public async Task Reschedule_WithoutPermission_SchedulesNothingAndNeverPrompts()
    {
        _store[SettingsKeys.RecurringDueNotificationEnabled] = "true";
        _orders.Add(Variable("Strom", new DateTime(2026, 12, 15)));

        await _sut.RescheduleNowAsync();

        Assert.Empty(_notifications.Pending);
        Assert.Equal(0, _notifications.PermissionRequests);
    }

    [Fact]
    public async Task Reschedule_ReplacesOwnIdsKeepsMonthReview()
    {
        _notifications.Permission = LocalNotificationPermission.Authorized;
        _store[SettingsKeys.RecurringDueNotificationEnabled] = "true";
        _notifications.Pending["recurring-due-2026-12-01"] = null!;
        _notifications.Pending["recurring-soon-2026-12-02"] = null!;
        _notifications.Pending["contract-alt"] = null!;
        _notifications.Pending[MonthReviewNotificationScheduler.NotificationId] = null!;
        _orders.Add(Variable("Strom", new DateTime(2026, 12, 15)));

        await _sut.RescheduleNowAsync();

        Assert.Equal([MonthReviewNotificationScheduler.NotificationId, "recurring-due-2026-12-15"], _notifications.Pending.Keys.Order());
    }

    [Fact]
    public async Task Reschedule_WithoutPro_RemovesContractsKeepsSetting()
    {
        _notifications.Permission = LocalNotificationPermission.Authorized;
        _store[SettingsKeys.ContractNotificationEnabled] = "true";
        _notifications.Pending["contract-Fitness"] = null!;
        _orders.Add(Contract("Fitness"));
        _license.HasFeature(AppFeature.Contracts).Returns(false);

        await _sut.RescheduleNowAsync();

        Assert.Empty(_notifications.Pending);
        Assert.True(_sut.IsContractsEnabled);
        Assert.False(_sut.HasContractsAccess);
    }

    [Fact]
    public async Task Reschedule_WithPro_SchedulesContract()
    {
        _notifications.Permission = LocalNotificationPermission.Authorized;
        _store[SettingsKeys.ContractNotificationEnabled] = "true";
        _orders.Add(Contract("Fitness"));

        await _sut.RescheduleNowAsync();

        Assert.Equal(["contract-Fitness"], _notifications.Pending.Keys);
    }

    [Fact]
    public async Task RequestReschedule_ManyCalls_ReschedulesOnce()
    {
        _notifications.Permission = LocalNotificationPermission.Authorized;
        _store[SettingsKeys.RecurringDueNotificationEnabled] = "true";

        for (var i = 0; i < 10; i++)
            _sut.RequestReschedule();
        await Task.Delay(400);

        Assert.Equal(1, _notifications.PendingQueries);
    }

    [Fact]
    public async Task Reschedule_RepositoryThrows_DoesNotThrow()
    {
        _notifications.Permission = LocalNotificationPermission.Authorized;
        _store[SettingsKeys.RecurringDueNotificationEnabled] = "true";
        _repository.GetRecurringTransactionsAsync().Returns<Task<List<RecurringTransaction>>>(_ => throw new InvalidOperationException());

        await _sut.RescheduleNowAsync();
    }

    private sealed class FakeNotifications : ILocalNotificationService
    {
        public Dictionary<string, LocalNotification> Pending { get; } = new();
        public LocalNotificationPermission Permission { get; set; } = LocalNotificationPermission.NotDetermined;
        public bool Grant { get; set; }
        public int PermissionRequests { get; private set; }
        public int PendingQueries { get; private set; }

        public bool IsAvailable => true;

        public Task<LocalNotificationPermission> GetPermissionAsync() => Task.FromResult(Permission);

        public Task<bool> RequestPermissionAsync()
        {
            PermissionRequests++;
            if (Grant)
                Permission = LocalNotificationPermission.Authorized;
            return Task.FromResult(Grant);
        }

        public Task ScheduleAsync(LocalNotification notification)
        {
            Pending[notification.Id] = notification;
            return Task.CompletedTask;
        }

        public Task CancelAsync(string id)
        {
            Pending.Remove(id);
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<string>> GetPendingIdsAsync()
        {
            PendingQueries++;
            return Task.FromResult<IReadOnlyList<string>>(Pending.Keys.ToList());
        }

        public Task OpenSystemSettingsAsync() => Task.CompletedTask;
    }
}
