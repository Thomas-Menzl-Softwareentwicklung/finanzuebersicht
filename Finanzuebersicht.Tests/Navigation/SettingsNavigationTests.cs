using Finanzuebersicht.Navigation;

namespace Finanzuebersicht.Tests.Navigation;

public class SettingsNavigationTests
{
    [Theory]
    [InlineData("//DashboardPage", "SettingsPage")]
    [InlineData("//TransactionsPage/TransactionDetailPage", "SettingsPage")]
    [InlineData("//DashboardPage/SettingsPage", null)]
    [InlineData("//DashboardPage/SettingsPage/SettingsAppLockPage", "..")]
    [InlineData("//DashboardPage/SettingsPage/SettingsDataPage/BackupListPage", "../..")]
    public void RouteToOpenSettings_PopsBackInsteadOfStackingASecondOverview(string location, string? expected)
        => Assert.Equal(expected, SettingsNavigation.RouteToOpenSettings(location));
}
