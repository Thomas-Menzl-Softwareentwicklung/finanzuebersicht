using Finanzuebersicht.Application.UseCases.Accounts;
using Finanzuebersicht.Application.UseCases.Dashboard;
using Finanzuebersicht.Application.UseCases.RecurringTransactions;
using Finanzuebersicht.Application.UseCases.Transactions;
using Finanzuebersicht.Core.Services;
using Finanzuebersicht.Navigation;
using Finanzuebersicht.Models;
using Finanzuebersicht.Presentation.Services;
using Finanzuebersicht.Tests.TestHelpers;
using Finanzuebersicht.ViewModels;

namespace Finanzuebersicht.Tests.ViewModels;

public class DashboardViewModelTests
{
    [Fact]
    public void HasYearData_WhenJahrGruppenEmpty_ReturnsFalse()
    {
        var viewModel = CreateSut();

        Assert.False(viewModel.HasYearData);
    }

    [Fact]
    public void HasMonthData_WhenCollectionsEmpty_ReturnsFalse()
    {
        var viewModel = CreateSut();

        Assert.False(viewModel.HasMonthData);
    }

    [Fact]
    public async Task LoadDashboard_PopulatesKontenUebersichtForActiveAccounts()
    {
        var accountRepository = Substitute.For<IAccountRepository>();
        accountRepository.GetAccountsAsync().Returns(Task.FromResult(new List<Account>
        {
            new() { Id = "acc-1", Name = "Giro" },
            new() { Id = "acc-2", Name = "Sparkonto", IsArchived = true }
        }));

        var transactionRepository = Substitute.For<ITransactionRepository>();
        transactionRepository.GetTransactionsAsync(Arg.Any<DateTime>(), Arg.Any<DateTime>())
            .Returns(Task.FromResult(new List<Transaction>
            {
                new() { Typ = TransactionType.Einnahme, Betrag = 1000m, AccountId = "acc-1", KategorieId = "cat-1" },
                new() { Typ = TransactionType.Einnahme, Betrag = 500m, AccountId = "acc-2", KategorieId = "cat-1" }
            }));

        var viewModel = CreateSut(accountRepository, transactionRepository);

        await viewModel.LoadDashboardCommand.ExecuteAsync(null);

        Assert.True(viewModel.HasKontenUebersicht);
        Assert.Equal(1000m, viewModel.GesamtSaldo);
        Assert.Single(viewModel.KontenUebersicht);
        Assert.Equal("acc-1", viewModel.KontenUebersicht[0].AccountId);
    }

    [Fact]
    public async Task SelectKontoFromOverview_SetsAccountFilter()
    {
        var accountRepository = Substitute.For<IAccountRepository>();
        accountRepository.GetAccountsAsync().Returns(Task.FromResult(new List<Account>
        {
            new() { Id = "acc-1", Name = "Giro" },
            new() { Id = "acc-2", Name = "Tagesgeld", OpeningBalance = 2500m }
        }));

        var transactionRepository = Substitute.For<ITransactionRepository>();
        transactionRepository.GetTransactionsAsync(Arg.Any<DateTime>(), Arg.Any<DateTime>())
            .Returns(Task.FromResult(new List<Transaction>()));

        var viewModel = CreateSut(accountRepository, transactionRepository);
        await viewModel.LoadDashboardCommand.ExecuteAsync(null);

        var item = viewModel.KontenUebersicht.First(i => i.AccountId == "acc-2");
        await viewModel.SelectKontoFromOverviewCommand.ExecuteAsync(item);

        Assert.Equal("acc-2", viewModel.SelectedAccountId);
        Assert.Equal(2500m, viewModel.SelectedAccountSaldo);
    }

