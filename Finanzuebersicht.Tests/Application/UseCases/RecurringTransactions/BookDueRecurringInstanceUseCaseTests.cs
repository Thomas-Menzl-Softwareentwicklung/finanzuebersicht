using Finanzuebersicht.Application.Results;
using Finanzuebersicht.Application.UseCases.RecurringTransactions;
using Finanzuebersicht.Constants;
using Finanzuebersicht.Core.Sync;
using Finanzuebersicht.Models;

namespace Finanzuebersicht.Tests.Application.UseCases.RecurringTransactions;

public class BookDueRecurringInstanceUseCaseTests
{
    [Fact]
    public async Task ExecuteAsync_RemembersConfirmedVariableAmount_AndKeepsInitialAmount()
    {
        var recurring = new RecurringTransaction
        {
            Id = "rec-variable",
            Titel = "Strom",
            Betrag = 75m,
            IsVariableAmount = true,
            KategorieId = "cat-energy",
            AccountId = "acc-1",
            Typ = TransactionType.Ausgabe
        };
        var recurringRepository = Substitute.For<IRecurringTransactionRepository>();
        recurringRepository.GetRecurringTransactionsAsync().Returns(new List<RecurringTransaction> { recurring });
        var transactionRepository = Substitute.For<ITransactionRepository>();
        transactionRepository.GetTransactionsAsync(Arg.Any<DateTime>(), Arg.Any<DateTime>())
            .Returns(new List<Transaction>());
        var sut = new BookDueRecurringInstanceUseCase(
            recurringRepository, transactionRepository, Substitute.For<IAccountRepository>());

        var result = await sut.ExecuteAsync("rec-variable", new DateTime(2026, 3, 1), 82.50m);

        Assert.True(result.IsSuccess);
        await transactionRepository.Received(1).SaveTransactionAsync(NonNullArg.Is<Transaction>(t => t.Betrag == 82.50m));
        await recurringRepository.Received(1).SaveRecurringTransactionAsync(NonNullArg.Is<RecurringTransaction>(r =>
            r.Betrag == 75m && r.LastBookedAmount == 82.50m));
    }

    [Fact]
    public async Task ExecuteAsync_CreatesTransactionAndUpdatesLastExecution()
    {
        var recurring = new RecurringTransaction
        {
            Id = "rec-1",
            Titel = "Miete",
            Betrag = 800m,
            LastBookedAmount = 740m,
            KategorieId = "cat-rent",
            AccountId = "acc-1",
            Typ = TransactionType.Ausgabe
        };

        var recurringRepository = Substitute.For<IRecurringTransactionRepository>();
        recurringRepository.GetRecurringTransactionsAsync().Returns(new List<RecurringTransaction> { recurring });

        var transactionRepository = Substitute.For<ITransactionRepository>();
        transactionRepository.GetTransactionsAsync(Arg.Any<DateTime>(), Arg.Any<DateTime>())
            .Returns(new List<Transaction>());
        var accountRepository = Substitute.For<IAccountRepository>();

        var sut = new BookDueRecurringInstanceUseCase(recurringRepository, transactionRepository, accountRepository);
        var instanceDate = new DateTime(2026, 3, 1);

        var result = await sut.ExecuteAsync("rec-1", instanceDate);

        Assert.True(result.IsSuccess);
        await transactionRepository.Received(1).SaveTransactionAsync(NonNullArg.Is<Transaction>(t =>
            t.Id == RecurringInstanceIds.For("rec-1", instanceDate)
            && t.DauerauftragId == "rec-1"
            && t.Betrag == 800m
            && t.AccountId == "acc-1"
            && t.Datum == instanceDate));
        await recurringRepository.Received(1).SaveRecurringTransactionAsync(NonNullArg.Is<RecurringTransaction>(r =>
            r.LetzteAusfuehrung == instanceDate));
    }

