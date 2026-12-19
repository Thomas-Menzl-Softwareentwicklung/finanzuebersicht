using System.Globalization;
using Finanzuebersicht.Application.UseCases.Accounts;
using Finanzuebersicht.Application.UseCases.SparZiele;
using Finanzuebersicht.Application.UseCases.Transactions;
using Finanzuebersicht.Core.Services;
using Finanzuebersicht.Models;
using Finanzuebersicht.Navigation;
using Finanzuebersicht.Presentation.Services;
using Finanzuebersicht.ViewModels;

namespace Finanzuebersicht.Tests.ViewModels;

public class TransactionDetailViewModelTests
{
    [Fact]
    public async Task ApplyQueryAttributes_LoadsExistingTransactionById()
    {
        var transaction = new Transaction
        {
            Id = "tx-1",
            Titel = "Supermarkt",
            Betrag = 42.50m,
            KategorieId = "cat-1",
            AccountId = "acc-1",
            Typ = TransactionType.Ausgabe,
            Datum = new DateTime(2026, 3, 10),
            Verwendungszweck = "Wocheneinkauf"
        };
        var transactionRepository = Substitute.For<ITransactionRepository>();
        transactionRepository.GetAllTransactionsAsync(Arg.Any<CancellationToken>())
            .Returns([transaction]);

        var viewModel = CreateSut(out _, transactionRepository);
        viewModel.ApplyQueryAttributes(new Dictionary<string, object> { [NavigationQueryKeys.TransactionId] = "tx-1" });

        for (var i = 0; i < 50 && viewModel.Titel != "Supermarkt"; i++)
            await Task.Delay(10);

        Assert.Equal("Supermarkt", viewModel.Titel);
        Assert.Equal(42.50m.ToString("F2", CultureInfo.CurrentCulture), viewModel.BetragText);
        Assert.Equal(TransactionType.Ausgabe, viewModel.Typ);
        Assert.Equal("Wocheneinkauf", viewModel.Verwendungszweck);
    }

    [Fact]
    public async Task Save_WithMissingTitle_ShowsValidationDialog()
    {
        var viewModel = CreateSut(out var dialogService);
        viewModel.BetragText = "10";
        viewModel.Titel = "   ";
        viewModel.SelectedKategorie = new Category { Id = "cat-1", Name = "Essen" };

        await viewModel.SaveCommand.ExecuteAsync(null);

        await dialogService.Received(1).ShowAlertAsync(
            Arg.Any<string>(),
            Arg.Any<string>(),
            Arg.Any<string>());
    }

    [Fact]
    public async Task Save_WithValidData_PersistsAndNavigatesBack()
    {
        var transactionRepository = Substitute.For<ITransactionRepository>();
        transactionRepository.SaveTransactionAsync(Arg.Any<Transaction>()).Returns(Task.CompletedTask);

        var viewModel = CreateSut(out _, out var navigationService, transactionRepository);

        viewModel.BetragText = "25,50";
        viewModel.Titel = "Test";
        viewModel.SelectedKategorie = new Category { Id = "cat-1", Name = "Essen" };
        viewModel.SelectedAccount = new Account { Id = "acc-1", Name = "Giro" };

        await viewModel.SaveCommand.ExecuteAsync(null);

        await transactionRepository.Received(1).SaveTransactionAsync(NonNullArg.Is<Transaction>(t => t.Titel == "Test"));
        await navigationService.Received(1).GoBackAsync();
    }

    [Fact]
    public async Task OpenedForEdit_HasNoUnsavedChangesUntilEdited()
    {
        var viewModel = CreateSut(out _);
        await OpenForEditAsync(viewModel);

        Assert.False(viewModel.HasUnsavedChanges);

        viewModel.Titel = "Supermarkt Nord";

        Assert.True(viewModel.HasUnsavedChanges);
    }

    [Fact]
    public async Task ConfirmLeave_WithoutChanges_LeavesWithoutDialog()
    {
        var viewModel = CreateSut(out var dialogService);
        await OpenForEditAsync(viewModel);

        Assert.True(await viewModel.ConfirmLeaveAsync());
        await dialogService.DidNotReceive().ShowConfirmationAsync(
            Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>());
    }

    [Fact]
    public async Task ConfirmLeave_Discard_LeavesWithoutSaving()
    {
        var transactionRepository = Substitute.For<ITransactionRepository>();
        var viewModel = CreateSut(out var dialogService, transactionRepository);
        await OpenForEditAsync(viewModel);
        viewModel.Titel = "Geändert";
        dialogService.ShowConfirmationAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>())
            .Returns(false);

