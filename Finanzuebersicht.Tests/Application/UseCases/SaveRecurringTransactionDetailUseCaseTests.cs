using Finanzuebersicht.Core.Services;
using Finanzuebersicht.Tests.TestHelpers;
using Finanzuebersicht.Application.UseCases.RecurringTransactions;
using Finanzuebersicht.Models;
using NSubstitute;

namespace Finanzuebersicht.Tests.Application.UseCases;

public class SaveRecurringTransactionDetailUseCaseTests
{
    [Fact]
    public async Task ExecuteAsync_WithRealGenerator_KeepsVariablePendingUntilConfirmedBooking()
    {
        var today = new DateTime(2026, 10, 26);
        var recurringItems = new List<RecurringTransaction>();
        var transactions = new List<Transaction>();
        var recurringRepository = Substitute.For<IRecurringTransactionRepository>();
        recurringRepository.GetRecurringTransactionsAsync().Returns(_ => recurringItems);
        recurringRepository.When(r => r.SaveRecurringTransactionAsync(Arg.Any<RecurringTransaction>()))
            .Do(call =>
            {
                var item = call.ArgNotNull<RecurringTransaction>();
                if (!recurringItems.Contains(item)) recurringItems.Add(item);
            });
        var transactionRepository = Substitute.For<ITransactionRepository>();
        transactionRepository.GetAllTransactionsAsync(Arg.Any<CancellationToken>()).Returns(_ => transactions.ToList());
        transactionRepository.GetTransactionsAsync(Arg.Any<DateTime>(), Arg.Any<DateTime>()).Returns(_ => transactions.ToList());
        transactionRepository.When(r => r.SaveTransactionAsync(Arg.Any<Transaction>()))
            .Do(call => transactions.Add(call.ArgNotNull<Transaction>()));
        var accounts = Substitute.For<IAccountRepository>();
        accounts.GetAccountsAsync().Returns([new Account { Id = "acc-1" }]);
        var generator = new RecurringGenerationService(recurringRepository, transactionRepository, new FixedClock(today));
        var save = new SaveRecurringTransactionDetailUseCase(recurringRepository, generator, accounts);

        var saved = await save.ExecuteAsync(null, 75m, "Electricity", "energy", "acc-1",
            TransactionType.Ausgabe, today, null, true, isVariableAmount: true);

        Assert.True(saved.IsSuccess);
        var recurring = Assert.Single(recurringItems);
        Assert.Empty(transactions);
        Assert.Null(recurring.LetzteAusfuehrung);
        await generator.GeneratePendingRecurringTransactionsAsync();
        Assert.Empty(transactions);

        var book = new BookDueRecurringInstanceUseCase(recurringRepository, transactionRepository, accounts);
        Assert.True((await book.ExecuteAsync(recurring.Id, today, 82.50m)).IsSuccess);
        Assert.Equal(82.50m, Assert.Single(transactions).Betrag);
        Assert.Equal(82.50m, recurring.LastBookedAmount);
        Assert.Equal(today, recurring.LetzteAusfuehrung);

        var nextStartup = new RecurringGenerationService(recurringRepository, transactionRepository,
            new FixedClock(today.AddMonths(1)));
        await nextStartup.GeneratePendingRecurringTransactionsAsync();
        Assert.Single(transactions);
        Assert.Equal(today, recurring.LetzteAusfuehrung);
    }

    [Fact]
    public async Task ExecuteAsync_SavesVariableAmountFlag_WithoutReplacingInitialAmount()
    {
        var recurringRepository = Substitute.For<IRecurringTransactionRepository>();
        var recurringGenerationService = Substitute.For<IRecurringGenerationService>();
        var accountRepository = Substitute.For<IAccountRepository>();
        var sut = new SaveRecurringTransactionDetailUseCase(recurringRepository, recurringGenerationService, accountRepository);

        await sut.ExecuteAsync(
            existing: null,
            betrag: 75m,
            titel: "Energy",
            kategorieId: "cat-1",
            accountId: null,
            typ: TransactionType.Ausgabe,
            startdatum: new DateTime(2026, 3, 1),
            enddatum: null,
            aktiv: true,
            isVariableAmount: true);

        await recurringRepository.Received(1).SaveRecurringTransactionAsync(NonNullArg.Is<RecurringTransaction>(recurring =>
            recurring.IsVariableAmount && recurring.Betrag == 75m && recurring.LastBookedAmount == null));
    }

    [Fact]
    public void RecurringTransaction_LegacyJsonDefaultsToFixedAmount()
    {
        var recurring = System.Text.Json.JsonSerializer.Deserialize<RecurringTransaction>("{}");

        Assert.NotNull(recurring);
        Assert.False(recurring.IsVariableAmount);
        Assert.Null(recurring.LastBookedAmount);
    }

