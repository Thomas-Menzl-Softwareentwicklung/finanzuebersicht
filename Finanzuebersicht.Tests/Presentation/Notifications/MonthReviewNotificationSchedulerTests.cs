using Finanzuebersicht.Presentation.Services.Notifications;
using Finanzuebersicht.Resources.Strings;

namespace Finanzuebersicht.Tests.Presentation.Notifications;

public class MonthReviewNotificationSchedulerTests
{
    private readonly Dictionary<string, string> _store = new();
    private readonly ILocalNotificationService _notifications = Substitute.For<ILocalNotificationService>();
    private readonly MonthReviewNotificationScheduler _sut;

    public MonthReviewNotificationSchedulerTests()
    {
        var loc = Substitute.For<ILocalizationService>();
        loc.GetString(Arg.Any<string>()).Returns(c => c.ArgAt<string>(0));
        _sut = new MonthReviewNotificationScheduler(_notifications, InMemorySettings.Create(_store), loc);
    }

    [Fact]
    public void IsEnabled_DefaultsToOff()
        => Assert.False(_sut.IsEnabled);

    [Fact]
    public async Task EnableAsync_WhenPermissionGranted_SchedulesMonthlyOnTheFirst()
    {
        _notifications.RequestPermissionAsync().Returns(true);

        var enabled = await _sut.EnableAsync();

        Assert.True(enabled);
        Assert.True(_sut.IsEnabled);
        await _notifications.Received(1).ScheduleAsync(Arg.Is<LocalNotification>(n =>
            n.Id == MonthReviewNotificationScheduler.NotificationId
            && n.Title == ResourceKeys.Notif_MonthReview_Title
            && n.Body == ResourceKeys.Notif_MonthReview_Body
            && n.Schedule == LocalNotificationSchedule.Monthly(1, 9, 0)
            && n.Data[LocalNotification.KindKey] == MonthReviewNotificationScheduler.Kind));
    }

    [Fact]
    public async Task EnableAsync_WhenPermissionDenied_StaysOff()
    {
        _notifications.RequestPermissionAsync().Returns(false);

        var enabled = await _sut.EnableAsync();

        Assert.False(enabled);
        Assert.False(_sut.IsEnabled);
        await _notifications.DidNotReceiveWithAnyArgs().ScheduleAsync(default!);
    }

    [Fact]
    public async Task DisableAsync_CancelsAndRemembersOff()
    {
        _notifications.RequestPermissionAsync().Returns(true);
        await _sut.EnableAsync();

        await _sut.DisableAsync();

        Assert.False(_sut.IsEnabled);
        await _notifications.Received(1).CancelAsync(MonthReviewNotificationScheduler.NotificationId);
    }

    [Fact]
    public async Task SyncAsync_WhenOff_CancelsWithoutAskingForPermission()
    {
        await _sut.SyncAsync();

        await _notifications.Received(1).CancelAsync(MonthReviewNotificationScheduler.NotificationId);
        await _notifications.DidNotReceive().RequestPermissionAsync();
        await _notifications.DidNotReceiveWithAnyArgs().ScheduleAsync(default!);
    }

    [Fact]
    public async Task SyncAsync_WhenOnAndAuthorized_ReschedulesWithCurrentTexts()
    {
        _store[SettingsKeys.MonthReviewNotificationEnabled] = "true";
        _notifications.GetPermissionAsync().Returns(LocalNotificationPermission.Authorized);

        await _sut.SyncAsync();

        await _notifications.Received(1).ScheduleAsync(Arg.Is<LocalNotification>(n =>
            n.Id == MonthReviewNotificationScheduler.NotificationId));
        await _notifications.DidNotReceive().RequestPermissionAsync();
    }

    [Fact]
    public async Task SyncAsync_WhenOnButPermissionRevoked_DoesNotSchedule()
    {
        _store[SettingsKeys.MonthReviewNotificationEnabled] = "true";
        _notifications.GetPermissionAsync().Returns(LocalNotificationPermission.Denied);

        await _sut.SyncAsync();

        await _notifications.DidNotReceiveWithAnyArgs().ScheduleAsync(default!);
        await _notifications.DidNotReceive().RequestPermissionAsync();
    }
}