    [Fact]
    public async Task SelectKontoFromOverview_WithAccountFilter_OpensTransactionsOfThatAccount()
    {
        var accountRepository = Substitute.For<IAccountRepository>();
        accountRepository.GetAccountsAsync().Returns(Task.FromResult(new List<Account>
        {
            new() { Id = "acc-1", Name = "Giro" },
            new() { Id = "acc-2", Name = "Tagesgeld", OpeningBalance = 2500m }
        }));
        var transactionRepository = Substitute.For<ITransactionRepository>();
        transactionRepository.GetTransactionsAsync(Arg.Any<DateTime>(), Arg.Any<DateTime>())
            .Returns(Task.FromResult(new List<Transaction>()));
        var navigationService = Substitute.For<INavigationService>();
        var filter = new AccountFilterState();
        filter.Toggle("acc-1");

        var viewModel = CreateSut(accountRepository, transactionRepository, Substitute.For<ISettingsService>(),
            navigationService: navigationService, accountFilter: filter);
        await viewModel.LoadDashboardCommand.ExecuteAsync(null);

        var item = viewModel.KontenUebersicht.First(i => i.AccountId == "acc-2");
        await viewModel.SelectKontoFromOverviewCommand.ExecuteAsync(item);

        Assert.Equal(new[] { "acc-2" }, filter.AccountIds);
        await navigationService.Received(1).GoToAsync(Routes.TransactionsTab);
        // The dashboard's own account filter stays as it was.
        Assert.Null(viewModel.SelectedAccountId);
    }

    [Fact]
    public async Task LoadDashboard_PicksUpNewAccountInFilterAndKeepsSelection()
    {
        var accounts = new List<Account> { new() { Id = "acc-1", Name = "Giro" } };
        var accountRepository = Substitute.For<IAccountRepository>();
        accountRepository.GetAccountsAsync().Returns(_ => Task.FromResult(accounts.ToList()));
        var transactionRepository = Substitute.For<ITransactionRepository>();
        transactionRepository.GetTransactionsAsync(Arg.Any<DateTime>(), Arg.Any<DateTime>())
            .Returns(Task.FromResult(new List<Transaction>()));

        var viewModel = CreateSut(accountRepository, transactionRepository);
        await viewModel.LoadDashboardCommand.ExecuteAsync(null);
        viewModel.SelectedKontoFilterItem = viewModel.AvailableKonten.First(k => k.Id == "acc-1");
        await viewModel.LoadDashboardCommand.ExecuteAsync(null);

        accounts.Add(new Account { Id = "acc-2", Name = "Tagesgeld" });
        await viewModel.LoadDashboardCommand.ExecuteAsync(null);

        Assert.Contains(viewModel.AvailableKonten, k => k.Id == "acc-2");
        Assert.Equal("acc-1", viewModel.SelectedAccountId);
    }

