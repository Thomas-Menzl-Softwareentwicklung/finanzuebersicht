using Finanzuebersicht.Core.Licensing;
using Finanzuebersicht.Core.Services;
using Finanzuebersicht.Presentation.Services;
using Finanzuebersicht.Presentation.Services.Notifications;
using Finanzuebersicht.Resources.Strings;
using Finanzuebersicht.ViewModels;

namespace Finanzuebersicht.Tests.ViewModels.Settings;

public class NotificationSettingsViewModelTests
{
    private readonly Dictionary<string, string> _store = new();
    private readonly ILocalNotificationService _notifications = Substitute.For<ILocalNotificationService>();
    private readonly ILocalizationService _loc = Substitute.For<ILocalizationService>();
    private readonly ILicenseService _license = Substitute.For<ILicenseService>();
    private readonly IProOverviewService _pro = Substitute.For<IProOverviewService>();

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

    [Fact]
    public async Task ToggleDue_On_PermissionGranted_SavesSetting()
    {
        _notifications.RequestPermissionAsync().Returns(true);
        var sut = await CreateLoadedAsync();

        sut.IsRecurringDueEnabled = true;
        await sut.ApplyRecurringDueCommand.ExecutionTask!;

        Assert.True(sut.IsRecurringDueEnabled);
        Assert.Equal("true", _store[SettingsKeys.RecurringDueNotificationEnabled]);
        Assert.False(sut.ShowPermissionHint);
    }

    [Fact]
    public async Task ToggleDue_On_PermissionDenied_RevertsAndShowsHint()
    {
        _notifications.RequestPermissionAsync().Returns(false);
        var sut = await CreateLoadedAsync();

        sut.IsRecurringDueEnabled = true;
        await sut.ApplyRecurringDueCommand.ExecutionTask!;

        Assert.False(sut.IsRecurringDueEnabled);
        Assert.True(sut.ShowPermissionHint);
        Assert.Equal("false", _store[SettingsKeys.RecurringDueNotificationEnabled]);
    }

    [Fact]
    public async Task ToggleContracts_On_WithPro_SavesSetting()
    {
        _license.HasFeature(AppFeature.Contracts).Returns(true);
        _notifications.RequestPermissionAsync().Returns(true);
        var sut = await CreateLoadedAsync();

        sut.IsContractsEnabled = true;
        await sut.ApplyContractsCommand.ExecutionTask!;

        Assert.Equal("true", _store[SettingsKeys.ContractNotificationEnabled]);
    }

    [Fact]
    public async Task ContractsWithoutPro_ShowsProHint()
    {
        var sut = await CreateLoadedAsync();

        Assert.False(sut.HasContractsAccess);
        Assert.True(sut.ShowContractsProHint);

        await sut.OpenProOverviewCommand.ExecuteAsync(null);
        await _pro.Received(1).ShowAsync(Arg.Is<ProOverviewRequest>(r => r.Source == ProOverviewSource.Gate));
    }

    [Fact]
    public async Task ContractsWithPro_HidesProHint()
    {
        _license.HasFeature(AppFeature.Contracts).Returns(true);
        var sut = await CreateLoadedAsync();

        Assert.False(sut.ShowContractsProHint);
    }

    [Fact]
    public async Task SummaryOn_WhenOnlyDueEnabled()
    {
        _store[SettingsKeys.RecurringDueNotificationEnabled] = "true";

        var sut = await CreateLoadedAsync();

        Assert.True(sut.IsRecurringDueEnabled);
        Assert.Equal(ResourceKeys.Sync_RowOn, sut.SummaryText);
    }

    [Fact]
    public async Task Summary_ContractsOnWithoutPro_CountsAsOff()
    {
        _store[SettingsKeys.ContractNotificationEnabled] = "true";

        var sut = await CreateLoadedAsync();

        Assert.Equal(ResourceKeys.Sync_RowOff, sut.SummaryText);
    }

    [Fact]
    public async Task ToggleDue_OffWhileTurningOnIsStillSaving_EndsOff()
    {
        var permission = new TaskCompletionSource<bool>();
        _notifications.RequestPermissionAsync().Returns(permission.Task);
        var sut = await CreateLoadedAsync();

        sut.IsRecurringDueEnabled = true;
        var first = sut.ApplyRecurringDueCommand.ExecutionTask!;
        sut.IsRecurringDueEnabled = false;
        permission.SetResult(true);
        await first;
        while (sut.IsBusy)
            await Task.Delay(10);

        Assert.False(sut.IsRecurringDueEnabled);
        Assert.Equal("false", _store[SettingsKeys.RecurringDueNotificationEnabled]);
    }

    [Fact]
    public async Task ToggleReview_WhileDueIsStillSaving_IsAppliedAfterwards()
    {
        var permission = new TaskCompletionSource<bool>();
        _notifications.RequestPermissionAsync().Returns(permission.Task);
        var sut = await CreateLoadedAsync();

        sut.IsRecurringDueEnabled = true;
        var first = sut.ApplyRecurringDueCommand.ExecutionTask!;
        sut.IsMonthReviewEnabled = true;
        permission.SetResult(true);
        await first;
        while (sut.IsBusy)
            await Task.Delay(10);

        Assert.True(sut.IsMonthReviewEnabled);
        Assert.Equal("true", _store[SettingsKeys.MonthReviewNotificationEnabled]);
    }

    private async Task<NotificationSettingsViewModel> CreateLoadedAsync()
    {
        var settings = InMemorySettings.Create(_store);
        var scheduler = new MonthReviewNotificationScheduler(_notifications, settings, _loc);
        _notifications.GetPendingIdsAsync().Returns(Task.FromResult<IReadOnlyList<string>>([]));
        var repository = Substitute.For<IRecurringTransactionRepository>();
        repository.GetRecurringTransactionsAsync().Returns(Task.FromResult(new List<Finanzuebersicht.Models.RecurringTransaction>()));
        var recurring = new RecurringNotificationScheduler(_notifications, settings, repository, _license,
            new RecurringNotificationPlanner(_loc), Substitute.For<IClock>());
        var sut = new NotificationSettingsViewModel(scheduler, _notifications, _loc, recurring, _pro);
        await sut.LoadCommand.ExecuteAsync(null);
        return sut;
    }
}
