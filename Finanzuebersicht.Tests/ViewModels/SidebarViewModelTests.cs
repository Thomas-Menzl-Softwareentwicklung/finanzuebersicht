using Finanzuebersicht.Resources.Strings;
using Finanzuebersicht.Application.UseCases.Accounts;
using Finanzuebersicht.Models;
using Finanzuebersicht.Navigation;
using Finanzuebersicht.ViewModels;

namespace Finanzuebersicht.Tests.ViewModels;

public class SidebarViewModelTests
{
    private static SidebarViewModel CreateSut(
        out INavigationService navigation,
        List<Account>? accounts = null,
        List<Transaction>? transactions = null,
        AccountFilterState? accountFilter = null)
    {
        navigation = Substitute.For<INavigationService>();
        var accountRepository = Substitute.For<IAccountRepository>();
        accountRepository.GetAccountsAsync().Returns(accounts ?? []);
        var transactionRepository = Substitute.For<ITransactionRepository>();
        transactionRepository.GetTransactionsAsync(Arg.Any<DateTime>(), Arg.Any<DateTime>())
            .Returns(transactions ?? []);
        var loc = Substitute.For<ILocalizationService>();
        loc.GetString(Arg.Any<string>()).Returns(ci => $"[{ci.Arg<string>()}]");

        return new SidebarViewModel(navigation, new GetAccountBalancesUseCase(accountRepository, transactionRepository), loc,
            accountFilter: accountFilter);
    }

    [Fact]
    public void Sections_AreFourMainAreas_WithManagementAndSettingsInFooter()
    {
        var sut = CreateSut(out _);

        Assert.Equal(
            new[] { Routes.DashboardTab, Routes.TransactionsTab, Routes.RecurringTransactionsTab, Routes.SparZieleTab },
            sut.Sections.Select(s => s.Route));
        Assert.Equal(new[] { Routes.CategoriesTab, Routes.Settings }, sut.FooterItems.Select(s => s.Route));
        Assert.Equal("[Nav_Dashboard]", sut.Sections[0].Title);
    }

    [Theory]
    [InlineData("//TransactionsPage", "//TransactionsPage")]
    [InlineData("//TransactionsPage/TransactionDetailPage", "//TransactionsPage")]
    [InlineData("//D_FAULT_FlyoutItem0/IMPL_SparZielePage/SparZielePage", "//SparZielePage")]
    [InlineData("//DashboardPage/SettingsPage", "SettingsPage")]
    [InlineData("//DashboardPage/TransactionDetailPage", "//DashboardPage")]
    public void UpdateCurrentLocation_SelectsMatchingItem(string location, string expectedRoute)
    {
        var sut = CreateSut(out _);

        sut.UpdateCurrentLocation(location);

        var selected = sut.Sections.Concat(sut.FooterItems).Where(i => i.IsSelected).Select(i => i.Route);
        Assert.Equal(new[] { expectedRoute }, selected);
    }

    [Fact]
    public async Task Navigate_GoesToItemRoute()
    {
        var sut = CreateSut(out var navigation);

        await sut.NavigateCommand.ExecuteAsync(sut.Sections[1]);

        await navigation.Received(1).GoToAsync(Routes.TransactionsTab, null);
    }

    [Fact]
    public async Task Navigate_DoesNotPushSettingsTwice()
    {
        var sut = CreateSut(out var navigation);
        sut.UpdateCurrentLocation("//DashboardPage/SettingsPage");

        await sut.NavigateCommand.ExecuteAsync(sut.FooterItems[1]);

        await navigation.DidNotReceive().GoToAsync(Arg.Any<string>(), Arg.Any<IDictionary<string, object>?>());
    }

    [Fact]
    public async Task Navigate_FromSettingsSubpage_ReturnsToOverview()
    {
        var sut = CreateSut(out var navigation);
        sut.UpdateCurrentLocation("//DashboardPage/SettingsPage/SettingsDataPage");

        await sut.NavigateCommand.ExecuteAsync(sut.FooterItems[1]);

        await navigation.Received(1).GoToAsync("..", null);
    }

