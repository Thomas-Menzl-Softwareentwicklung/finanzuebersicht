using Finanzuebersicht.Presentation.Services.Notifications;
using Finanzuebersicht.Resources.Strings;
using Finanzuebersicht.ViewModels;

namespace Finanzuebersicht.Tests.ViewModels.Settings;

public class NotificationSettingsViewModelTests
{
    private readonly Dictionary<string, string> _store = new();
    private readonly ILocalNotificationService _notifications = Substitute.For<ILocalNotificationService>();
    private readonly ILocalizationService _loc = Substitute.For<ILocalizationService>();

    public NotificationSettingsViewModelTests()
        => _loc.GetString(Arg.Any<string>()).Returns(c => c.ArgAt<string>(0));

    [Fact]
    public async Task Load_ShowsTheStoredState()
    {
        _store[SettingsKeys.MonthReviewNotificationEnabled] = "true";
        _notifications.GetPermissionAsync().Returns(LocalNotificationPermission.Authorized);

        var sut = await CreateLoadedAsync();

        Assert.True(sut.IsMonthReviewEnabled);
        Assert.False(sut.ShowPermissionHint);
        Assert.Equal(ResourceKeys.Sync_RowOn, sut.SummaryText);
    }

    [Fact]
    public async Task TurningOn_WhenAllowed_Schedules()
    {
        _notifications.RequestPermissionAsync().Returns(true);
        var sut = await CreateLoadedAsync();

        sut.IsMonthReviewEnabled = true;
        await sut.ApplyCommand.ExecutionTask!;

        Assert.True(sut.IsMonthReviewEnabled);
        Assert.Equal("true", _store[SettingsKeys.MonthReviewNotificationEnabled]);
        await _notifications.Received(1).ScheduleAsync(Arg.Any<LocalNotification>());
    }

    [Fact]
    public async Task TurningOn_WhenDenied_SwitchesBackAndExplains()
    {
        _notifications.RequestPermissionAsync().Returns(false);
        var sut = await CreateLoadedAsync();

        sut.IsMonthReviewEnabled = true;
        await sut.ApplyCommand.ExecutionTask!;

        Assert.False(sut.IsMonthReviewEnabled);
        Assert.True(sut.ShowPermissionHint);
        await _notifications.DidNotReceiveWithAnyArgs().ScheduleAsync(default!);
    }

    [Fact]
    public async Task TurningOff_Cancels()
    {
        _store[SettingsKeys.MonthReviewNotificationEnabled] = "true";
        _notifications.GetPermissionAsync().Returns(LocalNotificationPermission.Authorized);
        var sut = await CreateLoadedAsync();
        _notifications.ClearReceivedCalls();

        sut.IsMonthReviewEnabled = false;
        await sut.ApplyCommand.ExecutionTask!;

        Assert.Equal("false", _store[SettingsKeys.MonthReviewNotificationEnabled]);
        await _notifications.Received(1).CancelAsync(MonthReviewNotificationScheduler.NotificationId);
    }

    [Fact]
    public async Task Load_WhenOnButPermissionRevoked_ShowsTheHint()
    {
        _store[SettingsKeys.MonthReviewNotificationEnabled] = "true";
        _notifications.GetPermissionAsync().Returns(LocalNotificationPermission.Denied);

        var sut = await CreateLoadedAsync();

        Assert.True(sut.ShowPermissionHint);
    }

    [Fact]
    public async Task OpenSystemSettings_Delegates()
    {
        var sut = await CreateLoadedAsync();

        await sut.OpenSystemSettingsCommand.ExecuteAsync(null);

        await _notifications.Received(1).OpenSystemSettingsAsync();
    }

    private async Task<NotificationSettingsViewModel> CreateLoadedAsync()
    {
        var scheduler = new MonthReviewNotificationScheduler(_notifications, InMemorySettings.Create(_store), _loc);
        var sut = new NotificationSettingsViewModel(scheduler, _notifications, _loc);
        await sut.LoadCommand.ExecuteAsync(null);
        return sut;
    }
}