    [Fact]
    public async Task ExecuteAsync_CreatesNewRecurring_WhenExistingIsNull()
    {
        var recurringRepository = Substitute.For<IRecurringTransactionRepository>();
        var recurringGenerationService = Substitute.For<IRecurringGenerationService>();
        var accountRepository = Substitute.For<IAccountRepository>();
        accountRepository.GetAccountsAsync().Returns(new List<Account> { new() { Id = "acc-1", IsArchived = false } });
        var sut = new SaveRecurringTransactionDetailUseCase(recurringRepository, recurringGenerationService, accountRepository);

        await sut.ExecuteAsync(
            existing: null,
            betrag: 49.99m,
            titel: "Streaming",
            kategorieId: "cat-1",
            accountId: "acc-1",
            typ: TransactionType.Ausgabe,
            startdatum: new DateTime(2026, 3, 1),
            enddatum: new DateTime(2026, 12, 31),
            aktiv: true);

        await recurringRepository.Received(1).SaveRecurringTransactionAsync(
            NonNullArg.Is<RecurringTransaction>(r =>
                r.Betrag == 49.99m &&
                r.Titel == "Streaming" &&
                r.KategorieId == "cat-1" &&
                r.AccountId == "acc-1" &&
                r.Typ == TransactionType.Ausgabe &&
                r.Startdatum == new DateTime(2026, 3, 1) &&
                r.Enddatum == new DateTime(2026, 12, 31) &&
                r.Aktiv));
        await recurringGenerationService.Received(1).GeneratePendingRecurringTransactionsAsync();
    }

    [Fact]
    public async Task ExecuteAsync_UpdatesExistingRecurring_WhenProvided()
    {
        var recurringRepository = Substitute.For<IRecurringTransactionRepository>();
        var recurringGenerationService = Substitute.For<IRecurringGenerationService>();
        var accountRepository = Substitute.For<IAccountRepository>();
        accountRepository.GetAccountsAsync().Returns(new List<Account> { new() { Id = "acc-2", IsArchived = false } });
        var existing = new RecurringTransaction
        {
            Id = "r-1",
            Titel = "Alt",
            Betrag = 10m,
            KategorieId = "cat-old",
            Typ = TransactionType.Ausgabe,
            Startdatum = new DateTime(2026, 1, 1),
            Enddatum = null,
            Aktiv = false,
            IsVariableAmount = true,
            LastBookedAmount = 87.50m
        };
        var sut = new SaveRecurringTransactionDetailUseCase(recurringRepository, recurringGenerationService, accountRepository);

        await sut.ExecuteAsync(
            existing,
            betrag: 120m,
            titel: "Neu",
            kategorieId: "cat-2",
            accountId: "acc-2",
            typ: TransactionType.Einnahme,
            startdatum: new DateTime(2026, 4, 1),
            enddatum: null,
            aktiv: true,
            isVariableAmount: true);

        await recurringRepository.Received(1).SaveRecurringTransactionAsync(existing);
        Assert.Equal("r-1", existing.Id);
        Assert.Equal(120m, existing.Betrag);
        Assert.Equal("Neu", existing.Titel);
        Assert.Equal("cat-2", existing.KategorieId);
        Assert.Equal("acc-2", existing.AccountId);
        Assert.Equal(TransactionType.Einnahme, existing.Typ);
        Assert.Equal(new DateTime(2026, 4, 1), existing.Startdatum);
        Assert.Null(existing.Enddatum);
        Assert.True(existing.Aktiv);
        Assert.True(existing.IsVariableAmount);
        Assert.Equal(87.50m, existing.LastBookedAmount);
        await recurringGenerationService.Received(1).GeneratePendingRecurringTransactionsAsync();
    }

    [Fact]
    public async Task Execute_ExistingRecurringWithContract_KeepsContractAndPriceHistory()
    {
        var recurringRepository = Substitute.For<IRecurringTransactionRepository>();
        var accountRepository = Substitute.For<IAccountRepository>();
        accountRepository.GetAccountsAsync().Returns(new List<Account> { new() { Id = "acc-1", IsArchived = false } });
        var contract = new ContractTerms
        {
            MinimumTermEnd = new DateTime(2027, 3, 31),
            NoticePeriod = 3,
            NoticePeriodUnit = NoticePeriodUnit.Months,
            RenewalMonths = 12,
            CancellationReminderDays = 14
        };
        var existing = new RecurringTransaction
        {
            Id = "r-1",
            Titel = "Fitnessstudio",
            Betrag = 39.90m,
            KategorieId = "cat-1",
            Contract = contract,
            PriceHistory = [new PriceChange { ValidFrom = new DateTime(2026, 1, 1), Amount = 39.90m }]
        };
        var sut = new SaveRecurringTransactionDetailUseCase(
            recurringRepository, Substitute.For<IRecurringGenerationService>(), accountRepository);

        await sut.ExecuteAsync(
            existing,
            betrag: 42m,
            titel: "Fitnessstudio",
            kategorieId: "cat-1",
            accountId: "acc-1",
            typ: TransactionType.Ausgabe,
            startdatum: new DateTime(2026, 1, 1),
            enddatum: null,
            aktiv: true,
            isVariableAmount: false);

        await recurringRepository.Received(1).SaveRecurringTransactionAsync(NonNullArg.Is<RecurringTransaction>(r =>
            ReferenceEquals(r.Contract, contract)
            && r.PriceHistory.Count == 1
            && r.PriceHistory[0].Amount == 39.90m));
    }
}
