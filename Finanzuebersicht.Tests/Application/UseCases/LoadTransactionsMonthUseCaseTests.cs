using Finanzuebersicht.Application.UseCases.Transactions;
using Finanzuebersicht.Models;

namespace Finanzuebersicht.Tests.Application.UseCases;

public class LoadTransactionsMonthUseCaseTests
{
    [Fact]
    public async Task ExecuteAsync_GroupsAndSortsTransactionsByDayDescending()
    {
        var transactionRepository = Substitute.For<ITransactionRepository>();
        var categoryRepository = Substitute.For<ICategoryRepository>();
        var accountRepository = Substitute.For<IAccountRepository>();

        transactionRepository.GetTransactionsAsync(Arg.Any<DateTime>(), Arg.Any<DateTime>())
            .Returns(new List<Transaction>
            {
                new() { Id = "t1", Datum = new DateTime(2026, 3, 5, 10, 0, 0), KategorieId = "c1" },
                new() { Id = "t2", Datum = new DateTime(2026, 3, 6, 8, 0, 0), KategorieId = "c2" },
                new() { Id = "t3", Datum = new DateTime(2026, 3, 6, 12, 0, 0), KategorieId = "c1" }
            });

        categoryRepository.GetCategoriesAsync().Returns(new List<Category>
        {
            new() { Id = "c1", Icon = "🍔" },
            new() { Id = "c2", Icon = "🚗" }
        });
        accountRepository.GetAccountsAsync().Returns(new List<Account>
        {
            new() { Id = "a1", Name = "Giro" },
            new() { Id = "a2", Name = "Tagesgeld" }
        });

        var useCase = new LoadTransactionsMonthUseCase(transactionRepository, categoryRepository, accountRepository);

        var result = await useCase.ExecuteAsync(new DateTime(2026, 3, 1));

        Assert.Equal(2, result.Gruppen.Count);
        Assert.Equal(new DateTime(2026, 3, 6), result.Gruppen[0].Datum);
        Assert.Equal(2, result.Gruppen[0].Count);
        Assert.Equal("t3", result.Gruppen[0][0].Id);
        Assert.Equal("t2", result.Gruppen[0][1].Id);
        Assert.Equal(new DateTime(2026, 3, 5), result.Gruppen[1].Datum);
    }

    [Fact]
    public async Task ExecuteAsync_BuildsIconMapWithFolderFallback()
    {
        var transactionRepository = Substitute.For<ITransactionRepository>();
        var categoryRepository = Substitute.For<ICategoryRepository>();
        var accountRepository = Substitute.For<IAccountRepository>();

        transactionRepository.GetTransactionsAsync(Arg.Any<DateTime>(), Arg.Any<DateTime>())
            .Returns(new List<Transaction>());

        categoryRepository.GetCategoriesAsync().Returns(new List<Category>
        {
            new() { Id = "c1", Icon = "💼" },
            new() { Id = "c2", Icon = null! }
        });
        accountRepository.GetAccountsAsync().Returns(new List<Account>());

        var useCase = new LoadTransactionsMonthUseCase(transactionRepository, categoryRepository, accountRepository);

        var result = await useCase.ExecuteAsync(new DateTime(2026, 3, 1));

        Assert.Equal("💼", result.IconMap["c1"]);
        Assert.Equal("📁", result.IconMap["c2"]);
        Assert.Empty(result.AccountMap);
    }

    [Fact]
    public async Task ExecuteAsync_BuildsColorMapFromCategories()
    {
        var transactionRepository = Substitute.For<ITransactionRepository>();
        var categoryRepository = Substitute.For<ICategoryRepository>();
        var accountRepository = Substitute.For<IAccountRepository>();

        transactionRepository.GetTransactionsAsync(Arg.Any<DateTime>(), Arg.Any<DateTime>())
            .Returns(new List<Transaction>());

        categoryRepository.GetCategoriesAsync().Returns(new List<Category>
        {
            new() { Id = "c1", Icon = "🍔", Color = "#34C759" },
            new() { Id = "c2", Icon = "🚗", Color = "#FF9500" }
        });
        accountRepository.GetAccountsAsync().Returns(new List<Account>());

        var useCase = new LoadTransactionsMonthUseCase(transactionRepository, categoryRepository, accountRepository);
        var result = await useCase.ExecuteAsync(new DateTime(2026, 3, 1));

        Assert.Equal("#34C759", result.ColorMap["c1"]);
        Assert.Equal("#FF9500", result.ColorMap["c2"]);
    }

    [Fact]
    public async Task ExecuteAsync_SumsExpensesOfMonthAndPreviousMonth_WithoutIncomeAndTransfers()
    {
        var transactionRepository = Substitute.For<ITransactionRepository>();
        var categoryRepository = Substitute.For<ICategoryRepository>();
        var accountRepository = Substitute.For<IAccountRepository>();

        transactionRepository.GetTransactionsAsync(new DateTime(2026, 9, 1), new DateTime(2026, 10, 31))
            .Returns(new List<Transaction>
            {
                new() { Id = "sep-exp", Datum = new DateTime(2026, 9, 12), Betrag = 2051.83m, Typ = TransactionType.Ausgabe },
                new() { Id = "sep-inc", Datum = new DateTime(2026, 9, 5), Betrag = 4200m, Typ = TransactionType.Einnahme },
                new() { Id = "oct-exp", Datum = new DateTime(2026, 10, 3), Betrag = 950m, Typ = TransactionType.Ausgabe },
                new() { Id = "oct-exp-neg", Datum = new DateTime(2026, 10, 26), Betrag = -8.90m, Typ = TransactionType.Ausgabe },
                new() { Id = "oct-transfer", Datum = new DateTime(2026, 10, 10), Betrag = 300m, Typ = TransactionType.Ausgabe, IsTransfer = true },
                new() { Id = "oct-inc", Datum = new DateTime(2026, 10, 5), Betrag = 4200m, Typ = TransactionType.Einnahme },
            });
        categoryRepository.GetCategoriesAsync().Returns(new List<Category>());
        accountRepository.GetAccountsAsync().Returns(new List<Account>());

        var useCase = new LoadTransactionsMonthUseCase(transactionRepository, categoryRepository, accountRepository);

        var result = await useCase.ExecuteAsync(new DateTime(2026, 10, 1));

        Assert.Equal(958.90m, result.AusgabenMonat);
        Assert.Equal(2051.83m, result.AusgabenVormonat);
        // Previous-month rows are only used for the comparison, not listed.
        Assert.DoesNotContain(result.Gruppen.SelectMany(g => g), t => t.Id.StartsWith("sep", StringComparison.Ordinal));
        Assert.Equal(4, result.Gruppen.SelectMany(g => g).Count());
    }

