using Finanzuebersicht.Navigation;
using Finanzuebersicht.Application.UseCases.Accounts;
using Finanzuebersicht.Application.UseCases.Dashboard;
using Finanzuebersicht.Application.UseCases.RecurringTransactions;
using Finanzuebersicht.Application.UseCases.SparZiele;
using Finanzuebersicht.Application.UseCases.Transactions;
using Finanzuebersicht.Core.Licensing;
using Finanzuebersicht.Core.Services;
using Finanzuebersicht.Models;
using Finanzuebersicht.Presentation.Services;
using Finanzuebersicht.Resources.Strings;
using Finanzuebersicht.ViewModels;

namespace Finanzuebersicht.Tests.ViewModels.Pro;

/// <summary>Every Free-tier gate opens the Pro overview instead of an alert (1.28, Paket 2).</summary>
public class ProGateCallSitesTests
{
    private readonly ILocalizationService _loc = CreateLocalization();
    private readonly IDialogService _dialog = Substitute.For<IDialogService>();
    private readonly IProOverviewService _pro = Substitute.For<IProOverviewService>();
    private readonly ILicenseService _license = CreateGatedLicense();

    [Fact]
    public async Task Cashflow_WhenGated_ShowsInlineLockWithoutSheet()
    {
        // Loading happens automatically (Mac "Planung" pane, currency refresh): never pop a sheet.
        var sut = CreateGatedCashflow();

        await sut.LoadCashflowCommand.ExecuteAsync(null);

        Assert.True(sut.IsProLocked);
        Assert.Equal($"{ResourceKeys.Pro_ReasonFeature} {ResourceKeys.Pro_FeatureCashflow}", sut.ProLockedTitle);
        await _pro.DidNotReceiveWithAnyArgs().ShowAsync(default!);
        await AssertNoAlertAsync();
    }

    [Fact]
    public async Task Cashflow_ShowProOverviewCommand_OpensSheetWithReason()
    {
        var sut = CreateGatedCashflow();
        await sut.LoadCashflowCommand.ExecuteAsync(null);

        await sut.ShowProOverviewCommand.ExecuteAsync(null);

        await _pro.Received(1).ShowAsync(Arg.Is<ProOverviewRequest>(r => r.Reason == $"{ResourceKeys.Pro_ReasonFeature} {ResourceKeys.Pro_FeatureCashflow}"));
    }

    [Fact]
    public async Task Cashflow_WithPro_IsNotLocked()
    {
        var pro = Substitute.For<ILicenseService>();
        pro.HasFeature(Arg.Any<AppFeature>()).Returns(true);
        var sut = CreateGatedCashflow(pro);

        await sut.LoadCashflowCommand.ExecuteAsync(null);

        Assert.False(sut.IsProLocked);
    }

    private CashflowViewModel CreateGatedCashflow(ILicenseService? license = null)
    {
        var accounts = Substitute.For<IAccountRepository>();
        accounts.GetAccountsAsync().Returns(new List<Account>());
        return new CashflowViewModel(
            new LoadCashflowOutlookUseCase(
                Substitute.For<ITransactionRepository>(),
                Substitute.For<IRecurringTransactionRepository>(),
                licenseService: license ?? _license),
            new LoadActiveAccountsUseCase(accounts),
            _loc,
            _dialog,
            proOverview: _pro);
    }

    [Fact]
    public async Task CsvImport_WithoutPro_OpensProOverview()
    {
        var sut = new TransactionImportCoordinator(
            null!, // the gate returns before the CSV is prepared
            Substitute.For<IFilePicker>(),
            Substitute.For<INavigationService>(),
            _dialog,
            _loc,
            _license,
            proOverview: _pro);

        await sut.ImportCsvAsync(null);

        await _pro.Received(1).ShowAsync(Arg.Is<ProOverviewRequest>(r => r.Reason == $"{ResourceKeys.Pro_ReasonFeature} {ResourceKeys.Pro_FeatureCsvImport}"));
        await AssertNoAlertAsync();
    }

    [Fact]
    public async Task AccountsList_CreateAtLimit_OpensProOverviewWithReason()
    {
        var accounts = Substitute.For<IAccountRepository>();
        var sut = new AccountsListCoordinator(
            new LoadAccountsUseCase(accounts),
            new GetAccountBalancesUseCase(accounts, Substitute.For<ITransactionRepository>()),
            new ToggleAccountArchiveUseCase(accounts),
            new DeleteAccountUseCase(accounts, Substitute.For<ITransactionRepository>(), Substitute.For<ITransactionTemplateRepository>()),
            CreateAccountDetail(accounts),
            Substitute.For<IAccountCreateSheetService>(),
            _loc,
            Substitute.For<INavigationService>(),
            _dialog,
            Substitute.For<IFeedbackService>(),
            Substitute.For<IAppEvents>(),
            _license,
            proOverview: _pro);

        var created = await sut.NavigateToCreateAsync(3);

        Assert.False(created);
        await _pro.Received(1).ShowAsync(Arg.Is<ProOverviewRequest>(r => r.Reason == $"{ResourceKeys.Pro_ReasonLimitAccounts} 3 3"));
        await AssertNoAlertAsync();
    }