    [Fact]
    public async Task Load_ShowsActiveAccountsWithBalance_AndTotal()
    {
        var sut = CreateSut(out _,
            accounts:
            [
                new Account { Id = "giro", Name = "Girokonto", OpeningBalance = 1000m },
                new Account { Id = "cc", Name = "Kreditkarte" },
                new Account { Id = "old", Name = "Altes Konto", IsArchived = true, OpeningBalance = 50m },
            ],
            transactions:
            [
                new Transaction { AccountId = "giro", Betrag = 200m, Typ = TransactionType.Ausgabe },
                new Transaction { AccountId = "cc", Betrag = 212m, Typ = TransactionType.Ausgabe },
            ]);

        await sut.LoadAsync();

        Assert.Equal(new[] { "Girokonto", "Kreditkarte" }, sut.Accounts.Select(a => a.Name).OrderBy(n => n));
        Assert.True(sut.HasAccounts);
        Assert.True(sut.Accounts.Single(a => a.Id == "cc").IsNegative);
        Assert.Equal(800m, sut.Accounts.Single(a => a.Id == "giro").Saldo);
        Assert.False(string.IsNullOrEmpty(sut.GesamtSaldoText));
    }

    [Fact]
    public async Task OpenAccount_NavigatesToAccountDetailWithId()
    {
        var sut = CreateSut(out var navigation);

        await sut.OpenAccountCommand.ExecuteAsync(new SidebarAccount("giro", "Girokonto", 0m, "0,00 €"));

        await navigation.Received(1).GoToAsync(Routes.AccountDetail,
            Arg.Is<IDictionary<string, object>>(d => (string)d[NavigationQueryKeys.AccountId] == "giro"));
    }

    [Fact]
    public async Task FilterByAccount_TogglesAccounts_MultipleAllowed_NavigatesToTransactions()
    {
        var filter = new AccountFilterState();
        var sut = CreateSut(out var navigation,
            accounts: [new Account { Id = "giro", Name = "Girokonto" }, new Account { Id = "cc", Name = "Kreditkarte" }, new Account { Id = "spar", Name = "Sparkonto" }],
            accountFilter: filter);
        await sut.LoadAsync();
        var giro = sut.Accounts.Single(a => a.Id == "giro");
        var cc = sut.Accounts.Single(a => a.Id == "cc");

        await sut.FilterByAccountCommand.ExecuteAsync(giro);
        await sut.FilterByAccountCommand.ExecuteAsync(cc);

        Assert.True(filter.Contains("giro"));
        Assert.True(filter.Contains("cc"));
        Assert.True(giro.IsFiltered);
        Assert.True(cc.IsFiltered);
        Assert.False(sut.Accounts.Single(a => a.Id == "spar").IsFiltered);
        await navigation.Received(2).GoToAsync(Routes.TransactionsTab);

        await sut.FilterByAccountCommand.ExecuteAsync(giro);

        Assert.False(giro.IsFiltered);
        Assert.True(cc.IsFiltered);
    }

    [Fact]
    public async Task ShowAllAccounts_ClearsFilter()
    {
        var filter = new AccountFilterState();
        var sut = CreateSut(out var navigation,
            accounts: [new Account { Id = "giro", Name = "Girokonto" }, new Account { Id = "cc", Name = "Kreditkarte" }],
            accountFilter: filter);
        await sut.LoadAsync();
        filter.Toggle("giro");
        filter.Toggle("cc");

        await sut.ShowAllAccountsCommand.ExecuteAsync(null);

        Assert.False(filter.IsActive);
        Assert.All(sut.Accounts, a => Assert.False(a.IsFiltered));
        await navigation.Received(1).GoToAsync(Routes.TransactionsTab);
    }

    [Fact]
    public void ToggleCompact_HidesTitlesAndAccounts()
    {
        var sut = CreateSut(out _);
        Assert.True(sut.IsExpanded);

        sut.ToggleCompactCommand.Execute(null);

        Assert.True(sut.IsCompact);
        Assert.False(sut.IsExpanded);
        Assert.False(sut.ShowAccounts);
        Assert.Equal("›", sut.ToggleGlyph);
    }

    [Fact]
    public void Sections_ThirdAreaIsPlanung_ForStandingOrdersAndCashflow()
    {
        var sut = CreateSut(out _);

        var planung = sut.Sections[2];

        Assert.Equal(ResourceKeys.Nav_Planung, planung.TitleKey);
        Assert.Equal(Routes.RecurringTransactionsTab, planung.Route);
    }
}
