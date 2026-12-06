using Finanzuebersicht.Application.UseCases.Accounts;
using Finanzuebersicht.Core.Licensing;
using Finanzuebersicht.Core.Services;
using Finanzuebersicht.Navigation;
using Finanzuebersicht.Presentation.Services;
using Finanzuebersicht.ViewModels;

namespace Finanzuebersicht.Tests.ViewModels;

public class OnboardingViewModelTests
{
    private readonly Dictionary<string, string> _store = new();
    private readonly ISettingsService _settings = Substitute.For<ISettingsService>();
    private readonly IProOverviewService _pro = Substitute.For<IProOverviewService>();
    private readonly INavigationService _navigation = Substitute.For<INavigationService>();
    private readonly IOnboardingCoordinator _coordinator = Substitute.For<IOnboardingCoordinator>();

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
            _pro);
    }
}