    [Fact]
    public async Task AccountDetail_SaveAtLimit_OpensProOverview()
    {
        var accounts = Substitute.For<IAccountRepository>();
        accounts.GetAccountsAsync().Returns(new List<Account> { new() { Id = "a" }, new() { Id = "b" }, new() { Id = "c" } });
        var sut = CreateAccountDetail(accounts, _pro);
        sut.Name = "Viertes Konto";

        await sut.SaveCommand.ExecuteAsync(null);

        await _pro.Received(1).ShowAsync(Arg.Is<ProOverviewRequest>(r => r.Reason == $"{ResourceKeys.Pro_ReasonLimitAccounts} 3 3"));
        await accounts.DidNotReceive().SaveAccountAsync(Arg.Any<Account>());
        await AssertNoAlertAsync();
    }

    [Fact]
    public async Task RecurringDetail_SaveAtLimit_OpensProOverview_ReturnsFalse()
    {
        var recurring = Substitute.For<IRecurringTransactionRepository>();
        recurring.GetRecurringTransactionsAsync().Returns(Enumerable.Range(0, 8).Select(i => new RecurringTransaction { Id = $"r{i}" }).ToList());
        var sut = new RecurringTransactionDetailViewModel(
            new SaveRecurringTransactionDetailUseCase(recurring, Substitute.For<IRecurringGenerationService>(), Substitute.For<IAccountRepository>(), _license),
            new LoadRecurringTransactionDetailDataUseCase(Substitute.For<ICategoryRepository>(), Substitute.For<IAccountRepository>()),
            new AddRecurringExceptionUseCase(recurring),
            new RemoveRecurringExceptionUseCase(recurring),
            new TransactionValidationService(),
            Substitute.For<INavigationService>(),
            _dialog,
            _loc,
            Substitute.For<IFeedbackService>(),
            Substitute.For<IAppEvents>(),
            proOverview: _pro)
        {
            BetragText = "10",
            Titel = "Neunter Dauerauftrag",
            SelectedKategorie = new Category { Id = "cat" }
        };

        var saved = await sut.TrySaveAsync();

        Assert.False(saved);
        await _pro.Received(1).ShowAsync(Arg.Is<ProOverviewRequest>(r => r.Reason == $"{ResourceKeys.Pro_ReasonLimitRecurringTransactions} 8 8"));
        await AssertNoAlertAsync();
    }

    [Fact]
    public async Task SparZielDetail_SaveAtLimit_OpensProOverview()
    {
        var repository = Substitute.For<ISparZielRepository>();
        repository.GetSparZieleAsync().Returns(new List<SparZiel> { new() { Id = "z1" } });
        var navigation = Substitute.For<INavigationService>();
        var sut = new SparZielDetailViewModel(
            new SaveSparZielUseCase(repository, _license),
            new DeleteSparZielUseCase(repository),
            new LoadSparZieleUseCase(repository, Substitute.For<ITransactionRepository>()),
            navigation,
            _loc,
            _dialog,
            Substitute.For<IFeedbackService>(),
            Substitute.For<IAppEvents>(),
            proOverview: _pro)
        {
            Titel = "Zweites Ziel",
            ZielBetragText = "500"
        };

        await sut.SaveCommand.ExecuteAsync(null);

        await _pro.Received(1).ShowAsync(Arg.Is<ProOverviewRequest>(r => r.Reason == $"{ResourceKeys.Pro_ReasonLimitSparZiele} 1 1"));
        await repository.DidNotReceive().SaveSparZielAsync(Arg.Any<SparZiel>());
        await navigation.DidNotReceive().GoBackAsync();
        await AssertNoAlertAsync();
    }

