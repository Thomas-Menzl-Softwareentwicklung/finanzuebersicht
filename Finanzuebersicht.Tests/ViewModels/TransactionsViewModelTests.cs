using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Threading.Tasks;
using Finanzuebersicht.Application.UseCases.Accounts;
using Finanzuebersicht.Application.UseCases.Categories;
using Finanzuebersicht.Application.UseCases.Import;
using Finanzuebersicht.Application.UseCases.Transactions;
using Finanzuebersicht.Tests.Application.UseCases.Import;
using Finanzuebersicht.Application.UseCases.SparZiele;
using Finanzuebersicht.Core.Services;
using Finanzuebersicht.Models;
using Finanzuebersicht.Navigation;
using Finanzuebersicht.Presentation.Services;
using Finanzuebersicht.Resources.Strings;
using Finanzuebersicht.ViewModels;
using Microsoft.Extensions.Logging;

namespace Finanzuebersicht.Tests.ViewModels;

public class TransactionsViewModelTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task FilterUncategorized_SelectsCategoryWithoutExpandingFilterPanel(bool panelInitiallyOpen)
    {
        var categories = Substitute.For<ICategoryRepository>();
        categories.GetCategoriesAsync().Returns(Task.FromResult(new List<Category>()));
        var accounts = Substitute.For<IAccountRepository>();
        accounts.GetAccountsAsync().Returns(Task.FromResult(new List<Account>()));
        var transactions = Substitute.For<ITransactionRepository>();
        transactions.GetTransactionsAsync(Arg.Any<DateTime>(), Arg.Any<DateTime>())
            .Returns(Task.FromResult(new List<Transaction>()));
        var uncategorized = Substitute.For<IUncategorizedCategoryService>();
        uncategorized.FindIdAsync(Arg.Any<CancellationToken>()).Returns("cat-uncat");
        var viewModel = CreateSut(transactions, categories, transactions, categories, accounts, accounts,
            out _, out _, out _, out _, out _, out _, uncategorizedCategoryService: uncategorized);
        viewModel.IsFilterPanelOpen = panelInitiallyOpen;

        await viewModel.FilterUncategorizedCommand.ExecuteAsync(null);

        Assert.Equal("cat-uncat", viewModel.SelectedKategorieId);
        Assert.Equal("cat-uncat", viewModel.SelectedKategorieFilterItem?.Id);
        Assert.True(viewModel.IsSearchActive);
        Assert.False(viewModel.IsFilterPanelOpen);
    }

    [Fact]
    public async Task ClearSearch_ResetsAllFiltersAndReloads()
    {
        var transactionRepository = Substitute.For<ITransactionRepository>();
        transactionRepository.GetTransactionsAsync(Arg.Any<DateTime>(), Arg.Any<DateTime>())
            .Returns(Task.FromResult(new List<Transaction>()));

        var searchTransactionRepository = Substitute.For<ITransactionRepository>();
        searchTransactionRepository.GetTransactionsAsync(Arg.Any<DateTime>(), Arg.Any<DateTime>())
            .Returns(Task.FromResult(new List<Transaction>()));

        var categoryRepository = Substitute.For<ICategoryRepository>();
        categoryRepository.GetCategoriesAsync()
            .Returns(Task.FromResult(new List<Category>()));

        var accountRepository = Substitute.For<IAccountRepository>();
        accountRepository.GetAccountsAsync()
            .Returns(Task.FromResult(new List<Account>()));

        var searchCategoryRepository = Substitute.For<ICategoryRepository>();
        searchCategoryRepository.GetCategoriesAsync()
            .Returns(Task.FromResult(new List<Category>()));

        var searchAccountRepository = Substitute.For<IAccountRepository>();
        searchAccountRepository.GetAccountsAsync()
            .Returns(Task.FromResult(new List<Account>()));

        var viewModel = CreateSut(
            transactionRepository,
            categoryRepository,
            searchTransactionRepository,
            searchCategoryRepository,
            accountRepository,
            searchAccountRepository,
            out _,
            out _,
            out _,
            out _,
            out _,
            out _);

        viewModel.SearchText = "Suche";
        viewModel.SelectedKategorieId = "cat-1";
        viewModel.SelectedTypFilter = TransactionTypeFilter.Ausgabe;
        viewModel.IsDateFilterEnabled = true;
        viewModel.VonDatum = new DateTime(2026, 1, 1);
        viewModel.BisDatum = new DateTime(2026, 1, 31);
        viewModel.SearchErgebnisGruppen = new ObservableCollection<TransactionGroup>
        {
            new(new DateTime(2026, 1, 1), new[] { new Transaction { Id = "t1", Titel = "Test" } })
        };

        await viewModel.ClearSearchCommand.ExecuteAsync(null);

        Assert.Equal(string.Empty, viewModel.SearchText);
        Assert.Null(viewModel.SelectedKategorieId);
        Assert.Equal(TransactionTypeFilter.Alle, viewModel.SelectedTypFilter);
        Assert.False(viewModel.IsDateFilterEnabled);
        Assert.Null(viewModel.VonDatum);
        Assert.Null(viewModel.BisDatum);
        Assert.Empty(viewModel.SearchErgebnisGruppen);
        await transactionRepository.Received(1).GetTransactionsAsync(Arg.Any<DateTime>(), Arg.Any<DateTime>());
    }

    [Fact]
    public async Task EnterGesamtMode_ActivatesSearchPathAndLoadsAll()
    {
        var transactionRepository = Substitute.For<ITransactionRepository>();
        transactionRepository.GetTransactionsAsync(Arg.Any<DateTime>(), Arg.Any<DateTime>())
            .Returns(Task.FromResult(new List<Transaction>()));

        var searchTransactionRepository = Substitute.For<ITransactionRepository>();
        searchTransactionRepository.GetTransactionsAsync(Arg.Any<DateTime>(), Arg.Any<DateTime>())
            .Returns(Task.FromResult(new List<Transaction> { new() { Id = "t1", Titel = "Test" } }));

        var categoryRepository = Substitute.For<ICategoryRepository>();
        categoryRepository.GetCategoriesAsync()
            .Returns(Task.FromResult(new List<Category>()));

        var accountRepository = Substitute.For<IAccountRepository>();
        accountRepository.GetAccountsAsync()
            .Returns(Task.FromResult(new List<Account>()));

        var searchCategoryRepository = Substitute.For<ICategoryRepository>();
        searchCategoryRepository.GetCategoriesAsync()
            .Returns(Task.FromResult(new List<Category>()));

        var searchAccountRepository = Substitute.For<IAccountRepository>();
        searchAccountRepository.GetAccountsAsync()
            .Returns(Task.FromResult(new List<Account>()));

        var viewModel = CreateSut(
            transactionRepository,
            categoryRepository,
            searchTransactionRepository,
            searchCategoryRepository,
            accountRepository,
            searchAccountRepository,
            out _,
            out _,
            out _,
            out _,
            out _,
            out _);

        Assert.False(viewModel.IsSearchActive);

        await viewModel.EnterGesamtModeCommand.ExecuteAsync(null);

        Assert.True(viewModel.IsGesamtMode);
        Assert.True(viewModel.IsSearchActive);
        Assert.False(viewModel.IsMonthMode);
        await searchTransactionRepository.Received().GetTransactionsAsync(
            Arg.Is<DateTime>(d => d == DateTime.MinValue),
            Arg.Is<DateTime>(d => d == DateTime.MaxValue));
    }

    [Fact]
    public async Task DesktopTable_ShowsSearchResultsInGesamtMode_AndMonthAgainAfterClear()
    {
        var monthStart = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
        var transactionRepository = Substitute.For<ITransactionRepository>();
        transactionRepository.GetTransactionsAsync(Arg.Any<DateTime>(), Arg.Any<DateTime>())
            .Returns(_ => Task.FromResult(new List<Transaction>
            {
                new() { Id = "m1", Titel = "Monat", Datum = monthStart, Betrag = 5m },
            }));

        var searchTransactionRepository = Substitute.For<ITransactionRepository>();
        searchTransactionRepository.GetTransactionsAsync(Arg.Any<DateTime>(), Arg.Any<DateTime>())
            .Returns(_ => Task.FromResult(new List<Transaction>
            {
                new() { Id = "s1", Titel = "Alt", Datum = new DateTime(2024, 3, 1), Betrag = 10m },
                new() { Id = "s2", Titel = "Neu", Datum = monthStart, Betrag = 20m },
            }));

        var categoryRepository = Substitute.For<ICategoryRepository>();
        categoryRepository.GetCategoriesAsync().Returns(_ => Task.FromResult(new List<Category>()));
        var accountRepository = Substitute.For<IAccountRepository>();
        accountRepository.GetAccountsAsync().Returns(_ => Task.FromResult(new List<Account>()));

        var viewModel = CreateSut(
            transactionRepository,
            categoryRepository,
            searchTransactionRepository,
            categoryRepository,
            accountRepository,
            accountRepository,
            out _,
            out _,
            out _,
            out _,
            out _,
            out _);

        await viewModel.LoadTransaktionenCommand.ExecuteAsync(null);
        Assert.Equal(new[] { "m1" }, viewModel.DesktopRows.Select(r => r.Transaction.Id));

        await viewModel.EnterGesamtModeCommand.ExecuteAsync(null);

        Assert.Equal(new[] { "s2", "s1" }, viewModel.DesktopRows.Select(r => r.Transaction.Id));
        Assert.Equal(2, viewModel.DesktopGroups.Count); // one block per day, across years

        await viewModel.SelectRowCommand.ExecuteAsync(viewModel.DesktopRows.Single(r => r.Transaction.Id == "s1"));
        Assert.True(viewModel.IsInspectorEditing);

        await viewModel.ClearSearchCommand.ExecuteAsync(null);

        Assert.Equal(new[] { "m1" }, viewModel.DesktopRows.Select(r => r.Transaction.Id));
        Assert.Null(viewModel.SelectedRow);
    }

    [Fact]
    public async Task ClearSearch_ResetsIsGesamtMode()
    {
        var transactionRepository = Substitute.For<ITransactionRepository>();
        transactionRepository.GetTransactionsAsync(Arg.Any<DateTime>(), Arg.Any<DateTime>())
            .Returns(Task.FromResult(new List<Transaction>()));

        var searchTransactionRepository = Substitute.For<ITransactionRepository>();
        searchTransactionRepository.GetTransactionsAsync(Arg.Any<DateTime>(), Arg.Any<DateTime>())
            .Returns(Task.FromResult(new List<Transaction>()));

        var categoryRepository = Substitute.For<ICategoryRepository>();
        categoryRepository.GetCategoriesAsync()
            .Returns(Task.FromResult(new List<Category>()));

        var accountRepository = Substitute.For<IAccountRepository>();
        accountRepository.GetAccountsAsync()
            .Returns(Task.FromResult(new List<Account>()));

        var searchCategoryRepository = Substitute.For<ICategoryRepository>();
        searchCategoryRepository.GetCategoriesAsync()
            .Returns(Task.FromResult(new List<Category>()));

        var searchAccountRepository = Substitute.For<IAccountRepository>();
        searchAccountRepository.GetAccountsAsync()
            .Returns(Task.FromResult(new List<Account>()));

        var viewModel = CreateSut(
            transactionRepository,
            categoryRepository,
            searchTransactionRepository,
            searchCategoryRepository,
            accountRepository,
            searchAccountRepository,
            out _,
            out _,
            out _,
            out _,
            out _,
            out _);

        await viewModel.EnterGesamtModeCommand.ExecuteAsync(null);
        await viewModel.ClearSearchCommand.ExecuteAsync(null);

        Assert.False(viewModel.IsGesamtMode);
        Assert.True(viewModel.IsMonthMode);
    }

    [Fact]
    public async Task PreviousMonth_WhileGesamt_ExitsGesamtAndShowsMonth()
    {
        var transactionRepository = Substitute.For<ITransactionRepository>();
        transactionRepository.GetTransactionsAsync(Arg.Any<DateTime>(), Arg.Any<DateTime>())
            .Returns(Task.FromResult(new List<Transaction>()));

        var searchTransactionRepository = Substitute.For<ITransactionRepository>();
        searchTransactionRepository.GetTransactionsAsync(Arg.Any<DateTime>(), Arg.Any<DateTime>())
            .Returns(Task.FromResult(new List<Transaction>()));

        var categoryRepository = Substitute.For<ICategoryRepository>();
        categoryRepository.GetCategoriesAsync()
            .Returns(Task.FromResult(new List<Category>()));

        var accountRepository = Substitute.For<IAccountRepository>();
        accountRepository.GetAccountsAsync()
            .Returns(Task.FromResult(new List<Account>()));

        var searchCategoryRepository = Substitute.For<ICategoryRepository>();
        searchCategoryRepository.GetCategoriesAsync()
            .Returns(Task.FromResult(new List<Category>()));

        var searchAccountRepository = Substitute.For<IAccountRepository>();
        searchAccountRepository.GetAccountsAsync()
            .Returns(Task.FromResult(new List<Account>()));

        var viewModel = CreateSut(
            transactionRepository,
            categoryRepository,
            searchTransactionRepository,
            searchCategoryRepository,
            accountRepository,
            searchAccountRepository,
            out _,
            out _,
            out _,
            out _,
            out _,
            out _);

        var before = viewModel.AktuellerMonat;
        await viewModel.EnterGesamtModeCommand.ExecuteAsync(null);
        await viewModel.PreviousMonthCommand.ExecuteAsync(null);

        Assert.False(viewModel.IsGesamtMode);
        Assert.Equal(before.AddMonths(-1), viewModel.AktuellerMonat);
        Assert.True(viewModel.IsMonthMode);
    }

    [Fact]
    public async Task NextMonth_WhileCategoryFilterActive_ExitsToMonthModeAndClearsFilter()
    {
        var transactionRepository = Substitute.For<ITransactionRepository>();
        transactionRepository.GetTransactionsAsync(Arg.Any<DateTime>(), Arg.Any<DateTime>())
            .Returns(Task.FromResult(new List<Transaction>()));

        var searchTransactionRepository = Substitute.For<ITransactionRepository>();
        searchTransactionRepository.GetTransactionsAsync(Arg.Any<DateTime>(), Arg.Any<DateTime>())
            .Returns(Task.FromResult(new List<Transaction>()));

        var categoryRepository = Substitute.For<ICategoryRepository>();
        categoryRepository.GetCategoriesAsync()
            .Returns(Task.FromResult(new List<Category>()));

        var accountRepository = Substitute.For<IAccountRepository>();
        accountRepository.GetAccountsAsync()
            .Returns(Task.FromResult(new List<Account>()));

        var searchCategoryRepository = Substitute.For<ICategoryRepository>();
        searchCategoryRepository.GetCategoriesAsync()
            .Returns(Task.FromResult(new List<Category>()));

        var searchAccountRepository = Substitute.For<IAccountRepository>();
        searchAccountRepository.GetAccountsAsync()
            .Returns(Task.FromResult(new List<Account>()));

        var viewModel = CreateSut(
            transactionRepository,
            categoryRepository,
            searchTransactionRepository,
            searchCategoryRepository,
            accountRepository,
            searchAccountRepository,
            out _,
            out _,
            out _,
            out _,
            out _,
            out _);

        var before = viewModel.AktuellerMonat;
        viewModel.SelectedKategorieId = "cat-1";
        Assert.True(viewModel.IsSearchActive);

        await viewModel.NextMonthCommand.ExecuteAsync(null);

        Assert.Null(viewModel.SelectedKategorieId);
        Assert.False(viewModel.IsSearchActive);
        Assert.True(viewModel.IsMonthMode);
        Assert.Equal(before.AddMonths(1), viewModel.AktuellerMonat);
        await transactionRepository.Received().GetTransactionsAsync(Arg.Any<DateTime>(), Arg.Any<DateTime>());
    }

    [Fact]
    public async Task SelectCurrentMonthChip_ExitsGesamtAndClearsFilters()
    {
        var transactionRepository = Substitute.For<ITransactionRepository>();
        transactionRepository.GetTransactionsAsync(Arg.Any<DateTime>(), Arg.Any<DateTime>())
            .Returns(Task.FromResult(new List<Transaction>()));

        var searchTransactionRepository = Substitute.For<ITransactionRepository>();
        searchTransactionRepository.GetTransactionsAsync(Arg.Any<DateTime>(), Arg.Any<DateTime>())
            .Returns(Task.FromResult(new List<Transaction>()));

        var categoryRepository = Substitute.For<ICategoryRepository>();
        categoryRepository.GetCategoriesAsync()
            .Returns(Task.FromResult(new List<Category>()));

        var accountRepository = Substitute.For<IAccountRepository>();
        accountRepository.GetAccountsAsync()
            .Returns(Task.FromResult(new List<Account>()));

        var searchCategoryRepository = Substitute.For<ICategoryRepository>();
        searchCategoryRepository.GetCategoriesAsync()
            .Returns(Task.FromResult(new List<Category>()));

        var searchAccountRepository = Substitute.For<IAccountRepository>();
        searchAccountRepository.GetAccountsAsync()
            .Returns(Task.FromResult(new List<Account>()));

        var viewModel = CreateSut(
            transactionRepository,
            categoryRepository,
            searchTransactionRepository,
            searchCategoryRepository,
            accountRepository,
            searchAccountRepository,
            out _,
            out _,
            out _,
            out _,
            out _,
            out _);

        await viewModel.LoadTransaktionenCommand.ExecuteAsync(null);
        viewModel.SelectedKategorieId = "cat-1";
        viewModel.SelectedKategorieFilterItem = new KategorieFilterItem("cat-1", "Test Kategorie");
        await viewModel.EnterGesamtModeCommand.ExecuteAsync(null);
        viewModel.SearchText = "Miete";

        await viewModel.SelectCurrentMonthChipCommand.ExecuteAsync(null);

        Assert.False(viewModel.IsGesamtMode);
        Assert.Null(viewModel.SelectedKategorieId);
        Assert.Equal(string.Empty, viewModel.SearchText);
        Assert.False(viewModel.IsSearchActive);
        Assert.True(viewModel.IsMonthMode);
    }

    [Fact]
    public async Task SelectCurrentMonthChip_WhenGesamtOnly_ShowsMonthMode()
    {
        var transactionRepository = Substitute.For<ITransactionRepository>();
        transactionRepository.GetTransactionsAsync(Arg.Any<DateTime>(), Arg.Any<DateTime>())
            .Returns(Task.FromResult(new List<Transaction>()));

        var searchTransactionRepository = Substitute.For<ITransactionRepository>();
        searchTransactionRepository.GetTransactionsAsync(Arg.Any<DateTime>(), Arg.Any<DateTime>())
            .Returns(Task.FromResult(new List<Transaction>()));

        var categoryRepository = Substitute.For<ICategoryRepository>();
        categoryRepository.GetCategoriesAsync()
            .Returns(Task.FromResult(new List<Category>()));

        var accountRepository = Substitute.For<IAccountRepository>();
        accountRepository.GetAccountsAsync()
            .Returns(Task.FromResult(new List<Account>()));

        var searchCategoryRepository = Substitute.For<ICategoryRepository>();
        searchCategoryRepository.GetCategoriesAsync()
            .Returns(Task.FromResult(new List<Category>()));

        var searchAccountRepository = Substitute.For<IAccountRepository>();
        searchAccountRepository.GetAccountsAsync()
            .Returns(Task.FromResult(new List<Account>()));

        var viewModel = CreateSut(
            transactionRepository,
            categoryRepository,
            searchTransactionRepository,
            searchCategoryRepository,
            accountRepository,
            searchAccountRepository,
            out _,
            out _,
            out _,
            out _,
            out _,
            out _);

        await viewModel.EnterGesamtModeCommand.ExecuteAsync(null);

        await viewModel.SelectCurrentMonthChipCommand.ExecuteAsync(null);

        Assert.False(viewModel.IsGesamtMode);
        Assert.True(viewModel.IsMonthMode);
        Assert.False(viewModel.IsSearchActive);
        await transactionRepository.Received().GetTransactionsAsync(Arg.Any<DateTime>(), Arg.Any<DateTime>());
    }

    [Fact]
    public async Task LoadTransaktionen_WhenAlreadyLoading_QueuesSecondLoad()
    {
        var started = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var finish = new TaskCompletionSource<List<Transaction>>(TaskCreationOptions.RunContinuationsAsynchronously);

        var transactionRepository = Substitute.For<ITransactionRepository>();
        transactionRepository.GetTransactionsAsync(Arg.Any<DateTime>(), Arg.Any<DateTime>())
            .Returns(_ =>
            {
                started.TrySetResult(true);
                return finish.Task;
            });

        var searchTransactionRepository = Substitute.For<ITransactionRepository>();
        searchTransactionRepository.GetTransactionsAsync(Arg.Any<DateTime>(), Arg.Any<DateTime>())
            .Returns(Task.FromResult(new List<Transaction>()));

        var categoryRepository = Substitute.For<ICategoryRepository>();
        categoryRepository.GetCategoriesAsync()
            .Returns(Task.FromResult(new List<Category>()));

        var accountRepository = Substitute.For<IAccountRepository>();
        accountRepository.GetAccountsAsync()
            .Returns(Task.FromResult(new List<Account>()));

        var searchCategoryRepository = Substitute.For<ICategoryRepository>();
        searchCategoryRepository.GetCategoriesAsync()
            .Returns(Task.FromResult(new List<Category>()));

        var searchAccountRepository = Substitute.For<IAccountRepository>();
        searchAccountRepository.GetAccountsAsync()
            .Returns(Task.FromResult(new List<Account>()));

        var viewModel = CreateSut(
            transactionRepository,
            categoryRepository,
            searchTransactionRepository,
            searchCategoryRepository,
            accountRepository,
            searchAccountRepository,
            out _,
            out _,
            out _,
            out _,
            out _,
            out _);

        var firstLoad = viewModel.LoadTransaktionenCommand.ExecuteAsync(null);
        await started.Task;

        var secondLoad = viewModel.LoadTransaktionenCommand.ExecuteAsync(null);

        finish.SetResult(new List<Transaction>());

        await Task.WhenAll(firstLoad, secondLoad);

        // Second call while loading is queued and runs after the first completes.
        await transactionRepository.Received(2).GetTransactionsAsync(Arg.Any<DateTime>(), Arg.Any<DateTime>());
    }

    [Fact]
    public async Task DesktopTable_SortsByHeaderAndKeepsSelectionAcrossReload()
    {
        var monthStart = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
        var transactions = new List<Transaction>
        {
            new() { Id = "t-rewe", Titel = "Rewe", Betrag = 58m, Typ = TransactionType.Ausgabe, Datum = monthStart.AddDays(2) },
            new() { Id = "t-aldi", Titel = "Aldi", Betrag = 312m, Typ = TransactionType.Ausgabe, Datum = monthStart },
            new() { Id = "t-gehalt", Titel = "Gehalt", Betrag = 4000m, Typ = TransactionType.Einnahme, Datum = monthStart.AddDays(1) },
        };

        var transactionRepository = Substitute.For<ITransactionRepository>();
        transactionRepository.GetTransactionsAsync(Arg.Any<DateTime>(), Arg.Any<DateTime>())
            .Returns(_ => Task.FromResult(new List<Transaction>(transactions)));
        var categoryRepository = Substitute.For<ICategoryRepository>();
        categoryRepository.GetCategoriesAsync().Returns(Task.FromResult(new List<Category>()));
        var accountRepository = Substitute.For<IAccountRepository>();
        accountRepository.GetAccountsAsync().Returns(Task.FromResult(new List<Account>()));

        var viewModel = CreateSut(
            transactionRepository,
            categoryRepository,
            Substitute.For<ITransactionRepository>(),
            categoryRepository,
            accountRepository,
            accountRepository,
            out _,
            out _,
            out _,
            out _,
            out _,
            out _);

        await viewModel.LoadTransaktionenCommand.ExecuteAsync(null);

        // Default: newest first
        Assert.Equal(new[] { "t-rewe", "t-gehalt", "t-aldi" }, viewModel.DesktopRows.Select(r => r.Transaction.Id));
        Assert.Equal("▼", viewModel.DatumSortIndicator);
        Assert.Equal(3, viewModel.DesktopGroups.Count); // one block per day


        viewModel.SortByCommand.Execute("Titel");
        Assert.Equal(new[] { "t-aldi", "t-gehalt", "t-rewe" }, viewModel.DesktopRows.Select(r => r.Transaction.Id));
        Assert.Equal("▲", viewModel.TitelSortIndicator);
        Assert.Equal(string.Empty, viewModel.DatumSortIndicator);
        Assert.False(Assert.Single(viewModel.DesktopGroups).HasKopf); // flat when not sorted by date

        viewModel.SortByCommand.Execute("Titel");
        Assert.Equal(new[] { "t-rewe", "t-gehalt", "t-aldi" }, viewModel.DesktopRows.Select(r => r.Transaction.Id));

        var gehalt = viewModel.DesktopRows.Single(r => r.Transaction.Id == "t-gehalt");
        await viewModel.SelectRowCommand.ExecuteAsync(gehalt);
        Assert.True(gehalt.IsSelected);

        var rewe = viewModel.DesktopRows.Single(r => r.Transaction.Id == "t-rewe");
        await viewModel.SelectRowCommand.ExecuteAsync(rewe);
        Assert.False(gehalt.IsSelected);
        Assert.True(rewe.IsSelected);

        // Reload builds new rows: sort order and the selected transaction survive.
        await viewModel.LoadTransaktionenCommand.ExecuteAsync(null);
        Assert.Equal(new[] { "t-rewe", "t-gehalt", "t-aldi" }, viewModel.DesktopRows.Select(r => r.Transaction.Id));
        Assert.Equal("t-rewe", viewModel.SelectedRow?.Transaction.Id);
        Assert.True(viewModel.SelectedRow!.IsSelected);
        Assert.Single(viewModel.DesktopRows, r => r.IsSelected);
    }

    private static (TransactionsViewModel Vm, ITransactionRepository SaveRepository, List<Transaction> Data) CreateInspectorSut()
        => CreateInspectorSut(out _);

    private static (TransactionsViewModel Vm, ITransactionRepository SaveRepository, List<Transaction> Data) CreateInspectorSut(
        out IDialogService dialogService, AccountFilterState? accountFilter = null)
    {
        var monthStart = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
        var data = new List<Transaction>
        {
            new() { Id = "t-rewe", Titel = "Rewe", Betrag = 58m, Typ = TransactionType.Ausgabe, Datum = monthStart.AddDays(2), KategorieId = "cat-food" },
            new() { Id = "t-move", Titel = "Umbuchung", Betrag = 100m, Typ = TransactionType.Ausgabe, Datum = monthStart.AddDays(1), IsTransfer = true, TransferGroupId = "g1" },
            new() { Id = "t-kino", Titel = "Kino", Betrag = 24m, Typ = TransactionType.Ausgabe, Datum = monthStart, KategorieId = "cat-ent", AccountId = "acc-cc" },
        };

        var transactionRepository = Substitute.For<ITransactionRepository>();
        transactionRepository.GetTransactionsAsync(Arg.Any<DateTime>(), Arg.Any<DateTime>())
            .Returns(_ => Task.FromResult(new List<Transaction>(data)));
        var categoryRepository = Substitute.For<ICategoryRepository>();
        categoryRepository.GetCategoriesAsync().Returns(_ => Task.FromResult(new List<Category>
        {
            new() { Id = "cat-food", Name = "Lebensmittel" },
            new() { Id = "cat-ent", Name = "Unterhaltung" },
        }));
        var accountRepository = Substitute.For<IAccountRepository>();
        accountRepository.GetAccountsAsync().Returns(_ => Task.FromResult(new List<Account>
        {
            new() { Id = "acc-cc", Name = "Kreditkarte" },
        }));
        var saveRepository = Substitute.For<ITransactionRepository>();
        saveRepository.SaveTransactionAsync(Arg.Any<Transaction>()).Returns(Task.CompletedTask);

        var vm = CreateSut(
            transactionRepository,
            categoryRepository,
            Substitute.For<ITransactionRepository>(),
            categoryRepository,
            accountRepository,
            accountRepository,
            out dialogService,
            out _,
            out _,
            out _,
            out _,
            out _,
            saveRepository,
            accountFilter: accountFilter);
        return (vm, saveRepository, data);
    }

    [Fact]
    public async Task Inspector_EmptyUntilRowSelected_ThenShowsTransaction()
    {
        var (vm, _, _) = CreateInspectorSut();
        await vm.LoadTransaktionenCommand.ExecuteAsync(null);

        Assert.True(vm.IsInspectorEmpty);
        Assert.False(vm.SaveInspectorCommand.CanExecute(null));

        await vm.SelectRowCommand.ExecuteAsync(vm.DesktopRows.Single(r => r.Transaction.Id == "t-rewe"));
        await vm.RevertInspectorCommand.ExecuteAsync(null); // awaits the form fill

        Assert.True(vm.IsInspectorEditing);
        Assert.False(vm.IsInspectorEmpty);
        Assert.True(vm.SaveInspectorCommand.CanExecute(null));
        Assert.Equal("Rewe", vm.Inspector!.Titel);
        Assert.Equal("cat-food", vm.Inspector.SelectedKategorie?.Id);
    }

    [Fact]
    public async Task Inspector_TransferSelected_ShowsHintAndCannotSave()
    {
        var (vm, _, _) = CreateInspectorSut();
        await vm.LoadTransaktionenCommand.ExecuteAsync(null);

        await vm.SelectRowCommand.ExecuteAsync(vm.DesktopRows.Single(r => r.Transaction.Id == "t-move"));

        Assert.True(vm.IsInspectorTransfer);
        Assert.False(vm.IsInspectorEditing);
        Assert.False(vm.SaveInspectorCommand.CanExecute(null));
        Assert.True(vm.DeleteSelectedCommand.CanExecute(null));
    }

    [Fact]
    public async Task Inspector_Save_StoresEditsAndKeepsSelection()
    {
        var (vm, saveRepository, _) = CreateInspectorSut();
        await vm.LoadTransaktionenCommand.ExecuteAsync(null);
        await vm.SelectRowCommand.ExecuteAsync(vm.DesktopRows.Single(r => r.Transaction.Id == "t-rewe"));
        await vm.RevertInspectorCommand.ExecuteAsync(null);

        vm.Inspector!.Titel = "Rewe Markt";
        await vm.SaveInspectorCommand.ExecuteAsync(null);

        await saveRepository.Received(1).SaveTransactionAsync(Arg.Is<Transaction>(t => t.Id == "t-rewe" && t.Titel == "Rewe Markt"));
        Assert.Equal("t-rewe", vm.SelectedRow?.Transaction.Id);
        Assert.True(vm.IsInspectorEditing);
    }

    [Fact]
    public async Task Inspector_Revert_RestoresStoredValues()
    {
        var (vm, saveRepository, _) = CreateInspectorSut();
        await vm.LoadTransaktionenCommand.ExecuteAsync(null);
        await vm.SelectRowCommand.ExecuteAsync(vm.DesktopRows.Single(r => r.Transaction.Id == "t-rewe"));
        await vm.RevertInspectorCommand.ExecuteAsync(null);

        vm.Inspector!.Titel = "Tippfehler";
        await vm.RevertInspectorCommand.ExecuteAsync(null);

        Assert.Equal("Rewe", vm.Inspector.Titel);
        await saveRepository.DidNotReceive().SaveTransactionAsync(Arg.Any<Transaction>());
    }

    [Fact]
    public async Task Inspector_ReloadWithoutSelectedTransaction_ClearsSelection()
    {
        var (vm, _, data) = CreateInspectorSut();
        await vm.LoadTransaktionenCommand.ExecuteAsync(null);
        await vm.SelectRowCommand.ExecuteAsync(vm.DesktopRows.Single(r => r.Transaction.Id == "t-rewe"));

        data.RemoveAll(t => t.Id == "t-rewe");
        await vm.LoadTransaktionenCommand.ExecuteAsync(null);

        Assert.Null(vm.SelectedRow);
        Assert.True(vm.IsInspectorEmpty);
    }

    [Fact]
    public async Task Inspector_SwitchRowWithoutChanges_DoesNotAsk()
    {
        var (vm, _, _) = CreateInspectorSut(out var dialog);
        await vm.LoadTransaktionenCommand.ExecuteAsync(null);
        await vm.SelectRowCommand.ExecuteAsync(vm.DesktopRows.Single(r => r.Transaction.Id == "t-rewe"));

        await vm.SelectRowCommand.ExecuteAsync(vm.DesktopRows.Single(r => r.Transaction.Id == "t-kino"));

        await dialog.DidNotReceive().ShowConfirmationAsync(
            ResourceKeys.Dlg_UngespeicherteAenderungen, Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>());
        Assert.Equal("t-kino", vm.SelectedRow?.Transaction.Id);
        Assert.Equal("Kino", vm.Inspector!.Titel);
    }

    [Fact]
    public async Task Inspector_SwitchRowWithChanges_Discard_LeavesTransactionUnchanged()
    {
        var (vm, saveRepository, _) = CreateInspectorSut(out var dialog);
        await vm.LoadTransaktionenCommand.ExecuteAsync(null);
        await vm.SelectRowCommand.ExecuteAsync(vm.DesktopRows.Single(r => r.Transaction.Id == "t-rewe"));
        vm.Inspector!.Titel = "Rewe geändert";
        dialog.ShowConfirmationAsync(ResourceKeys.Dlg_UngespeicherteAenderungen, Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>())
            .Returns(Task.FromResult(false));

        await vm.SelectRowCommand.ExecuteAsync(vm.DesktopRows.Single(r => r.Transaction.Id == "t-kino"));

        await dialog.Received(1).ShowConfirmationAsync(
            ResourceKeys.Dlg_UngespeicherteAenderungen, Arg.Any<string>(), ResourceKeys.Btn_Speichern, ResourceKeys.Btn_Verwerfen);
        await saveRepository.DidNotReceive().SaveTransactionAsync(Arg.Any<Transaction>());
        Assert.Equal("t-kino", vm.SelectedRow?.Transaction.Id);
        Assert.Equal("Kino", vm.Inspector.Titel);
    }

    [Fact]
    public async Task Inspector_SwitchRowWithChanges_Save_StoresThenSelectsNewRow()
    {
        var (vm, saveRepository, _) = CreateInspectorSut(out var dialog);
        await vm.LoadTransaktionenCommand.ExecuteAsync(null);
        await vm.SelectRowCommand.ExecuteAsync(vm.DesktopRows.Single(r => r.Transaction.Id == "t-rewe"));
        vm.Inspector!.Titel = "Rewe geändert";
        dialog.ShowConfirmationAsync(ResourceKeys.Dlg_UngespeicherteAenderungen, Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>())
            .Returns(Task.FromResult(true));

        await vm.SelectRowCommand.ExecuteAsync(vm.DesktopRows.Single(r => r.Transaction.Id == "t-kino"));

        await saveRepository.Received(1).SaveTransactionAsync(Arg.Is<Transaction>(t => t.Id == "t-rewe" && t.Titel == "Rewe geändert"));
        Assert.Equal("t-kino", vm.SelectedRow?.Transaction.Id);
        Assert.True(vm.SelectedRow!.IsSelected);
        Assert.Single(vm.DesktopRows, r => r.IsSelected);
    }

    [Fact]
    public async Task Inspector_AfterSave_NoLongerDirty()
    {
        var (vm, _, _) = CreateInspectorSut(out var dialog);
        await vm.LoadTransaktionenCommand.ExecuteAsync(null);
        await vm.SelectRowCommand.ExecuteAsync(vm.DesktopRows.Single(r => r.Transaction.Id == "t-rewe"));
        vm.Inspector!.Titel = "Rewe Markt";
        Assert.True(vm.Inspector.HasUnsavedChanges);

        await vm.SaveInspectorCommand.ExecuteAsync(null);

        Assert.False(vm.Inspector.HasUnsavedChanges);
    }

    [Fact]
    public async Task AccountFilter_FromSidebar_ShowsOnlyThatAccount_AndClears()
    {
        var filter = new AccountFilterState();
        var (vm, _, _) = CreateInspectorSut(out _, filter);
        await vm.LoadTransaktionenCommand.ExecuteAsync(null);
        Assert.Equal(3, vm.DesktopRows.Count);
        Assert.False(vm.HasAccountFilter);

        filter.Toggle("acc-cc");
        await vm.LoadTransaktionenCommand.ExecuteAsync(null); // settle the reload the change started

        Assert.True(vm.HasAccountFilter);
        Assert.Equal(new[] { "t-kino" }, vm.DesktopRows.Select(r => r.Transaction.Id));

        vm.ClearAccountFilterCommand.Execute(null);
        await vm.LoadTransaktionenCommand.ExecuteAsync(null);

        Assert.False(vm.HasAccountFilter);
        Assert.Equal(3, vm.DesktopRows.Count);
    }

    [Fact]
    public async Task DeleteTransaktion_WhenConfirmed_CallsDeleteUseCase()
    {
        var deleteRepository = Substitute.For<ITransactionRepository>();
        deleteRepository.DeleteTransactionAsync(Arg.Any<string>()).Returns(Task.CompletedTask);

        var viewModel = CreateSut(
            Substitute.For<ITransactionRepository>(),
            Substitute.For<ICategoryRepository>(),
            Substitute.For<ITransactionRepository>(),
            Substitute.For<ICategoryRepository>(),
            Substitute.For<IAccountRepository>(),
            Substitute.For<IAccountRepository>(),
            out var dialogService,
            out _,
            out _,
            out _,
            out _,
            out _,
            deleteRepository);

        dialogService.ShowConfirmationAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>())
            .Returns(Task.FromResult(true));

        var transaction = new Transaction { Id = "tx-1", Titel = "Miete" };

        await viewModel.DeleteTransaktionCommand.ExecuteAsync(transaction);

        await deleteRepository.Received(1).DeleteTransactionAsync("tx-1");
    }

    [Fact]
    public async Task DeleteTransaktion_WhenNotConfirmed_DoesNotCallDeleteUseCase()
    {
        var deleteRepository = Substitute.For<ITransactionRepository>();

        var viewModel = CreateSut(
            Substitute.For<ITransactionRepository>(),
            Substitute.For<ICategoryRepository>(),
            Substitute.For<ITransactionRepository>(),
            Substitute.For<ICategoryRepository>(),
            Substitute.For<IAccountRepository>(),
            Substitute.For<IAccountRepository>(),
            out var dialogService,
            out _,
            out _,
            out _,
            out _,
            out _,
            deleteRepository);

        dialogService.ShowConfirmationAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>())
            .Returns(Task.FromResult(false));

        var transaction = new Transaction { Id = "tx-1", Titel = "Miete" };

        await viewModel.DeleteTransaktionCommand.ExecuteAsync(transaction);

        await deleteRepository.DidNotReceive().DeleteTransactionAsync(Arg.Any<string>());
    }

    [Fact]
    public async Task DeleteTransaktion_WhenTransfer_DeletesWholeGroup()
    {
        var deleteRepository = Substitute.For<ITransactionRepository>();
        deleteRepository.DeleteTransferGroupAsync(Arg.Any<string>()).Returns(Task.CompletedTask);
        deleteRepository.GetTransactionsAsync(Arg.Any<DateTime>(), Arg.Any<DateTime>())
            .Returns(Task.FromResult(new List<Transaction>()));

        var viewModel = CreateSut(
            deleteRepository,
            Substitute.For<ICategoryRepository>(),
            Substitute.For<ITransactionRepository>(),
            Substitute.For<ICategoryRepository>(),
            Substitute.For<IAccountRepository>(),
            Substitute.For<IAccountRepository>(),
            out var dialogService,
            out _,
            out _,
            out _,
            out _,
            out _,
            deleteRepository);

        dialogService.ShowConfirmationAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>())
            .Returns(Task.FromResult(true));

        var transaction = new Transaction { Id = "tx-1", Titel = "Umbuchung", IsTransfer = true, TransferGroupId = "grp-1" };

        await viewModel.DeleteTransaktionCommand.ExecuteAsync(transaction);

        await deleteRepository.Received(1).DeleteTransferGroupAsync("grp-1");
    }

    [Fact]
    public async Task ImportCsv_NavigatesToPreviewRoute()
    {
        var importRepository = Substitute.For<ITransactionRepository>();
        importRepository.GetTransactionsAsync(Arg.Any<DateTime>(), Arg.Any<DateTime>())
            .Returns(Task.FromResult(new List<Transaction>()));

        var importCategoryRepository = Substitute.For<ICategoryRepository>();
        importCategoryRepository.GetCategoriesAsync()
            .Returns(Task.FromResult(new List<Category>()));

        var importAccountRepository = Substitute.For<IAccountRepository>();
        importAccountRepository.GetAccountsAsync()
            .Returns(Task.FromResult(new List<Account>()));

        var importLogger = Substitute.For<ILogger<CsvImportOrchestrator>>();
        var orchestrator = new CsvImportOrchestrator(
            importRepository,
            importLogger,
            importCategoryRepository,
            null,
            importAccountRepository,
            new UncategorizedCategoryService(importCategoryRepository));
        var profileStore = new InMemoryCsvImportProfileStore();
        var prepareUseCase = new PrepareCsvImportUseCase(profileStore, orchestrator);

        var dkbBytes = File.ReadAllBytes(Path.Combine(
            Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..")),
            "Finanzuebersicht.Tests", "Services", "test_dkb_sample.csv"));
        var pickedFile = new PickFileResult("test.csv", () => Task.FromResult<Stream>(new MemoryStream(dkbBytes)));
        var filePicker = Substitute.For<IFilePicker>();
        filePicker.PickAsync().Returns(Task.FromResult<PickFileResult?>(pickedFile));

        var importSessionStore = new ImportSessionStore();

        var viewModel = CreateSut(
            Substitute.For<ITransactionRepository>(),
            Substitute.For<ICategoryRepository>(),
            Substitute.For<ITransactionRepository>(),
            Substitute.For<ICategoryRepository>(),
            Substitute.For<IAccountRepository>(),
            Substitute.For<IAccountRepository>(),
            out _,
            out _,
            out _,
            out var navigationService,
            out _,
            out _,
            filePicker: filePicker,
            prepareCsvImportUseCase: prepareUseCase,
            importSessionStore: importSessionStore);

        await viewModel.ImportCsvCommand.ExecuteAsync(null);

        Assert.NotNull(importSessionStore.GetActiveSession());
        Assert.NotNull(importSessionStore.GetTable());
        await navigationService.Received(1).GoToAsync(Routes.ImportPreview, Arg.Any<IDictionary<string, object>>());
        await navigationService.DidNotReceive().GoToAsync(Routes.ImportMapping, Arg.Any<IDictionary<string, object>>());
    }

    [Fact]
    public async Task ImportCsv_NavigatesToMappingRoute_WhenUnknownCsv()
    {
        var importRepository = Substitute.For<ITransactionRepository>();
        importRepository.GetTransactionsAsync(Arg.Any<DateTime>(), Arg.Any<DateTime>())
            .Returns(Task.FromResult(new List<Transaction>()));

        var importCategoryRepository = Substitute.For<ICategoryRepository>();
        importCategoryRepository.GetCategoriesAsync()
            .Returns(Task.FromResult(new List<Category>()));

        var importAccountRepository = Substitute.For<IAccountRepository>();
        importAccountRepository.GetAccountsAsync()
            .Returns(Task.FromResult(new List<Account>()));

        var orchestrator = new CsvImportOrchestrator(
            importRepository,
            Substitute.For<ILogger<CsvImportOrchestrator>>(),
            importCategoryRepository,
            null,
            importAccountRepository,
            new UncategorizedCategoryService(importCategoryRepository));
        var prepareUseCase = new PrepareCsvImportUseCase(new InMemoryCsvImportProfileStore(), orchestrator);

        var csvBytes = "Date,Amount,Text\n2026-03-01,1.00,A\n"u8.ToArray();
        var pickedFile = new PickFileResult("unknown.csv", () => Task.FromResult<Stream>(new MemoryStream(csvBytes)));
        var filePicker = Substitute.For<IFilePicker>();
        filePicker.PickAsync().Returns(Task.FromResult<PickFileResult?>(pickedFile));

        var importSessionStore = new ImportSessionStore();

        var viewModel = CreateSut(
            Substitute.For<ITransactionRepository>(),
            Substitute.For<ICategoryRepository>(),
            Substitute.For<ITransactionRepository>(),
            Substitute.For<ICategoryRepository>(),
            Substitute.For<IAccountRepository>(),
            Substitute.For<IAccountRepository>(),
            out _,
            out _,
            out _,
            out var navigationService,
            out _,
            out _,
            filePicker: filePicker,
            prepareCsvImportUseCase: prepareUseCase,
            importSessionStore: importSessionStore);

        await viewModel.ImportCsvCommand.ExecuteAsync(null);

        Assert.Null(importSessionStore.GetActiveSession());
        Assert.NotNull(importSessionStore.GetTable());
        await navigationService.Received(1).GoToAsync(Routes.ImportMapping, Arg.Any<IDictionary<string, object>>());
        await navigationService.DidNotReceive().GoToAsync(Routes.ImportPreview, Arg.Any<IDictionary<string, object>>());
    }

    [Fact]
    public async Task GoToDetail_WhenNoItem_OpensCreateSheet()
    {
        var categoryRepository = Substitute.For<ICategoryRepository>();
        categoryRepository.GetCategoriesAsync().Returns(Task.FromResult(new List<Category>()));
        var accountRepository = Substitute.For<IAccountRepository>();
        accountRepository.GetAccountsAsync().Returns(Task.FromResult(new List<Account>()));

        var viewModel = CreateSut(
            Substitute.For<ITransactionRepository>(),
            categoryRepository,
            Substitute.For<ITransactionRepository>(),
            Substitute.For<ICategoryRepository>(),
            accountRepository,
            Substitute.For<IAccountRepository>(),
            out _,
            out _,
            out _,
            out var navigationService,
            out var transactionCreateSheet,
            out _);

        await viewModel.GoToDetailCommand.ExecuteAsync(null);

        await transactionCreateSheet.Received(1).ShowAsync(Arg.Any<TransactionDetailViewModel>());
        await navigationService.DidNotReceive().GoToAsync(Routes.TransactionDetail, Arg.Any<IDictionary<string, object>>());
        await navigationService.DidNotReceive().GoToAsync(Routes.TransactionDetail);
    }

    [Fact]
    public async Task GoToTransfer_OpensTransferCreateSheet()
    {
        var accountRepository = Substitute.For<IAccountRepository>();
        accountRepository.GetAccountsAsync().Returns(Task.FromResult(new List<Account>
        {
            new() { Id = "a1", Name = "Giro", SystemKey = Finanzuebersicht.Constants.SystemAccountKeys.Default },
            new() { Id = "a2", Name = "Spar" }
        }));

        var viewModel = CreateSut(
            Substitute.For<ITransactionRepository>(),
            Substitute.For<ICategoryRepository>(),
            Substitute.For<ITransactionRepository>(),
            Substitute.For<ICategoryRepository>(),
            accountRepository,
            Substitute.For<IAccountRepository>(),
            out _,
            out _,
            out _,
            out var navigationService,
            out _,
            out var transferCreateSheet);

        await viewModel.GoToTransferCommand.ExecuteAsync(null);

        await transferCreateSheet.Received(1).ShowAsync(Arg.Any<TransferDetailViewModel>());
        await navigationService.DidNotReceive().GoToAsync(Routes.TransferDetail);
    }

    private static TransactionsViewModel CreateSut(
        ITransactionRepository loadTransactionRepository,
        ICategoryRepository loadCategoryRepository,
        ITransactionRepository searchTransactionRepository,
        ICategoryRepository searchCategoryRepository,
        IAccountRepository loadAccountRepository,
        IAccountRepository searchAccountRepository,
        out IDialogService dialogService,
        out ILocalizationService localizationService,
        out IMainThreadDispatcher dispatcher,
        out INavigationService navigationService,
        out ITransactionCreateSheetService transactionCreateSheet,
        out ITransferCreateSheetService transferCreateSheet,
        ITransactionRepository? deleteTransactionRepository = null,
        IFilePicker? filePicker = null,
        PrepareCsvImportUseCase? prepareCsvImportUseCase = null,
        IImportSessionStore? importSessionStore = null,
        IUncategorizedCategoryService? uncategorizedCategoryService = null,
        AccountFilterState? accountFilter = null)
    {
        dialogService = Substitute.For<IDialogService>();
        dialogService.ShowAlertAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>())
            .Returns(Task.CompletedTask);
        dialogService.ShowConfirmationAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>())
            .Returns(Task.FromResult(false));

        localizationService = Substitute.For<ILocalizationService>();
        localizationService.GetString(Arg.Any<string>()).Returns(call => call.ArgNotNull<string>());
        localizationService.GetString(Arg.Any<string>(), Arg.Any<object[]>()).Returns(call => call.ArgNotNull<string>());

        dispatcher = Substitute.For<IMainThreadDispatcher>();
        dispatcher.InvokeAsync(Arg.Any<Func<Task>>())
            .Returns(call => call.ArgNotNull<Func<Task>>()());

        navigationService = Substitute.For<INavigationService>();
        navigationService.GoToAsync(Arg.Any<string>(), Arg.Any<IDictionary<string, object>>()).Returns(Task.CompletedTask);
        navigationService.GoToAsync(Arg.Any<string>()).Returns(Task.CompletedTask);

        filePicker ??= Substitute.For<IFilePicker>();
        var appEvents = Substitute.For<IAppEvents>();
        var logger = Substitute.For<ILogger<TransactionsViewModel>>();
        var defaultOrchestrator = new CsvImportOrchestrator(
            Substitute.For<ITransactionRepository>(),
            Substitute.For<ILogger<CsvImportOrchestrator>>(),
            Substitute.For<ICategoryRepository>(),
            null,
            Substitute.For<IAccountRepository>());
        prepareCsvImportUseCase ??= new PrepareCsvImportUseCase(
            new InMemoryCsvImportProfileStore(), defaultOrchestrator);

        deleteTransactionRepository ??= Substitute.For<ITransactionRepository>();
        deleteTransactionRepository.DeleteTransactionAsync(Arg.Any<string>()).Returns(Task.CompletedTask);
        deleteTransactionRepository.SaveTransactionAsync(Arg.Any<Transaction>()).Returns(Task.CompletedTask);
        deleteTransactionRepository.GetTransactionsAsync(Arg.Any<DateTime>(), Arg.Any<DateTime>())
            .Returns(Task.FromResult(new List<Transaction>()));
        deleteTransactionRepository.GetAllTransactionsAsync(Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new List<Transaction>()));

        var feedbackService = Substitute.For<IFeedbackService>();
        feedbackService.ShowSnackbarAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<Func<Task>>())
            .Returns(Task.CompletedTask);

        var importCoordinator = new TransactionImportCoordinator(
            prepareCsvImportUseCase,
            filePicker,
            navigationService,
            dialogService,
            localizationService,
            importSessionStore: importSessionStore);

        var templatesCoordinator = new TransactionTemplatesCoordinator(
            navigationService,
            dialogService,
            localizationService);

        var searchCoordinator = new TransactionSearchCoordinator(
            new SearchTransactionsUseCase(searchTransactionRepository, searchCategoryRepository, searchAccountRepository),
            new LoadCategoriesUseCase(loadCategoryRepository),
            new LoadAccountsUseCase(loadAccountRepository),
            dispatcher,
            dialogService,
            localizationService,
            Substitute.For<ILogger<TransactionSearchCoordinator>>());

        transactionCreateSheet = Substitute.For<ITransactionCreateSheetService>();
        transactionCreateSheet.ShowAsync(Arg.Any<TransactionDetailViewModel>()).Returns(false);
        transferCreateSheet = Substitute.For<ITransferCreateSheetService>();
        transferCreateSheet.ShowAsync(Arg.Any<TransferDetailViewModel>()).Returns(false);

        var sparZielRepository = Substitute.For<ISparZielRepository>();
        sparZielRepository.GetSparZieleAsync().Returns(Task.FromResult(new List<SparZiel>()));

        var createTransactionVm = new TransactionDetailViewModel(
            new SaveTransactionDetailUseCase(deleteTransactionRepository, loadAccountRepository),
            new LoadTransactionDetailDataUseCase(loadCategoryRepository, loadAccountRepository),
            new GetTransactionByIdUseCase(deleteTransactionRepository),
            new LoadSparZieleUseCase(sparZielRepository, deleteTransactionRepository),
            new TransactionValidationService(),
            localizationService,
            navigationService,
            dialogService,
            feedbackService,
            appEvents);

        var createTransferVm = new TransferDetailViewModel(
            new SaveTransferUseCase(deleteTransactionRepository, loadAccountRepository),
            new LoadActiveAccountsUseCase(loadAccountRepository),
            navigationService,
            dialogService,
            localizationService,
            feedbackService,
            appEvents);

        var quickExpenseSheet = Substitute.For<IQuickExpenseCaptureSheetService>();
        quickExpenseSheet.ShowAsync(Arg.Any<QuickExpenseCaptureViewModel>()).Returns(false);

        var uncategorized = Substitute.For<IUncategorizedCategoryService>();
        uncategorized.EnsureAsync(Arg.Any<CancellationToken>()).Returns("cat-uncat");
        var quickExpenseVm = new QuickExpenseCaptureViewModel(
            new CaptureQuickExpenseUseCase(
                deleteTransactionRepository,
                loadAccountRepository,
                uncategorized,
                new TransactionValidationService(),
                SystemClock.Instance),
            localizationService,
            dialogService,
            navigationService,
            feedbackService,
            appEvents);

        return new TransactionsViewModel(
            new DeleteTransactionUseCase(deleteTransactionRepository),
            new RestoreTransactionUseCase(deleteTransactionRepository),
            new LoadTransactionsMonthUseCase(loadTransactionRepository, loadCategoryRepository, loadAccountRepository),
            navigationService,
            importCoordinator,
            templatesCoordinator,
            searchCoordinator,
            createTransactionVm,
            createTransferVm,
            quickExpenseVm,
            transactionCreateSheet,
            transferCreateSheet,
            quickExpenseSheet,
            dialogService,
            feedbackService,
            localizationService,
            appEvents,
            logger,
            uncategorizedCategoryService: uncategorizedCategoryService,
            inspectorViewModel: new TransactionDetailViewModel(
                new SaveTransactionDetailUseCase(deleteTransactionRepository, loadAccountRepository),
                new LoadTransactionDetailDataUseCase(loadCategoryRepository, loadAccountRepository),
                new GetTransactionByIdUseCase(deleteTransactionRepository),
                new LoadSparZieleUseCase(sparZielRepository, deleteTransactionRepository),
                new TransactionValidationService(),
                localizationService,
                navigationService,
                dialogService,
                feedbackService,
                appEvents),
            accountFilter: accountFilter);
    }
}