    [Fact]
    public async Task ExecuteAsync_UsesDefaultAccount_WhenRecurringHasNoAccount()
    {
        var recurring = new RecurringTransaction
        {
            Id = "rec-1",
            Titel = "Abo",
            Betrag = 15m,
            KategorieId = "cat-sub",
            Typ = TransactionType.Ausgabe
        };

        var recurringRepository = Substitute.For<IRecurringTransactionRepository>();
        recurringRepository.GetRecurringTransactionsAsync().Returns(new List<RecurringTransaction> { recurring });

        var transactionRepository = Substitute.For<ITransactionRepository>();
        transactionRepository.GetTransactionsAsync(Arg.Any<DateTime>(), Arg.Any<DateTime>())
            .Returns(new List<Transaction>());
        var accountRepository = Substitute.For<IAccountRepository>();
        accountRepository.GetAccountsAsync().Returns(new List<Account>
        {
            new() { Id = "acc-default", SystemKey = SystemAccountKeys.Default }
        });

        var sut = new BookDueRecurringInstanceUseCase(recurringRepository, transactionRepository, accountRepository);

        var result = await sut.ExecuteAsync("rec-1", new DateTime(2026, 3, 1));

        Assert.True(result.IsSuccess);
        await transactionRepository.Received(1).SaveTransactionAsync(NonNullArg.Is<Transaction>(t => t.AccountId == "acc-default"));
    }

    [Fact]
    public async Task ExecuteAsync_Throws_WhenInstanceAlreadyBooked()
    {
        var instanceDate = new DateTime(2026, 3, 1);
        var recurring = new RecurringTransaction
        {
            Id = "rec-1",
            Titel = "Miete",
            Betrag = 800m,
            KategorieId = "cat-rent",
            AccountId = "acc-1",
            Typ = TransactionType.Ausgabe
        };

        var recurringRepository = Substitute.For<IRecurringTransactionRepository>();
        recurringRepository.GetRecurringTransactionsAsync().Returns(new List<RecurringTransaction> { recurring });

        var transactionRepository = Substitute.For<ITransactionRepository>();
        transactionRepository.GetTransactionsAsync(Arg.Any<DateTime>(), Arg.Any<DateTime>())
            .Returns(new List<Transaction>
            {
                new() { DauerauftragId = "rec-1", Datum = instanceDate, Betrag = 800m }
            });

        var accountRepository = Substitute.For<IAccountRepository>();
        var sut = new BookDueRecurringInstanceUseCase(recurringRepository, transactionRepository, accountRepository);

        var result = await sut.ExecuteAsync("rec-1", instanceDate);

        Assert.False(result.IsSuccess);
        Assert.Equal(UseCaseErrorCode.RecurringAlreadyBooked, result.Error!.Code);
        await transactionRepository.DidNotReceive().SaveTransactionAsync(Arg.Any<Transaction>());
    }

    [Fact]
    public async Task Execute_RecurringWithContract_KeepsContractAndPriceHistory()
    {
        var contract = new ContractTerms { MinimumTermEnd = new DateTime(2027, 3, 31), NoticePeriod = 14, NoticePeriodUnit = NoticePeriodUnit.Days };
        var recurring = new RecurringTransaction
        {
            Id = "rec-contract",
            Titel = "Handy",
            Betrag = 20m,
            KategorieId = "cat-1",
            AccountId = "acc-1",
            Typ = TransactionType.Ausgabe,
            Contract = contract,
            PriceHistory = [new PriceChange { ValidFrom = new DateTime(2026, 1, 1), Amount = 20m }]
        };
        var recurringRepository = Substitute.For<IRecurringTransactionRepository>();
        recurringRepository.GetRecurringTransactionsAsync().Returns(new List<RecurringTransaction> { recurring });
        var transactionRepository = Substitute.For<ITransactionRepository>();
        transactionRepository.GetTransactionsAsync(Arg.Any<DateTime>(), Arg.Any<DateTime>())
            .Returns(new List<Transaction>());
        var sut = new BookDueRecurringInstanceUseCase(
            recurringRepository, transactionRepository, Substitute.For<IAccountRepository>());

        var result = await sut.ExecuteAsync("rec-contract", new DateTime(2026, 3, 1), null);

        Assert.True(result.IsSuccess);
        await recurringRepository.Received(1).SaveRecurringTransactionAsync(NonNullArg.Is<RecurringTransaction>(r =>
            ReferenceEquals(r.Contract, contract)
            && r.PriceHistory.Count == 1
            && r.PriceHistory[0].Amount == 20m));
    }
}