    [Fact]
    public async Task TransactionDetail_SaveAsTemplateAtLimit_OpensProOverview()
    {
        var templates = Substitute.For<ITransactionTemplateRepository>();
        templates.GetTransactionTemplatesAsync().Returns(new List<TransactionTemplate> { new(), new(), new() });
        var sut = new TransactionDetailViewModel(
            new SaveTransactionDetailUseCase(Substitute.For<ITransactionRepository>(), Substitute.For<IAccountRepository>()),
            new LoadTransactionDetailDataUseCase(Substitute.For<ICategoryRepository>(), Substitute.For<IAccountRepository>()),
            new GetTransactionByIdUseCase(Substitute.For<ITransactionRepository>()),
            new LoadSparZieleUseCase(Substitute.For<ISparZielRepository>(), Substitute.For<ITransactionRepository>()),
            new TransactionValidationService(),
            _loc,
            Substitute.For<INavigationService>(),
            _dialog,
            Substitute.For<IFeedbackService>(),
            Substitute.For<IAppEvents>(),
            saveTransactionTemplateUseCase: new SaveTransactionTemplateUseCase(templates, _license),
            proOverview: _pro)
        {
            BetragText = "12",
            Titel = "Mittagessen",
            SelectedKategorie = new Category { Id = "cat" }
        };

        await sut.SaveAsTemplateCommand.ExecuteAsync(null);

        await _pro.Received(1).ShowAsync(Arg.Is<ProOverviewRequest>(r => r.Reason == $"{ResourceKeys.Pro_ReasonLimitTemplates} 3 3"));
        await AssertNoAlertAsync();
    }

    [Fact]
    public async Task WidgetPresets_SaveWithoutPro_OpensProOverview()
    {
        var sut = CreateWidgetPresets();

        await sut.SaveCommand.ExecuteAsync(null);

        await _pro.Received(1).ShowAsync(Arg.Is<ProOverviewRequest>(r => r.Reason == $"{ResourceKeys.Pro_ReasonFeature} {ResourceKeys.Pro_FeatureQuickCapture}"));
        await AssertNoAlertAsync();
    }

    [Fact]
    public async Task WidgetPresets_ShowProOverviewCommand_OpensFromSettings()
    {
        var sut = CreateWidgetPresets();

        await sut.ShowProOverviewCommand.ExecuteAsync(null);

        await _pro.Received(1).ShowAsync(Arg.Is<ProOverviewRequest>(r => r.Source == ProOverviewSource.Settings));
    }

    private QuickExpenseWidgetPresetsViewModel CreateWidgetPresets()
    {
        var store = Substitute.For<IQuickExpenseWidgetPresetStore>();
        return new QuickExpenseWidgetPresetsViewModel(
            new LoadQuickExpenseWidgetPresetsUseCase(store, _license),
            new SaveQuickExpenseWidgetPresetsUseCase(store, _license),
            _loc,
            _dialog,
            Substitute.For<IFeedbackService>(),
            licenseService: _license,
            proOverview: _pro);
    }

    private AccountDetailViewModel CreateAccountDetail(IAccountRepository accounts, IProOverviewService? pro = null)
    {
        var transactions = Substitute.For<ITransactionRepository>();
        return new AccountDetailViewModel(
            new SaveAccountDetailUseCase(accounts, _license),
            new GetAccountByIdUseCase(accounts),
            new GetAccountBalancesUseCase(accounts, transactions),
            new ReconcileAccountBalanceUseCase(accounts, new GetAccountBalancesUseCase(accounts, transactions), new SaveAccountDetailUseCase(accounts)),
            Substitute.For<INavigationService>(),
            _loc,
            _dialog,
            Substitute.For<IFeedbackService>(),
            Substitute.For<IAppEvents>(),
            proOverview: pro);
    }

    private Task AssertNoAlertAsync()
        => _dialog.DidNotReceiveWithAnyArgs().ShowAlertAsync(default!, default!, default!);

    private static ILicenseService CreateGatedLicense()
    {
        var license = Substitute.For<ILicenseService>();
        license.Channel.Returns(DistributionChannel.Store);
        license.HasFeature(Arg.Any<AppFeature>()).Returns(false);
        license.When(l => l.EnsureFeature(Arg.Any<AppFeature>()))
            .Do(call => throw new FeatureGateException(call.ArgAt<AppFeature>(0), "gated"));
        license.CheckCreateLimit(Arg.Any<LimitedResource>(), Arg.Any<int>())
            .Returns(call =>
            {
                var resource = call.ArgAt<LimitedResource>(0);
                return new LimitCheckResult(false, call.ArgAt<int>(1), FreeTierLimits.GetMax(resource));
            });
        license.When(l => l.EnsureCanCreate(Arg.Any<LimitedResource>(), Arg.Any<int>()))
            .Do(call =>
            {
                var resource = call.ArgAt<LimitedResource>(0);
                var max = FreeTierLimits.GetMax(resource);
                throw new FeatureGateException(resource, call.ArgAt<int>(1), max, "limit");
            });
        return license;
    }

    private static ILocalizationService CreateLocalization()
    {
        var loc = Substitute.For<ILocalizationService>();
        loc.GetString(Arg.Any<string>()).Returns(call => call.ArgAt<string>(0));
        loc.GetString(Arg.Any<string>(), Arg.Any<object[]>()).Returns(call =>
            call.ArgAt<string>(0) + " " + string.Join(" ", call.ArgAt<object[]>(1)));
        return loc;
    }
}
