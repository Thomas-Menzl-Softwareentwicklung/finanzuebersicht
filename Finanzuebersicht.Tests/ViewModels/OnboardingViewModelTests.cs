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
    public async Task EnableReviewNotification_WhenAllowed_SchedulesAndShowsConfirmation()
    {
        _notifications.RequestPermissionAsync().Returns(true);
        var sut = CreateSut();
        sut.CurrentStep = sut.TotalSteps - 2;

        await sut.EnableReviewNotificationCommand.ExecuteAsync(null);

        Assert.True(sut.IsReviewNotificationEnabled);
        Assert.Equal("true", _store[SettingsKeys.MonthReviewNotificationEnabled]);
        Assert.Equal(ResourceKeys.Onboarding_ReviewNotificationOn, sut.ReviewNotificationStatus);
        Assert.False(sut.ShowOpenNotificationSettings);
        await _notifications.Received(1).ScheduleAsync(Arg.Is<LocalNotification>(n => n.Id == MonthReviewNotificationScheduler.NotificationId));
    }

    [Fact]
    public async Task EnableReviewNotification_WhenDenied_ExplainsHowToAllowIt()
    {
        _notifications.RequestPermissionAsync().Returns(false);
        var sut = CreateSut();
        sut.CurrentStep = sut.TotalSteps - 2;

        await sut.EnableReviewNotificationCommand.ExecuteAsync(null);

        Assert.False(sut.IsReviewNotificationEnabled);
        Assert.Equal(ResourceKeys.Notif_PermissionDenied, sut.ReviewNotificationStatus);
        Assert.True(sut.ShowOpenNotificationSettings);
    }

    [Fact]
    public void ReviewNotificationStep_ShowsWhenItIsAlreadyOn()
    {
        _store[SettingsKeys.MonthReviewNotificationEnabled] = "true";

        var sut = CreateSut();
        sut.CurrentStep = sut.TotalSteps - 2;

        Assert.True(sut.IsReviewNotificationEnabled);
        Assert.Equal(ResourceKeys.Onboarding_ReviewNotificationOn, sut.ReviewNotificationStatus);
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
        return new OnboardingViewModel(
            _coordinator,
            _navigation,
            loc,
            Substitute.For<IDisplayCurrencyService>(),
            new LoadAccountsUseCase(Substitute.For<Finanzuebersicht.Core.Services.IAccountRepository>()),
            license,
            _settings,
            _pro,
            new MonthReviewNotificationScheduler(_notifications, _settings, loc));
    }
}
