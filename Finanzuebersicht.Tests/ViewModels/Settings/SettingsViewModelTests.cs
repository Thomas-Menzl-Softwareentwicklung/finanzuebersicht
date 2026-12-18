using Finanzuebersicht.Navigation;
using Finanzuebersicht.Presentation.Services;
using Finanzuebersicht.Presentation.Services.AppReview;
using Finanzuebersicht.ViewModels;

namespace Finanzuebersicht.Tests.ViewModels.Settings;

public class SettingsViewModelTests
{
    public static TheoryData<string, string> Commands => new()
    {
        { nameof(SettingsViewModel.OpenAppLockCommand), Routes.SettingsAppLock },
        { nameof(SettingsViewModel.OpenDataCommand), Routes.SettingsData },
        { nameof(SettingsViewModel.OpenPurchasesCommand), Routes.SettingsPurchases },
        { nameof(SettingsViewModel.OpenWidgetsCommand), Routes.SettingsWidgets },
        { nameof(SettingsViewModel.OpenAboutCommand), Routes.SettingsAbout },
        { nameof(SettingsViewModel.OpenNotificationsCommand), Routes.SettingsNotifications },
    };

    [Theory]
    [MemberData(nameof(Commands))]
    public async Task OpenCommand_NavigatesToSubpage(string commandName, string route)
    {
        var navigation = Substitute.For<INavigationService>();
        var sut = new SettingsViewModel(null!, null!, null!, null!, null!, null!, null!, navigation);
        var command = (CommunityToolkit.Mvvm.Input.IAsyncRelayCommand)typeof(SettingsViewModel)
            .GetProperty(commandName)!.GetValue(sut)!;

        await command.ExecuteAsync(null);

        await navigation.Received(1).GoToAsync(route, null);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void CanRateApp_FollowsStoreAvailability(bool available)
    {
        var service = Substitute.For<IAppReviewService>();
        service.IsAvailable.Returns(available);
        var coordinator = new AppReviewCoordinator(service, Substitute.For<ISettingsService>(), new InMemoryFinanceStore(), new FixedClock(DateTime.Today));

        var sut = new SettingsViewModel(null!, null!, null!, null!, null!, null!, null!, Substitute.For<INavigationService>(), appReview: coordinator);

        Assert.Equal(available, sut.CanRateApp);
    }

    [Fact]
    public void SubpageRoutes_AreDistinctAndNotSettingsRoot()
    {
        var routes = Commands.Select(row => (string)row[1]).ToArray();

        Assert.Equal(routes.Length, routes.Distinct().Count());
        Assert.DoesNotContain(Routes.Settings, routes);
    }
}
