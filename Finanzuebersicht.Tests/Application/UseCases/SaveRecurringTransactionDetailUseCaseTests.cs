using Finanzuebersicht.Core.Licensing;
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
            Startdatum = new DateTime(2026, 1, 1),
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
            && r.PriceHistory.Count == 2
            && r.PriceHistory[0].Amount == 39.90m
            && r.PriceHistory[1].Amount == 42m));
    }

    private static ContractTerms SampleContract(int notice = 3) => new()
    {
        MinimumTermEnd = new DateTime(2027, 3, 31),
        NoticePeriod = notice,
        NoticePeriodUnit = NoticePeriodUnit.Months,
        RenewalMonths = 12,
        CancellationReminderDays = 14
    };

    private static (SaveRecurringTransactionDetailUseCase Sut, IRecurringTransactionRepository Repo) CreateContractSut(bool hasPro)
    {
        var repo = Substitute.For<IRecurringTransactionRepository>();
        repo.GetRecurringTransactionsAsync().Returns(new List<RecurringTransaction>());
        var accounts = Substitute.For<IAccountRepository>();
        accounts.GetAccountsAsync().Returns(new List<Account> { new() { Id = "acc-1" } });
        var license = Substitute.For<ILicenseService>();
        license.HasFeature(Arg.Any<AppFeature>()).Returns(hasPro);
        if (!hasPro)
        {
            license.When(l => l.EnsureFeature(Arg.Any<AppFeature>()))
                .Do(call => throw new FeatureGateException(call.ArgAt<AppFeature>(0), "gated"));
        }
        return (new SaveRecurringTransactionDetailUseCase(repo, Substitute.For<IRecurringGenerationService>(), accounts, license), repo);
    }

    private static RecurringTransaction Existing(ContractTerms? contract) => new()
    {
        Id = "r-1",
        Titel = "Fitnessstudio",
        Betrag = 39.90m,
        KategorieId = "cat-1",
        Contract = contract,
        PriceHistory = [new PriceChange { ValidFrom = new DateTime(2026, 1, 1), Amount = 39.90m }]
    };

    private static Task<Finanzuebersicht.Application.Results.UseCaseResult> Save(
        SaveRecurringTransactionDetailUseCase sut, RecurringTransaction? existing, ContractTerms? contract, bool provided = true)
        => sut.ExecuteAsync(existing, 39.90m, "Fitnessstudio", "cat-1", "acc-1", TransactionType.Ausgabe,
            new DateTime(2026, 1, 1), null, true, contract: contract, contractProvided: provided);

    [Fact]
    public async Task Execute_WithPro_SetsContract()
    {
        var (sut, repo) = CreateContractSut(hasPro: true);

        var result = await Save(sut, null, SampleContract());

        Assert.True(result.IsSuccess);
        await repo.Received(1).SaveRecurringTransactionAsync(NonNullArg.Is<RecurringTransaction>(r =>
            r.Contract != null && r.Contract.MinimumTermEnd == new DateTime(2027, 3, 31)
            && r.Contract.NoticePeriod == 3 && r.Contract.RenewalMonths == 12 && r.Contract.CancellationReminderDays == 14));
    }

    [Fact]
    public async Task Execute_WithPro_ContractNull_ClearsContractKeepsPriceHistory()
    {
        var (sut, repo) = CreateContractSut(hasPro: true);
        var existing = Existing(SampleContract());

        await Save(sut, existing, null);

        await repo.Received(1).SaveRecurringTransactionAsync(NonNullArg.Is<RecurringTransaction>(r =>
            r.Contract == null && r.PriceHistory.Count == 1));
    }

    [Fact]
    public async Task Execute_WithoutPro_NewContract_ThrowsFeatureGate()
    {
        var (sut, repo) = CreateContractSut(hasPro: false);
        var existing = Existing(null);

        var ex = await Assert.ThrowsAsync<FeatureGateException>(() => Save(sut, existing, SampleContract()));

        Assert.Equal(AppFeature.Contracts, ex.Feature);
        await repo.DidNotReceive().SaveRecurringTransactionAsync(Arg.Any<RecurringTransaction>());
        Assert.Null(existing.Contract);
        Assert.Equal(39.90m, existing.Betrag);
    }

    [Fact]
    public async Task Execute_WithoutPro_ChangedContract_ThrowsFeatureGate()
    {
        var (sut, _) = CreateContractSut(hasPro: false);

        await Assert.ThrowsAsync<FeatureGateException>(() => Save(sut, Existing(SampleContract()), SampleContract(notice: 1)));
    }

    [Fact]
    public async Task Execute_WithoutPro_UnchangedContract_Passes()
    {
        var (sut, repo) = CreateContractSut(hasPro: false);
        var existing = Existing(SampleContract());

        var result = await Save(sut, existing, SampleContract());

        Assert.True(result.IsSuccess);
        await repo.Received(1).SaveRecurringTransactionAsync(NonNullArg.Is<RecurringTransaction>(r =>
            r.Contract != null && r.Contract.NoticePeriod == 3));
    }

    [Fact]
    public async Task Execute_ContractNotProvided_LeavesContractUntouched()
    {
        var (sut, repo) = CreateContractSut(hasPro: false);
        var contract = SampleContract();
        var existing = Existing(contract);

        await Save(sut, existing, null, provided: false);

        await repo.Received(1).SaveRecurringTransactionAsync(NonNullArg.Is<RecurringTransaction>(r =>
            ReferenceEquals(r.Contract, contract)));
    }

    // ── Preisverlauf (1.29 Paket 3) ──

    private static readonly DateTime PriceToday = new(2026, 12, 10);

    private static (SaveRecurringTransactionDetailUseCase Sut, IRecurringTransactionRepository Repo) CreatePriceSut(bool hasPro)
    {
        var repo = Substitute.For<IRecurringTransactionRepository>();
        repo.GetRecurringTransactionsAsync().Returns(new List<RecurringTransaction>());
        var accounts = Substitute.For<IAccountRepository>();
        accounts.GetAccountsAsync().Returns(new List<Account> { new() { Id = "acc-1" } });
        var license = Substitute.For<ILicenseService>();
        license.HasPro.Returns(hasPro);
        license.HasFeature(Arg.Any<AppFeature>()).Returns(hasPro);
        return (new SaveRecurringTransactionDetailUseCase(
            repo, Substitute.For<IRecurringGenerationService>(), accounts, license, clock: new FixedClock(PriceToday)), repo);
    }

    private static RecurringTransaction Netflix(bool variable = false, params PriceChange[] history) => new()
    {
        Id = "r-n",
        Titel = "Netflix",
        Betrag = 13.99m,
        IsVariableAmount = variable,
        KategorieId = "cat-1",
        Startdatum = new DateTime(2025, 1, 1),
        PriceHistory = [.. history]
    };

    private static Task<Finanzuebersicht.Application.Results.UseCaseResult> SavePrice(
        SaveRecurringTransactionDetailUseCase sut, RecurringTransaction? existing, decimal betrag,
        bool variable = false, List<PriceChange>? priceHistory = null)
        => sut.ExecuteAsync(existing, betrag, "Netflix", "cat-1", "acc-1", TransactionType.Ausgabe,
            new DateTime(2025, 1, 1), null, true, isVariableAmount: variable, priceHistory: priceHistory);

    [Fact]
    public async Task Execute_FixedAmountChanged_AddsBaselineAndEntry()
    {
        var (sut, _) = CreatePriceSut(hasPro: false);
        var existing = Netflix();

        await SavePrice(sut, existing, 15.99m);

        Assert.Equal(
            [(new DateTime(2025, 1, 1), 13.99m), (PriceToday, 15.99m)],
            existing.PriceHistory.Select(p => (p.ValidFrom, p.Amount)));
    }

    [Fact]
    public async Task Execute_FixedAmountChanged_HistoryExists_AddsOnlyEntry()
    {
        var (sut, _) = CreatePriceSut(hasPro: true);
        var existing = Netflix(false, new PriceChange { ValidFrom = new DateTime(2025, 1, 1), Amount = 13.99m });

        await SavePrice(sut, existing, 15.99m);

        Assert.Equal([13.99m, 15.99m], existing.PriceHistory.Select(p => p.Amount));
    }

    [Fact]
    public async Task Execute_AmountSameAsLastEntry_NoEntry()
    {
        var (sut, _) = CreatePriceSut(hasPro: true);
        var existing = Netflix(false,
            new PriceChange { ValidFrom = new DateTime(2025, 1, 1), Amount = 12.99m },
            new PriceChange { ValidFrom = new DateTime(2026, 11, 1), Amount = 15.99m });

        await SavePrice(sut, existing, 15.99m);

        Assert.Equal(2, existing.PriceHistory.Count);
    }

    [Fact]
    public async Task Execute_UnchangedAmount_NoEntry()
    {
        var (sut, _) = CreatePriceSut(hasPro: true);
        var existing = Netflix();

        await SavePrice(sut, existing, 13.99m);

        Assert.Empty(existing.PriceHistory);
    }

    [Fact]
    public async Task Execute_VariableAmountChanged_NoEntry()
    {
        var (sut, _) = CreatePriceSut(hasPro: true);
        var existing = Netflix(variable: true);

        await SavePrice(sut, existing, 80m, variable: true);

        Assert.Empty(existing.PriceHistory);
    }

    [Fact]
    public async Task Execute_Create_NoEntry()
    {
        var (sut, repo) = CreatePriceSut(hasPro: true);

        await SavePrice(sut, null, 15.99m);

        await repo.Received(1).SaveRecurringTransactionAsync(NonNullArg.Is<RecurringTransaction>(r => r.PriceHistory.Count == 0));
    }

    [Fact]
    public async Task Execute_WithPro_ProvidedHistory_ReplacesHistory()
    {
        var (sut, _) = CreatePriceSut(hasPro: true);
        var existing = Netflix(false,
            new PriceChange { ValidFrom = new DateTime(2025, 1, 1), Amount = 12.99m },
            new PriceChange { ValidFrom = new DateTime(2026, 11, 1), Amount = 13.99m });
        var reduced = new List<PriceChange> { existing.PriceHistory[0] };

        await SavePrice(sut, existing, 13.99m, priceHistory: reduced);

        var only = Assert.Single(existing.PriceHistory);
        Assert.Equal(12.99m, only.Amount);
        Assert.NotSame(reduced, existing.PriceHistory);
    }

    [Fact]
    public async Task Execute_WithoutPro_ProvidedHistoryIgnored_AmountChangeStillRecorded()
    {
        var (sut, _) = CreatePriceSut(hasPro: false);
        var existing = Netflix(false,
            new PriceChange { ValidFrom = new DateTime(2025, 1, 1), Amount = 12.99m },
            new PriceChange { ValidFrom = new DateTime(2026, 11, 1), Amount = 13.99m });

        await SavePrice(sut, existing, 15.99m, priceHistory: []);

        Assert.Equal([12.99m, 13.99m, 15.99m], existing.PriceHistory.Select(p => p.Amount));
    }

    [Theory]
    [InlineData(2027, 1, 1)]
    [InlineData(2026, 12, 10)]
    public async Task Execute_NotStartedYet_AmountChange_NoEntry(int y, int m, int d)
    {
        var (sut, _) = CreatePriceSut(hasPro: true);
        var existing = Netflix();
        existing.Startdatum = new DateTime(y, m, d);

        await sut.ExecuteAsync(existing, 15.99m, "Netflix", "cat-1", "acc-1", TransactionType.Ausgabe,
            existing.Startdatum, null, true);

        Assert.Empty(existing.PriceHistory);
    }
}
