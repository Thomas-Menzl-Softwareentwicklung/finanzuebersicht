using Finanzuebersicht.Application.UseCases.Accounts;
using Finanzuebersicht.Core.Licensing;
using Finanzuebersicht.Core.Services;
using Finanzuebersicht.Navigation;
using Finanzuebersicht.Presentation.Services;
using Finanzuebersicht.Presentation.Services.Notifications;
using Finanzuebersicht.Resources.Strings;
using Finanzuebersicht.ViewModels;

namespace Finanzuebersicht.Tests.ViewModels;

public class OnboardingViewModelTests
{
    private readonly Dictionary<string, string> _store = new();
    private readonly ISettingsService _settings = Substitute.For<ISettingsService>();
    private readonly IProOverviewService _pro = Substitute.For<IProOverviewService>();
    private readonly INavigationService _navigation = Substitute.For<INavigationService>();
    private readonly IOnboardingCoordinator _coordinator = Substitute.For<IOnboardingCoordinator>();
    private readonly ILocalNotificationService _notifications = Substitute.For<ILocalNotificationService>();

    public OnboardingViewModelTests()
    {
        _notifications.IsAvailable.Returns(true);
        _settings.Get(Arg.Any<string>(), Arg.Any<string>())
            .Returns(c => _store.TryGetValue(c.ArgAt<string>(0), out var v) ? v : c.ArgAt<string>(1));
        _settings.When(s => s.Set(Arg.Any<string>(), Arg.Any<string>()))
            .Do(c => _store[c.ArgAt<string>(0)] = c.ArgAt<string>(1));
    }

    [Fact]
    public async Task Next_OnLastStep_ShowsProOverviewOnce()
    {
        var first = CreateSut();
        await FinishAsync(first);

        await _pro.Received(1).ShowAsync(Arg.Is<ProOverviewRequest>(r => r.Source == ProOverviewSource.Onboarding));
        _coordinator.Received(1).MarkCompleted();
        await _navigation.Received(1).GoBackAsync();

        _pro.ClearReceivedCalls();
        await FinishAsync(CreateSut());

        await _pro.DidNotReceiveWithAnyArgs().ShowAsync(default!);
    }

    [Fact]
    public async Task Next_OnLastStep_WhenRepeatingCompletedSetup_DoesNotShow()
    {
        _store[SettingsKeys.OnboardingCompleted] = "true";

        await FinishAsync(CreateSut());

        await _pro.DidNotReceiveWithAnyArgs().ShowAsync(default!);
        Assert.False(_store.ContainsKey(SettingsKeys.ProOverviewShownAfterOnboarding));
    }

    [Fact]
    public async Task Skip_DoesNotShowProOverview()
    {
        var sut = CreateSut();

        sut.SkipCommand.Execute(null);
        await Task.Yield();

        _coordinator.Received(1).MarkCompleted();
        await _pro.DidNotReceiveWithAnyArgs().ShowAsync(default!);
    }

    [Fact]
    public async Task Next_OnLastStep_WithPro_DoesNotShow()
    {
        await FinishAsync(CreateSut(hasPro: true));

        await _pro.DidNotReceiveWithAnyArgs().ShowAsync(default!);
    }

    [Fact]
    public async Task Next_OnLastStep_DirectBuild_DoesNotShow()
    {
        await FinishAsync(CreateSut(channel: DistributionChannel.Direct));

        await _pro.DidNotReceiveWithAnyArgs().ShowAsync(default!);
    }

    [Fact]
    public async Task Next_BeforeLastStep_DoesNotShow()
    {
        var sut = CreateSut();

        await sut.NextCommand.ExecuteAsync(null);

        Assert.Equal(1, sut.CurrentStep);
        await _pro.DidNotReceiveWithAnyArgs().ShowAsync(default!);
    }

    [Fact]
    public void ReviewNotificationStep_ComesRightBeforeTheLastStep()
    {
        var sut = CreateSut();

        sut.CurrentStep = sut.TotalSteps - 2;

        Assert.Equal(6, sut.TotalSteps);
        Assert.True(sut.ShowReviewNotificationActions);
        Assert.Equal(ResourceKeys.Onboarding_TitleReviewNotification, sut.StepTitle);
        Assert.Equal(ResourceKeys.Onboarding_DescReviewNotification, sut.StepDescription);
        Assert.False(sut.ShowBackupActions);
    }

    [Fact]
    public async Task WithoutNotifications_BackupStepLeadsStraightToTheLastStep()
    {
        _notifications.IsAvailable.Returns(false);
        var sut = CreateSut();
        sut.CurrentStep = sut.TotalSteps - 2;
        Assert.True(sut.ShowBackupActions);

        await sut.NextCommand.ExecuteAsync(null);

        Assert.Equal("5 / 5", sut.StepIndicator);
        Assert.True(sut.IsLastStep);
        Assert.False(sut.ShowReviewNotificationActions);
        Assert.Equal(ResourceKeys.Onboarding_TitleDone, sut.StepTitle);
        Assert.Equal(ResourceKeys.Onboarding_DescDone, sut.StepDescription);
    }