    [Fact]
    public async Task SelectedKontoFilterItem_NotifiesHasSelectedAccountSaldo()
    {
        var accountRepository = Substitute.For<IAccountRepository>();
        accountRepository.GetAccountsAsync().Returns(Task.FromResult(new List<Account>
        {
            new() { Id = "acc-1", Name = "Giro", OpeningBalance = 100m }
        }));

        var transactionRepository = Substitute.For<ITransactionRepository>();
        transactionRepository.GetTransactionsAsync(Arg.Any<DateTime>(), Arg.Any<DateTime>())
            .Returns(Task.FromResult(new List<Transaction>()));

        var viewModel = CreateSut(accountRepository, transactionRepository);
        await viewModel.LoadDashboardCommand.ExecuteAsync(null);

        var notified = false;
        var notifiedTcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        viewModel.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(DashboardViewModel.HasSelectedAccountSaldo))
            {
                notified = true;
                notifiedTcs.TrySetResult(true);
            }
        };

        viewModel.SelectedKontoFilterItem = viewModel.AvailableKonten.First(k => k.Id == "acc-1");
        var completed = await Task.WhenAny(notifiedTcs.Task, Task.Delay(1000));
        Assert.Same(notifiedTcs.Task, completed);

        Assert.True(viewModel.HasSelectedAccountSaldo);
        Assert.True(notified);
    }

    [Fact]
    public async Task LoadDashboard_PopulatesCashflowPreview()
    {
        var accountRepository = Substitute.For<IAccountRepository>();
        accountRepository.GetAccountsAsync().Returns(Task.FromResult(new List<Account>()));

        var transactionRepository = Substitute.For<ITransactionRepository>();
        transactionRepository.GetTransactionsAsync(Arg.Any<DateTime>(), Arg.Any<DateTime>())
            .Returns(Task.FromResult(new List<Transaction>
            {
                new()
                {
                    Typ = TransactionType.Einnahme,
                    Betrag = 500m,
                    Datum = new DateTime(2026, 3, 20),
                    KategorieId = "cat-1",
                    Titel = "Gehalt"
                }
            }));

        var viewModel = CreateSut(accountRepository, transactionRepository);
        await viewModel.LoadDashboardCommand.ExecuteAsync(null);

        Assert.True(viewModel.HasCashflowPreview);
        Assert.Equal(500m, viewModel.CashflowProjectedIncome);
    }

    [Fact]
    public void ToggleBudgetSection_PersistsExpandedState()
    {
        var settings = Substitute.For<ISettingsService>();
        settings.Get(SettingsKeys.DashboardBudgetExpanded, "false").Returns("true");

        var viewModel = CreateSut(settings);
        Assert.True(viewModel.IsBudgetSectionExpanded);

        viewModel.ToggleBudgetSectionCommand.Execute(null);

        Assert.False(viewModel.IsBudgetSectionExpanded);
        settings.Received(1).Set(SettingsKeys.DashboardBudgetExpanded, "false");
    }

    [Fact]
    public async Task LoadDashboard_WhenTransactionHistoryExistsButMonthEmpty_KeepsNavigationVisible()
    {
        var accountRepository = Substitute.For<IAccountRepository>();
        accountRepository.GetAccountsAsync().Returns(Task.FromResult(new List<Account>
        {
            new() { Id = "acc-1", Name = "Giro" }
        }));

        var transactionRepository = Substitute.For<ITransactionRepository>();
        transactionRepository.GetTransactionsAsync(Arg.Any<DateTime>(), Arg.Any<DateTime>())
            .Returns(call =>
            {
                var from = call.ArgAt<DateTime>(0);
                if (from.Year == 2026 && from.Month == 8)
                {
                    return Task.FromResult(new List<Transaction>
                    {
                        new()
                        {
                            Typ = TransactionType.Ausgabe,
                            Betrag = 12m,
                            KategorieId = "cat-1",
                            AccountId = "acc-1",
                            Datum = new DateTime(2026, 8, 5)
                        }
                    });
                }

                return Task.FromResult(new List<Transaction>());
            });

        var viewModel = CreateSut(
            accountRepository,
            transactionRepository,
            Substitute.For<ISettingsService>(),
            new FixedClock(new DateTime(2026, 8, 6)));

        await viewModel.LoadDashboardCommand.ExecuteAsync(null);
        Assert.True(viewModel.HasAnyData);
        Assert.True(viewModel.HasMonthData);

        await viewModel.PreviousMonthCommand.ExecuteAsync(null);

        Assert.False(viewModel.HasMonthData);
        Assert.True(viewModel.HasAnyData);
        Assert.True(viewModel.ShowMonthView);
        Assert.Equal(new DateTime(2026, 7, 1), viewModel.AktuellerMonat);
    }

    [Fact]
    public async Task LoadDashboard_InMonthView_LoadsSixMonthTrend()
    {
        var accountRepository = Substitute.For<IAccountRepository>();
        accountRepository.GetAccountsAsync().Returns(Task.FromResult(new List<Account>()));
        var transactionRepository = Substitute.For<ITransactionRepository>();
        transactionRepository.GetTransactionsAsync(Arg.Any<DateTime>(), Arg.Any<DateTime>())
            .Returns(Task.FromResult(new List<Transaction>
            {
                new() { Typ = TransactionType.Ausgabe, Betrag = 40m, KategorieId = "cat-1", Datum = new DateTime(2026, 3, 3) }
            }));

        var viewModel = CreateSut(accountRepository, transactionRepository);

        await viewModel.LoadDashboardCommand.ExecuteAsync(null);

        Assert.NotNull(viewModel.Trend);
        Assert.True(viewModel.Trend!.IsVisible);
        Assert.Equal(6, viewModel.Trend.Bars.Count);
        Assert.Equal(3, viewModel.Trend.Bars[^1].Month);
    }

    [Fact]
    public async Task LoadDashboard_ShowsFreeToSpendCardOnlyForCurrentMonthView()
    {
        var clock = new FixedClock(new DateTime(2026, 3, 15));
        var budgetRepository = Substitute.For<IBudgetRepository>();
        budgetRepository.GetBudgetsAsync().Returns(new List<CategoryBudget> { new() { KategorieId = "cat-1", Betrag = 300m } });
        var transactionRepository = Substitute.For<ITransactionRepository>();
        transactionRepository.GetTransactionsAsync(Arg.Any<DateTime>(), Arg.Any<DateTime>())
            .Returns(Task.FromResult(new List<Transaction>()));
        var recurringRepository = Substitute.For<IRecurringTransactionRepository>();
        recurringRepository.GetRecurringTransactionsAsync().Returns(new List<RecurringTransaction>());
        var card = new FreeToSpendCardViewModel(
            new LoadFreeToSpendUseCase(budgetRepository, transactionRepository, recurringRepository, clock),
            Substitute.For<ILocalizationService>(),
            Substitute.For<INavigationService>());
        var accountRepository = Substitute.For<IAccountRepository>();
        accountRepository.GetAccountsAsync().Returns(Task.FromResult(new List<Account>()));
        var viewModel = CreateSut(accountRepository, transactionRepository, Substitute.For<ISettingsService>(),
            clock, freeToSpendCard: card);

        await viewModel.LoadDashboardCommand.ExecuteAsync(null);
        Assert.Same(card, viewModel.FreeToSpendCard);
        Assert.True(card.ShowCard);

        await viewModel.NextMonthCommand.ExecuteAsync(null);
        Assert.False(card.ShowCard);

        await viewModel.PreviousMonthCommand.ExecuteAsync(null);
        Assert.True(card.ShowCard);

        await viewModel.ZeigeJahrCommand.ExecuteAsync(null);
        Assert.False(card.ShowCard);
    }

    [Fact]
    public void SelectedPeriodIndex_SwitchesBetweenMonthAndYear_AndIgnoresNoSelection()
    {
        var viewModel = CreateSut();
        Assert.Equal(0, viewModel.SelectedPeriodIndex);

        var changes = new List<string?>();
        viewModel.PropertyChanged += (_, e) => changes.Add(e.PropertyName);
        viewModel.SelectedPeriodIndex = 1;

        Assert.True(viewModel.IsYearView);
        Assert.Equal(1, viewModel.SelectedPeriodIndex);
        Assert.Contains(nameof(viewModel.SelectedPeriodIndex), changes);

        viewModel.SelectedPeriodIndex = -1;
        Assert.True(viewModel.IsYearView);

        viewModel.SelectedPeriodIndex = 0;
        Assert.True(viewModel.IsMonthView);
    }

    private static DashboardViewModel CreateSut()
    {
        var accountRepository = Substitute.For<IAccountRepository>();
        accountRepository.GetAccountsAsync().Returns(Task.FromResult(new List<Account>()));
        var transactionRepository = Substitute.For<ITransactionRepository>();
        transactionRepository.GetTransactionsAsync(Arg.Any<DateTime>(), Arg.Any<DateTime>())
            .Returns(Task.FromResult(new List<Transaction>()));
        return CreateSut(accountRepository, transactionRepository);
    }

    private static DashboardViewModel CreateSut(
        IAccountRepository accountRepository,
        ITransactionRepository transactionRepository)
        => CreateSut(accountRepository, transactionRepository, Substitute.For<ISettingsService>());

    private static DashboardViewModel CreateSut(ISettingsService settingsService)
    {
        var accountRepository = Substitute.For<IAccountRepository>();
        accountRepository.GetAccountsAsync().Returns(Task.FromResult(new List<Account>()));
        var transactionRepository = Substitute.For<ITransactionRepository>();
        transactionRepository.GetTransactionsAsync(Arg.Any<DateTime>(), Arg.Any<DateTime>())
            .Returns(Task.FromResult(new List<Transaction>()));
        return CreateSut(accountRepository, transactionRepository, settingsService);
    }

    private static DashboardViewModel CreateSut(
        IAccountRepository accountRepository,
        ITransactionRepository transactionRepository,
        ISettingsService settingsService,
        Finanzuebersicht.Core.Services.IClock? clock = null,
        INavigationService? navigationService = null,
        AccountFilterState? accountFilter = null,
        FreeToSpendCardViewModel? freeToSpendCard = null,
        IAppEvents? appEvents = null,
        List<RecurringTransaction>? recurring = null)
    {
        var categoryRepository = Substitute.For<ICategoryRepository>();
        categoryRepository.GetCategoriesAsync().Returns(Task.FromResult(new List<Category>
        {
            new() { Id = "cat-1", Name = "Sonstiges", Color = "#999999", Icon = "📁" }
        }));

        var recurringTransactionRepository = Substitute.For<IRecurringTransactionRepository>();
        recurringTransactionRepository.GetRecurringTransactionsAsync()
            .Returns(_ => Task.FromResult(recurring ?? []));

        var budgetRepository = Substitute.For<IBudgetRepository>();
        budgetRepository.GetBudgetsAsync().Returns(Task.FromResult(new List<CategoryBudget>()));

        var localizationService = Substitute.For<ILocalizationService>();
        navigationService ??= Substitute.For<INavigationService>();
        var dialogService = Substitute.For<IDialogService>();
        dialogService.ShowConfirmationAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>()).Returns(true);
        var forecastService = Substitute.For<IForecastService>();
        forecastService.GetMovingAverageAsync(Arg.Any<int>(), Arg.Any<int>(), Arg.Any<int>(), Arg.Any<string?>())
            .Returns(Task.FromResult(new ForecastResult()));
        clock ??= new FixedClock(new DateTime(2026, 3, 15));

        var accountsCoordinator = new DashboardAccountsCoordinator(
            new GetAccountBalancesUseCase(accountRepository, transactionRepository),
            new LoadActiveAccountsUseCase(accountRepository),
            localizationService);
        var cashflowCoordinator = new DashboardCashflowPreviewCoordinator(
            new LoadCashflowOutlookUseCase(transactionRepository, recurringTransactionRepository, clock),
            localizationService);
        var dueRecurringCoordinator = new DashboardDueRecurringCoordinator(
            new GetDueRecurringWithHintsUseCase(recurringTransactionRepository),
            new BookDueRecurringInstanceUseCase(recurringTransactionRepository, transactionRepository, accountRepository),
            new SkipDueRecurringInstanceUseCase(new AddRecurringExceptionUseCase(recurringTransactionRepository)),
            dialogService,
            navigationService,
            localizationService,
            clock);
        var expandSettings = new DashboardExpandSettingsHelper(settingsService);

        return new DashboardViewModel(
            new LoadDashboardMonthUseCase(categoryRepository, transactionRepository, recurringTransactionRepository, budgetRepository),
            new LoadDashboardYearUseCase(transactionRepository, categoryRepository),
            new LoadForecastUseCase(forecastService),
            cashflowCoordinator,
            dueRecurringCoordinator,
            accountsCoordinator,
            expandSettings,
            new GetDefaultBudgetTotalUseCase(budgetRepository),
            new GetEarliestTransactionYearUseCase(transactionRepository),
            localizationService,
            navigationService,
            settingsService,
            dialogService,
            new QuickExpenseCaptureViewModel(
                new CaptureQuickExpenseUseCase(
                    transactionRepository,
                    accountRepository,
                    Substitute.For<IUncategorizedCategoryService>(),
                    new TransactionValidationService(),
                    clock),
                localizationService,
                dialogService,
                navigationService,
                Substitute.For<IFeedbackService>(),
                Substitute.For<IAppEvents>()),
            Substitute.For<IQuickExpenseCaptureSheetService>(),
            clock,
            accountFilter: accountFilter,
            trend: new DashboardTrendViewModel(new LoadMonthTrendUseCase(transactionRepository), localizationService),
            freeToSpendCard: freeToSpendCard,
            appEvents: appEvents);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task BookOrSkipDueRecurring_NotifiesDataChanged(bool book)
    {
        var accounts = Substitute.For<IAccountRepository>();
        accounts.GetAccountsAsync().Returns(new List<Account> { new() { Id = "acc-1", Name = "Giro" } });
        var transactions = Substitute.For<ITransactionRepository>();
        transactions.GetTransactionsAsync(Arg.Any<DateTime>(), Arg.Any<DateTime>()).Returns(new List<Transaction>());
        var rent = new RecurringTransaction
        {
            Id = "rent", Titel = "Miete", Betrag = 850m, AccountId = "acc-1", KategorieId = "cat-1", Aktiv = true,
            Startdatum = new DateTime(2026, 3, 15), Interval = RecurrenceInterval.Monthly
        };
        var events = Substitute.For<IAppEvents>();
        var sut = CreateSut(accounts, transactions, Substitute.For<ISettingsService>(), appEvents: events, recurring: [rent]);
        var item = new DueRecurringItem { Recurring = rent, InstanceDate = rent.Startdatum, DueDate = rent.Startdatum };

        await (book ? sut.BookDueRecurringCommand : sut.SkipDueRecurringCommand).ExecuteAsync(item);

        events.Received(1).NotifyDataChanged();
    }
}