    [Fact]
    public async Task ExecuteAsync_AppliesAccountFilterToComparison()
    {
        var transactionRepository = Substitute.For<ITransactionRepository>();
        var categoryRepository = Substitute.For<ICategoryRepository>();
        var accountRepository = Substitute.For<IAccountRepository>();

        transactionRepository.GetTransactionsAsync(Arg.Any<DateTime>(), Arg.Any<DateTime>())
            .Returns(new List<Transaction>
            {
                new() { Datum = new DateTime(2026, 9, 12), Betrag = 100m, Typ = TransactionType.Ausgabe, AccountId = "giro" },
                new() { Datum = new DateTime(2026, 9, 13), Betrag = 900m, Typ = TransactionType.Ausgabe, AccountId = "cc" },
                new() { Datum = new DateTime(2026, 10, 2), Betrag = 50m, Typ = TransactionType.Ausgabe, AccountId = "giro" },
            });
        categoryRepository.GetCategoriesAsync().Returns(new List<Category>());
        accountRepository.GetAccountsAsync().Returns(new List<Account>());

        var useCase = new LoadTransactionsMonthUseCase(transactionRepository, categoryRepository, accountRepository);

        var result = await useCase.ExecuteAsync(new DateTime(2026, 10, 1), accountId: "giro");

        Assert.Equal(50m, result.AusgabenMonat);
        Assert.Equal(100m, result.AusgabenVormonat);
    }

    [Fact]
    public async Task ExecuteForAccountsAsync_CombinesSeveralAccounts_EmptyMeansAll()
    {
        var transactionRepository = Substitute.For<ITransactionRepository>();
        var categoryRepository = Substitute.For<ICategoryRepository>();
        var accountRepository = Substitute.For<IAccountRepository>();

        transactionRepository.GetTransactionsAsync(Arg.Any<DateTime>(), Arg.Any<DateTime>())
            .Returns(_ => Task.FromResult(new List<Transaction>
            {
                new() { Id = "a", Datum = new DateTime(2026, 10, 2), Betrag = 10m, Typ = TransactionType.Ausgabe, AccountId = "giro" },
                new() { Id = "b", Datum = new DateTime(2026, 10, 3), Betrag = 20m, Typ = TransactionType.Ausgabe, AccountId = "cc" },
                new() { Id = "c", Datum = new DateTime(2026, 10, 4), Betrag = 40m, Typ = TransactionType.Ausgabe, AccountId = "spar" },
                new() { Id = "d", Datum = new DateTime(2026, 10, 5), Betrag = 80m, Typ = TransactionType.Ausgabe, AccountId = null },
            }));
        categoryRepository.GetCategoriesAsync().Returns(new List<Category>());
        accountRepository.GetAccountsAsync().Returns(new List<Account>());

        var useCase = new LoadTransactionsMonthUseCase(transactionRepository, categoryRepository, accountRepository);

        var two = await useCase.ExecuteForAccountsAsync(new DateTime(2026, 10, 1), ["giro", "cc"]);
        var all = await useCase.ExecuteForAccountsAsync(new DateTime(2026, 10, 1), []);

        Assert.Equal(30m, two.AusgabenMonat);
        Assert.Equal(new[] { "a", "b" }, two.Gruppen.SelectMany(g => g).Select(t => t.Id).OrderBy(id => id));
        Assert.Equal(150m, all.AusgabenMonat);
    }

    [Fact]
    public async Task ExecuteAsync_JanuaryComparesWithDecemberOfPreviousYear()
    {
        var transactionRepository = Substitute.For<ITransactionRepository>();
        var categoryRepository = Substitute.For<ICategoryRepository>();
        var accountRepository = Substitute.For<IAccountRepository>();

        transactionRepository.GetTransactionsAsync(new DateTime(2025, 12, 1), new DateTime(2026, 1, 31))
            .Returns(new List<Transaction>
            {
                new() { Datum = new DateTime(2025, 12, 24), Betrag = 300m, Typ = TransactionType.Ausgabe },
                new() { Datum = new DateTime(2026, 1, 2), Betrag = 120m, Typ = TransactionType.Ausgabe },
            });
        categoryRepository.GetCategoriesAsync().Returns(new List<Category>());
        accountRepository.GetAccountsAsync().Returns(new List<Account>());

        var useCase = new LoadTransactionsMonthUseCase(transactionRepository, categoryRepository, accountRepository);

        var result = await useCase.ExecuteAsync(new DateTime(2026, 1, 1));

        Assert.Equal(120m, result.AusgabenMonat);
        Assert.Equal(300m, result.AusgabenVormonat);
    }
}