    [Fact]
    public async Task ReviewNotificationStep_IsOffUntilTheUserTurnsItOn()
    {
        var sut = CreateSut();

        sut.CurrentStep = sut.TotalSteps - 2;
        await sut.NextCommand.ExecuteAsync(null);

        Assert.False(sut.IsReviewNotificationEnabled);
        Assert.False(_store.ContainsKey(SettingsKeys.MonthReviewNotificationEnabled));
        await _notifications.DidNotReceive().RequestPermissionAsync();
        await _notifications.DidNotReceiveWithAnyArgs().ScheduleAsync(default!);
    }

    [Fact]
    public async Task ToggleReview_On_WhenAllowed_Schedules()
    {
        _notifications.RequestPermissionAsync().Returns(true);
        var sut = CreateSut();
        sut.CurrentStep = sut.TotalSteps - 2;

        sut.IsReviewNotificationEnabled = true;
        await sut.ApplyReviewNotificationCommand.ExecutionTask!;

        Assert.True(sut.IsReviewNotificationEnabled);
        Assert.Equal("true", _store[SettingsKeys.MonthReviewNotificationEnabled]);
        Assert.False(sut.ShowOpenNotificationSettings);
        await _notifications.Received(1).ScheduleAsync(Arg.Is<LocalNotification>(n => n.Id == MonthReviewNotificationScheduler.NotificationId));
    }

    [Fact]
    public async Task ToggleReview_Off_Disables()
    {
        _store[SettingsKeys.MonthReviewNotificationEnabled] = "true";
        var sut = CreateSut();

        sut.IsReviewNotificationEnabled = false;
        await sut.ApplyReviewNotificationCommand.ExecutionTask!;

        Assert.Equal("false", _store[SettingsKeys.MonthReviewNotificationEnabled]);
        await _notifications.Received(1).CancelAsync(MonthReviewNotificationScheduler.NotificationId);
    }

    [Fact]
    public async Task ToggleReview_WhenDenied_RevertsAndOffersSettings()
    {
        _notifications.RequestPermissionAsync().Returns(false);
        var sut = CreateSut();
        sut.CurrentStep = sut.TotalSteps - 2;

        sut.IsReviewNotificationEnabled = true;
        await sut.ApplyReviewNotificationCommand.ExecutionTask!;

        Assert.False(sut.IsReviewNotificationEnabled);
        Assert.True(sut.ShowOpenNotificationSettings);
    }

    [Fact]
    public async Task ToggleRecurringDue_On_SavesThroughScheduler()
    {
        _notifications.RequestPermissionAsync().Returns(true);
        var sut = CreateSut();
        sut.CurrentStep = sut.TotalSteps - 2;

        sut.IsRecurringDueNotificationEnabled = true;
        await sut.ApplyRecurringDueNotificationCommand.ExecutionTask!;

        Assert.True(sut.IsRecurringDueNotificationEnabled);
        Assert.Equal("true", _store[SettingsKeys.RecurringDueNotificationEnabled]);
    }

    [Fact]
    public async Task ToggleRecurringDue_WhenDenied_RevertsAndOffersSettings()
    {
        _notifications.RequestPermissionAsync().Returns(false);
        var sut = CreateSut();
        sut.CurrentStep = sut.TotalSteps - 2;

        sut.IsRecurringDueNotificationEnabled = true;
        await sut.ApplyRecurringDueNotificationCommand.ExecutionTask!;

        Assert.False(sut.IsRecurringDueNotificationEnabled);
        Assert.True(sut.ShowOpenNotificationSettings);
    }

    [Fact]
    public void NotificationStep_ShowsStoredSwitches()
    {
        _store[SettingsKeys.MonthReviewNotificationEnabled] = "true";
        _store[SettingsKeys.RecurringDueNotificationEnabled] = "true";

        var sut = CreateSut();

        Assert.True(sut.IsReviewNotificationEnabled);
        Assert.True(sut.IsRecurringDueNotificationEnabled);
    }

    private static async Task FinishAsync(OnboardingViewModel sut)
    {
        sut.CurrentStep = sut.TotalSteps - 1;
        await sut.NextCommand.ExecuteAsync(null);
    }

    private OnboardingViewModel CreateSut(
        DistributionChannel channel = DistributionChannel.Store,
        bool hasPro = false)
    {
        var license = Substitute.For<ILicenseService>();
        license.Channel.Returns(channel);
        license.HasPro.Returns(hasPro);
        var loc = Substitute.For<ILocalizationService>();
        loc.GetString(Arg.Any<string>()).Returns(c => c.ArgAt<string>(0));
        _notifications.GetPendingIdsAsync().Returns(Task.FromResult<IReadOnlyList<string>>([]));
        var repository = Substitute.For<IRecurringTransactionRepository>();
        repository.GetRecurringTransactionsAsync().Returns(Task.FromResult(new List<Finanzuebersicht.Models.RecurringTransaction>()));
        return new OnboardingViewModel(
            _coordinator,
            _navigation,
            loc,
            Substitute.For<IDisplayCurrencyService>(),
            new LoadAccountsUseCase(Substitute.For<Finanzuebersicht.Core.Services.IAccountRepository>()),
            license,
            _settings,
            _pro,
            new MonthReviewNotificationScheduler(_notifications, _settings, loc),
            new RecurringNotificationScheduler(_notifications, _settings, repository, license,
                new RecurringNotificationPlanner(loc), Substitute.For<IClock>()));
    }
}