        Assert.True(await viewModel.ConfirmLeaveAsync());
        Assert.False(viewModel.HasUnsavedChanges);
        await transactionRepository.DidNotReceive().SaveTransactionAsync(Arg.Any<Transaction>());
    }

    [Fact]
    public async Task ConfirmLeave_Save_SavesAndLeaves()
    {
        var transactionRepository = Substitute.For<ITransactionRepository>();
        var viewModel = CreateSut(out var dialogService, out var navigationService, transactionRepository);
        await OpenForEditAsync(viewModel);
        viewModel.Titel = "Geändert";
        dialogService.ShowConfirmationAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>())
            .Returns(true);

        Assert.True(await viewModel.ConfirmLeaveAsync());
        await transactionRepository.Received(1).SaveTransactionAsync(NonNullArg.Is<Transaction>(t => t.Titel == "Geändert"));
        // The page navigates itself, so the view model must not go back a second time.
        await navigationService.DidNotReceive().GoBackAsync();
    }

    [Fact]
    public async Task ConfirmLeave_SaveFails_StaysOnPage()
    {
        var viewModel = CreateSut(out var dialogService);
        await OpenForEditAsync(viewModel);
        viewModel.Titel = "   ";
        dialogService.ShowConfirmationAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>())
            .Returns(true);

        Assert.False(await viewModel.ConfirmLeaveAsync());
        Assert.True(viewModel.HasUnsavedChanges);
    }

    private static async Task OpenForEditAsync(TransactionDetailViewModel viewModel)
    {
        viewModel.ApplyQueryAttributes(new Dictionary<string, object>
        {
            [NavigationQueryKeys.Transaction] = new Transaction
            {
                Id = "tx-1",
                Titel = "Supermarkt",
                Betrag = 42.50m,
                KategorieId = "cat-1",
                AccountId = "acc-1",
                Typ = TransactionType.Ausgabe,
                Datum = new DateTime(2026, 3, 10)
            }
        });

        for (var i = 0; i < 50 && viewModel.SelectedKategorie == null; i++)
            await Task.Delay(10);
        await Task.Delay(20);
    }

    private static TransactionDetailViewModel CreateSut(
        out IDialogService dialogService,
        ITransactionRepository? transactionRepository = null)
        => CreateSut(out dialogService, out _, transactionRepository);

    private static TransactionDetailViewModel CreateSut(
        out IDialogService dialogService,
        out INavigationService navigationService,
        ITransactionRepository? transactionRepository = null,
        Func<Task>? beforeCategories = null,
        ITransactionTemplateRepository? templateRepository = null)
    {
        var categoryRepository = Substitute.For<ICategoryRepository>();
        categoryRepository.GetCategoriesAsync().Returns(async _ =>
        {
            if (beforeCategories != null)
                await beforeCategories();
            return new List<Category>
            {
                new() { Id = "cat-1", Name = "Essen", SystemKey = Finanzuebersicht.Constants.SystemCategoryKeys.Sonstiges },
                new() { Id = "cat-2", Name = "Reisen" }
            };
        });

        var accountRepository = Substitute.For<IAccountRepository>();
        accountRepository.GetAccountsAsync().Returns(
        [
            new Account { Id = "acc-1", Name = "Giro", SystemKey = Finanzuebersicht.Constants.SystemAccountKeys.Default },
            new Account { Id = "acc-2", Name = "Sparkonto" }
        ]);

        transactionRepository ??= Substitute.For<ITransactionRepository>();
        transactionRepository.SaveTransactionAsync(Arg.Any<Transaction>()).Returns(Task.CompletedTask);
        transactionRepository.GetTransactionsAsync(Arg.Any<DateTime>(), Arg.Any<DateTime>())
            .Returns([]);

        var sparZielRepository = Substitute.For<ISparZielRepository>();
        sparZielRepository.GetSparZieleAsync().Returns([new SparZiel { Id = "goal-1", Titel = "Urlaub" }]);

        var saveUseCase = new SaveTransactionDetailUseCase(transactionRepository, accountRepository);

        dialogService = Substitute.For<IDialogService>();
        dialogService.ShowAlertAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>())
            .Returns(Task.CompletedTask);

        var navigationServiceSubstitute = Substitute.For<INavigationService>();
        navigationServiceSubstitute.GoBackAsync().Returns(Task.CompletedTask);
        navigationService = navigationServiceSubstitute;

        var localizationService = Substitute.For<ILocalizationService>();
        localizationService.GetString(Arg.Any<string>()).Returns(call => call.ArgNotNull<string>());
        localizationService.GetString(Arg.Any<string>(), Arg.Any<object[]>()).Returns(call => call.ArgNotNull<string>());

        var feedbackService = Substitute.For<IFeedbackService>();
        feedbackService.ShowSnackbarAsync(Arg.Any<string>()).Returns(Task.CompletedTask);

        var appEvents = Substitute.For<IAppEvents>();

        return new TransactionDetailViewModel(
            saveUseCase,
            new LoadTransactionDetailDataUseCase(categoryRepository, accountRepository),
            new GetTransactionByIdUseCase(transactionRepository),
            new LoadSparZieleUseCase(sparZielRepository, transactionRepository),
            new TransactionValidationService(),
            localizationService,
            navigationServiceSubstitute,
            dialogService,
            feedbackService,
            appEvents,
            loadTransactionTemplatesUseCase: templateRepository is null ? null : new LoadTransactionTemplatesUseCase(templateRepository),
            useTransactionTemplateUseCase: templateRepository is null ? null : new UseTransactionTemplateUseCase(templateRepository, SystemClock.Instance));
    }

    private static ITransactionTemplateRepository TemplateRepository(params TransactionTemplate[] templates)
    {
        var repository = Substitute.For<ITransactionTemplateRepository>();
        repository.GetTransactionTemplatesAsync().Returns([.. templates]);
        repository.SaveTransactionTemplateAsync(Arg.Any<TransactionTemplate>()).Returns(Task.CompletedTask);
        return repository;
    }

    private static TransactionTemplate Rent() => new()
    {
        Id = "tpl-1", Name = "Miete", Titel = "Miete Mai", Betrag = 850m, KategorieId = "cat-2",
        AccountId = "acc-2", Typ = TransactionType.Ausgabe, Verwendungszweck = "Wohnung"
    };

    [Fact]
    public async Task ResetForCreate_LoadsTemplatesForTheChips()
    {
        var viewModel = CreateSut(out _, out _, templateRepository: TemplateRepository(Rent()));

        await viewModel.ResetForCreateAsync();

        Assert.True(viewModel.HasTemplates);
        Assert.Equal("Miete", Assert.Single(viewModel.Templates).Name);
    }

    [Fact]
    public async Task ResetForCreate_WithoutTemplates_HidesTheChips()
    {
        var viewModel = CreateSut(out _, out _, templateRepository: TemplateRepository());

        await viewModel.ResetForCreateAsync();

        Assert.False(viewModel.HasTemplates);
    }

    [Fact]
    public async Task ApplyTemplate_FillsTheFormAndMarksTheTemplateUsed_WithoutSaving()
    {
        var transactionRepository = Substitute.For<ITransactionRepository>();
        var templates = TemplateRepository(Rent());
        var viewModel = CreateSut(out _, out _, transactionRepository, templateRepository: templates);
        await viewModel.ResetForCreateAsync();
        var template = viewModel.Templates[0];

        await viewModel.ApplyTemplateCommand.ExecuteAsync(template);
        for (var i = 0; i < 50 && viewModel.SelectedAccount?.Id != "acc-2"; i++)
            await Task.Delay(10);

        Assert.Equal(850m.ToString("F2", CultureInfo.CurrentCulture), viewModel.BetragText);
        Assert.Equal("Miete Mai", viewModel.Titel);
        Assert.Equal("Wohnung", viewModel.Verwendungszweck);
        Assert.Equal("cat-2", viewModel.SelectedKategorie?.Id);
        Assert.Equal("acc-2", viewModel.SelectedAccount?.Id);
        await templates.Received(1).SaveTransactionTemplateAsync(NonNullArg.Is<TransactionTemplate>(t => t.Id == "tpl-1" && t.UseCount == 1));
        await transactionRepository.DidNotReceive().SaveTransactionAsync(Arg.Any<Transaction>());
    }

    [Fact]
    public async Task LoadForEdit_HidesTemplateChips()
    {
        var viewModel = CreateSut(out _, out _, templateRepository: TemplateRepository(Rent()));
        await viewModel.ResetForCreateAsync();

        await viewModel.LoadForEditAsync(Booking("A", "cat-1"));

        Assert.False(viewModel.HasTemplates);
    }

    private static Transaction Booking(string id, string categoryId, string accountId = "acc-1", string? goalId = null) => new()
    {
        Id = id, Titel = id, Betrag = 10m, KategorieId = categoryId, AccountId = accountId, SparZielId = goalId,
        Typ = TransactionType.Ausgabe, Datum = new DateTime(2026, 3, 10)
    };

    [Fact]
    public async Task LoadForEdit_WhileLoading_ReportsNoChangesAndOffersNoForeignSelection()
    {
        TaskCompletionSource? gate = null;
        var viewModel = CreateSut(out _, out _, beforeCategories: () => gate?.Task ?? Task.CompletedTask);
        await viewModel.LoadForEditAsync(Booking("A", "cat-1"));

        gate = new TaskCompletionSource();
        var loadB = viewModel.LoadForEditAsync(Booking("B", "cat-2", goalId: "goal-1"));

        Assert.False(viewModel.HasUnsavedChanges);
        Assert.Null(viewModel.SelectedKategorie); // a save now must not put A's category on B

        gate.SetResult();
        await loadB;
        Assert.Equal("cat-2", viewModel.SelectedKategorie?.Id);
        Assert.Equal("goal-1", viewModel.SelectedSparZiel?.Id);
        Assert.False(viewModel.HasUnsavedChanges);
    }

    [Fact]
    public async Task LoadForEdit_OlderLoadFinishesLast_KeepsTheNewerBooking()
    {
        var gates = new Queue<TaskCompletionSource>();
        var first = new TaskCompletionSource();
        var second = new TaskCompletionSource();
        gates.Enqueue(first);
        gates.Enqueue(second);
        var viewModel = CreateSut(out _, out _, beforeCategories: () => gates.Dequeue().Task);

        var loadA = viewModel.LoadForEditAsync(Booking("A", "cat-1"));
        var loadB = viewModel.LoadForEditAsync(Booking("B", "cat-2", "acc-2"));
        second.SetResult();
        await loadB;
        first.SetResult();
        await loadA;

        Assert.Equal("B", viewModel.Titel);
        Assert.Equal("cat-2", viewModel.SelectedKategorie?.Id);
        Assert.Equal("acc-2", viewModel.SelectedAccount?.Id);
        Assert.False(viewModel.HasUnsavedChanges);
    }

    [Fact]
    public async Task OpenedForEdit_AfterPageDataWasLoaded_SelectsAccountAndGoalWithoutUnsavedChanges()
    {
        var viewModel = CreateSut(out _);
        await viewModel.LoadKategorienCommand.ExecuteAsync(null);

        viewModel.ApplyQueryAttributes(new Dictionary<string, object>
        {
            [NavigationQueryKeys.Transaction] = Booking("B", "cat-2", "acc-2", "goal-1")
        });
        await Task.Delay(50);

        Assert.Equal("cat-2", viewModel.SelectedKategorie?.Id);
        Assert.Equal("acc-2", viewModel.SelectedAccount?.Id);
        Assert.Equal("goal-1", viewModel.SelectedSparZiel?.Id);
        Assert.False(viewModel.HasUnsavedChanges);
    }

    [Fact]
    public async Task Save_AccountChangedInForm_IsStored()
    {
        var transactionRepository = Substitute.For<ITransactionRepository>();
        var viewModel = CreateSut(out _, transactionRepository);
        await OpenForEditAsync(viewModel);

        viewModel.SelectedAccount = viewModel.Accounts.Single(a => a.Id == "acc-2");
        Assert.True(await viewModel.TrySaveAsync());

        await transactionRepository.Received(1).SaveTransactionAsync(NonNullArg.Is<Transaction>(t => t.AccountId == "acc-2"));
    }

    [Fact]
    public async Task Reload_AfterSelectionPopupCloses_KeepsWhatTheUserPicked()
    {
        TaskCompletionSource? gate = null;
        var viewModel = CreateSut(out _, out _, beforeCategories: () => gate?.Task ?? Task.CompletedTask);
        await viewModel.LoadForEditAsync(Booking("A", "cat-1"));

        // On iPhone the page reappears when the popup closes and reloads while the choice arrives.
        gate = new TaskCompletionSource();
        var reload = viewModel.LoadKategorienCommand.ExecuteAsync(null);
        viewModel.SelectedKategorie = viewModel.Kategorien.Single(k => k.Id == "cat-2");
        viewModel.SelectedAccount = viewModel.Accounts.Single(a => a.Id == "acc-2");
        viewModel.SelectedSparZiel = viewModel.SparZiele.Single();
        gate.SetResult();
        await reload;

        Assert.Equal("cat-2", viewModel.SelectedKategorie?.Id);
        Assert.Equal("acc-2", viewModel.SelectedAccount?.Id);
        Assert.Equal("goal-1", viewModel.SelectedSparZiel?.Id);
        Assert.True(viewModel.HasUnsavedChanges);
    }
}
