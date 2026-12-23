using Finanzuebersicht.Presentation.Services.Notifications;
using Finanzuebersicht.Tests.TestHelpers;
using Finanzuebersicht.Resources.Strings;
using Finanzuebersicht.Application.UseCases.RecurringTransactions;
using Finanzuebersicht.Core.Services;
using Finanzuebersicht.Models;
using Finanzuebersicht.Navigation;
using Finanzuebersicht.Presentation.Services;
using Finanzuebersicht.ViewModels;

namespace Finanzuebersicht.Tests.ViewModels;

public class RecurringTransactionDetailViewModelTests
{
    [Fact]
    public async Task ResetForCreateAsync_ClearsCategoryAndAccountSelection()
    {
        var categoryRepository = Substitute.For<ICategoryRepository>();
        categoryRepository.GetCategoriesAsync().Returns(Task.FromResult(new List<Category>
        {
            new() { Id = "cat-1", Name = "Miete" }
        }));
        var accountRepository = Substitute.For<IAccountRepository>();
        accountRepository.GetAccountsAsync().Returns(Task.FromResult(new List<Account>
        {
            new() { Id = "acc-1", Name = "Giro", SystemKey = Finanzuebersicht.Constants.SystemAccountKeys.Default }
        }));

        var sut = CreateSut(categoryRepository, accountRepository);
        sut.SelectedKategorie = new Category { Id = "cat-old", Name = "Alt" };
        sut.SelectedAccount = new Account { Id = "acc-old", Name = "Alt" };
        sut.IsVariableAmount = true;

        await sut.ResetForCreateAsync();

        Assert.Null(sut.SelectedKategorie);
        Assert.NotEqual("acc-old", sut.SelectedAccount?.Id);
        Assert.Equal("acc-1", sut.SelectedAccount?.Id);
        Assert.False(sut.IsEditing);
        Assert.False(sut.IsVariableAmount);
    }

    [Fact]
    public void RecurringTransaction_LoadsVariableAmountFlag()
    {
        var categoryRepository = Substitute.For<ICategoryRepository>();
        var accountRepository = Substitute.For<IAccountRepository>();
        var sut = CreateSut(categoryRepository, accountRepository);

        sut.RecurringTransaction = new RecurringTransaction
        {
            Id = "rec-1",
            Betrag = 75m,
            IsVariableAmount = true,
            LastBookedAmount = 80m
        };

        Assert.True(sut.IsVariableAmount);
        Assert.Equal(75m.ToString("F2", System.Globalization.CultureInfo.CurrentCulture), sut.BetragText);
    }

    private static RecurringTransactionDetailViewModel CreateSut(
        ICategoryRepository categoryRepository,
        IAccountRepository accountRepository)
    {
        var localizationService = Substitute.For<ILocalizationService>();
        localizationService.GetString(Arg.Any<string>()).Returns(call => call.ArgNotNull<string>());

        return new RecurringTransactionDetailViewModel(
            new SaveRecurringTransactionDetailUseCase(
                Substitute.For<IRecurringTransactionRepository>(),
                Substitute.For<IRecurringGenerationService>(),
                accountRepository),
            new LoadRecurringTransactionDetailDataUseCase(categoryRepository, accountRepository),
            new AddRecurringExceptionUseCase(Substitute.For<IRecurringTransactionRepository>()),
            new RemoveRecurringExceptionUseCase(Substitute.For<IRecurringTransactionRepository>()),
            Substitute.For<ITransactionValidationService>(),
            Substitute.For<INavigationService>(),
            Substitute.For<IDialogService>(),
            localizationService,
            Substitute.For<IFeedbackService>(),
            Substitute.For<IAppEvents>(),
            clock: new FixedClock(new DateTime(2026, 7, 3)));
    }

    private sealed record ContractHarness(
        RecurringTransactionDetailViewModel Sut,
        IRecurringTransactionRepository Repo,
        IDialogService Dialogs,
        Finanzuebersicht.Presentation.Services.IProOverviewService Pro,
        Finanzuebersicht.Core.Licensing.ILicenseService License,
        ILocalNotificationService Notifications,
        IAppEvents Events);

    private static ContractHarness CreateContractSut(bool hasPro)
    {
        var categoryRepository = Substitute.For<ICategoryRepository>();
        categoryRepository.GetCategoriesAsync().Returns(Task.FromResult(new List<Category> { new() { Id = "cat-1", Name = "Sport" } }));
        var accountRepository = Substitute.For<IAccountRepository>();
        accountRepository.GetAccountsAsync().Returns(Task.FromResult(new List<Account> { new() { Id = "acc-1", Name = "Giro" } }));
        var repo = Substitute.For<IRecurringTransactionRepository>();
        repo.GetRecurringTransactionsAsync().Returns(new List<RecurringTransaction>());
        var license = Substitute.For<Finanzuebersicht.Core.Licensing.ILicenseService>();
        license.HasFeature(Arg.Any<Finanzuebersicht.Core.Licensing.AppFeature>()).Returns(hasPro);
        license.HasPro.Returns(hasPro);
        if (!hasPro)
        {
            license.When(l => l.EnsureFeature(Arg.Any<Finanzuebersicht.Core.Licensing.AppFeature>()))
                .Do(call => throw new Finanzuebersicht.Core.Licensing.FeatureGateException(call.ArgAt<Finanzuebersicht.Core.Licensing.AppFeature>(0), "gated"));
        }
        var loc = Substitute.For<ILocalizationService>();
        loc.GetString(Arg.Any<string>()).Returns(call => call.ArgAt<string>(0));
        loc.GetString(Arg.Any<string>(), Arg.Any<object[]>()).Returns(call =>
            call.ArgAt<string>(0) + " " + string.Join(" ", call.ArgAt<object[]>(1)));
        var dialogs = Substitute.For<IDialogService>();
        var pro = Substitute.For<Finanzuebersicht.Presentation.Services.IProOverviewService>();
        var notifications = Substitute.For<ILocalNotificationService>();
        notifications.IsAvailable.Returns(true);
        notifications.GetPendingIdsAsync().Returns((IReadOnlyList<string>)[]);
        var clock = new FixedClock(new DateTime(2026, 12, 10));
        var scheduler = new RecurringNotificationScheduler(
            notifications, InMemorySettings.Create(new Dictionary<string, string>()), repo, license, new RecurringNotificationPlanner(loc), clock);
        var events = Substitute.For<IAppEvents>();
        var sut = new RecurringTransactionDetailViewModel(
            new SaveRecurringTransactionDetailUseCase(repo, Substitute.For<IRecurringGenerationService>(), accountRepository, license),
            new LoadRecurringTransactionDetailDataUseCase(categoryRepository, accountRepository),
            new AddRecurringExceptionUseCase(repo),
            new RemoveRecurringExceptionUseCase(repo),
            new TransactionValidationService(),
            Substitute.For<INavigationService>(),
            dialogs,
            loc,
            Substitute.For<IFeedbackService>(),
            events,
            clock: clock,
            proOverview: pro,
            licenseService: license,
            recurringNotifications: scheduler);
        return new ContractHarness(sut, repo, dialogs, pro, license, notifications, events);
    }

    private static RecurringTransaction FitnessWithContract() => new()
    {
        Id = "rec-1",
        Titel = "Fitnessstudio",
        Betrag = 39.90m,
        KategorieId = "cat-1",
        AccountId = "acc-1",
        Startdatum = new DateTime(2026, 1, 1),
        Contract = new ContractTerms
        {
            MinimumTermEnd = new DateTime(2027, 3, 31),
            NoticePeriod = 3,
            NoticePeriodUnit = NoticePeriodUnit.Months,
            RenewalMonths = 12,
            CancellationReminderDays = 14
        }
    };

    [Fact]
    public async Task Save_PassesContractFromEditor()
    {
        var h = CreateContractSut(hasPro: true);
        await h.Sut.ResetForCreateAsync();
        h.Sut.BetragText = 39.90m.ToString("F2", System.Globalization.CultureInfo.CurrentCulture);
        h.Sut.Titel = "Fitnessstudio";
        h.Sut.SelectedKategorie = new Category { Id = "cat-1", Name = "Sport" };
        h.Sut.Contract.HasContract = true;
        h.Sut.Contract.MinimumTermEnd = new DateTime(2027, 3, 31);

        Assert.True(await h.Sut.TrySaveAsync());

        await h.Repo.Received(1).SaveRecurringTransactionAsync(NonNullArg.Is<RecurringTransaction>(r =>
            r.Contract != null && r.Contract.MinimumTermEnd == new DateTime(2027, 3, 31) && r.Contract.NoticePeriod == 3));
    }

    [Fact]
    public async Task Save_NoticePeriodZero_ShowsErrorAndDoesNotSave()
    {
        var h = CreateContractSut(hasPro: true);
        h.Sut.RecurringTransaction = FitnessWithContract();
        await h.Sut.LoadKategorienCommand.ExecuteAsync(null);
        h.Sut.Contract.NoticePeriodText = "0";

        Assert.False(await h.Sut.TrySaveAsync());

        await h.Dialogs.Received(1).ShowAlertAsync(Arg.Any<string>(), ResourceKeys.Err_VertragFrist, Arg.Any<string>());
        await h.Repo.DidNotReceive().SaveRecurringTransactionAsync(Arg.Any<RecurringTransaction>());
    }

    [Fact]
    public async Task Save_WithoutPro_ExistingContract_KeepsIt()
    {
        var h = CreateContractSut(hasPro: false);
        var existing = FitnessWithContract();
        var contract = existing.Contract;
        h.Sut.RecurringTransaction = existing;
        await h.Sut.LoadKategorienCommand.ExecuteAsync(null);
        h.Sut.Titel = "Gym";

        Assert.True(await h.Sut.TrySaveAsync());

        Assert.True(h.Sut.Contract.ShowReadOnly);
        await h.Repo.Received(1).SaveRecurringTransactionAsync(NonNullArg.Is<RecurringTransaction>(r =>
            r.Titel == "Gym" && ReferenceEquals(r.Contract, contract)));
    }

    [Fact]
    public async Task ShowContractsPro_OpensOverviewWithContractsReason()
    {
        var h = CreateContractSut(hasPro: false);

        await h.Sut.ShowContractsProCommand.ExecuteAsync(null);

        await h.Pro.Received(1).ShowAsync(Arg.Is<ProOverviewRequest>(r =>
            r.Reason == $"{ResourceKeys.Pro_ReasonFeature} {ResourceKeys.Pro_FeatureContracts}"));
    }

    [Fact]
    public async Task Save_WithoutPro_StoredContractEndsBeforeNewStart_StillSavesAndKeepsContract()
    {
        var h = CreateContractSut(hasPro: false);
        var existing = FitnessWithContract();
        var contract = existing.Contract;
        h.Sut.RecurringTransaction = existing;
        await h.Sut.LoadKategorienCommand.ExecuteAsync(null);
        h.Sut.Startdatum = new DateTime(2027, 5, 1);

        Assert.True(await h.Sut.TrySaveAsync());

        await h.Dialogs.DidNotReceive().ShowAlertAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>());
        await h.Repo.Received(1).SaveRecurringTransactionAsync(NonNullArg.Is<RecurringTransaction>(r =>
            ReferenceEquals(r.Contract, contract)));
    }

    [Fact]
    public async Task ShowContractsPro_AfterPurchase_UnlocksEditor()
    {
        var h = CreateContractSut(hasPro: false);
        await h.Sut.ResetForCreateAsync();
        Assert.True(h.Sut.Contract.IsLocked);
        h.Pro.ShowAsync(Arg.Any<ProOverviewRequest>()).Returns(_ =>
        {
            h.License.HasFeature(Arg.Any<Finanzuebersicht.Core.Licensing.AppFeature>()).Returns(true);
            return Task.CompletedTask;
        });

        await h.Sut.ShowContractsProCommand.ExecuteAsync(null);

        Assert.True(h.Sut.Contract.IsEditable);
        Assert.False(h.Sut.Contract.IsLocked);
    }

    // ── Preisverlauf (1.29 Paket 3) ──

    private static RecurringTransaction NetflixWithHistory() => new()
    {
        Id = "rec-n",
        Titel = "Netflix",
        Betrag = 17.99m,
        KategorieId = "cat-1",
        AccountId = "acc-1",
        Startdatum = new DateTime(2025, 1, 1),
        PriceHistory =
        [
            new PriceChange { ValidFrom = new DateTime(2025, 1, 1), Amount = 13.99m },
            new PriceChange { ValidFrom = new DateTime(2026, 11, 1), Amount = 17.99m },
            new PriceChange { ValidFrom = new DateTime(2026, 3, 1), Amount = 15.99m }
        ]
    };

    private static string D(int y, int m, int d) => new DateTime(y, m, d).ToString("d", System.Globalization.CultureInfo.CurrentCulture);

    [Fact]
    public void Load_PriceHistory_RowsNewestFirst_SeitAndBis()
    {
        var h = CreateContractSut(hasPro: true);

        h.Sut.RecurringTransaction = NetflixWithHistory();

        Assert.True(h.Sut.ShowPriceHistory);
        Assert.True(h.Sut.HasPriceHistory);
        Assert.Equal(
            [$"Lbl_PreisverlaufSeit {D(2026, 11, 1)}", $"Lbl_PreisverlaufBis {D(2026, 10, 31)}", $"Lbl_PreisverlaufBis {D(2026, 2, 28)}"],
            h.Sut.PriceHistoryRows.Select(r => r.DateText));
        Assert.Equal(17.99m, h.Sut.PriceHistoryRows[0].Entry.Amount);
    }

    [Fact]
    public async Task RemovePriceEntry_ThenSave_PassesReducedHistory()
    {
        var h = CreateContractSut(hasPro: true);
        h.Sut.RecurringTransaction = NetflixWithHistory();
        await h.Sut.LoadKategorienCommand.ExecuteAsync(null);

        h.Sut.RemovePriceEntryCommand.Execute(h.Sut.PriceHistoryRows[1]);

        Assert.Equal(2, h.Sut.PriceHistoryRows.Count);
        Assert.True(await h.Sut.TrySaveAsync());
        await h.Repo.Received(1).SaveRecurringTransactionAsync(NonNullArg.Is<RecurringTransaction>(r =>
            r.PriceHistory.Count == 2 && r.PriceHistory.All(p => p.Amount != 15.99m)));
    }

    [Fact]
    public async Task Free_ShowPriceHistoryFalse_SaveKeepsHistory()
    {
        var h = CreateContractSut(hasPro: false);
        h.Sut.RecurringTransaction = NetflixWithHistory();
        await h.Sut.LoadKategorienCommand.ExecuteAsync(null);

        Assert.False(h.Sut.ShowPriceHistory);
        Assert.True(await h.Sut.TrySaveAsync());
        await h.Repo.Received(1).SaveRecurringTransactionAsync(NonNullArg.Is<RecurringTransaction>(r => r.PriceHistory.Count == 3));
    }

    [Fact]
    public async Task Create_ShowPriceHistoryFalse()
    {
        var h = CreateContractSut(hasPro: true);

        await h.Sut.ResetForCreateAsync();

        Assert.False(h.Sut.ShowPriceHistory);
        Assert.Empty(h.Sut.PriceHistoryRows);
    }

    [Fact]
    public async Task ShowContractsPro_AfterPurchase_ShowsPriceHistory()
    {
        var h = CreateContractSut(hasPro: false);
        h.Sut.RecurringTransaction = NetflixWithHistory();
        h.Pro.ShowAsync(Arg.Any<ProOverviewRequest>()).Returns(_ =>
        {
            h.License.HasPro.Returns(true);
            h.License.HasFeature(Arg.Any<Finanzuebersicht.Core.Licensing.AppFeature>()).Returns(true);
            return Task.CompletedTask;
        });

        await h.Sut.ShowContractsProCommand.ExecuteAsync(null);

        Assert.True(h.Sut.ShowPriceHistory);
    }

    private sealed class FixedClock(DateTime today) : IClock
    {
        public DateTime Now => today;
        public DateTime Today => today.Date;
        public DateTime UtcNow => today.ToUniversalTime();
    }

    [Fact]
    public async Task Contract_RemindersSwitchedOff_HintTurnsThemOn()
    {
        var h = CreateContractSut(hasPro: true);
        h.Sut.RecurringTransaction = FitnessWithContract();
        await h.Sut.LoadKategorienCommand.ExecuteAsync(null);
        Assert.True(h.Sut.Contract.ShowReminderOffHint);

        h.Notifications.RequestPermissionAsync().Returns(true);
        h.Notifications.GetPermissionAsync().Returns(LocalNotificationPermission.Authorized);
        await h.Sut.EnableContractRemindersCommand.ExecuteAsync(null);

        Assert.False(h.Sut.Contract.ShowReminderOffHint);
        Assert.Contains(ResourceKeys.Lbl_VertragErinnerungAm, h.Sut.Contract.DeadlineText);
        await h.Dialogs.DidNotReceive().ShowConfirmationAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>());
    }

    [Fact]
    public async Task Contract_RemindersDeniedBySystem_OffersSystemSettings()
    {
        var h = CreateContractSut(hasPro: true);
        h.Sut.RecurringTransaction = FitnessWithContract();
        h.Notifications.RequestPermissionAsync().Returns(false);
        h.Dialogs.ShowConfirmationAsync(Arg.Any<string>(), ResourceKeys.Notif_PermissionDenied, Arg.Any<string>(), Arg.Any<string>()).Returns(true);

        await h.Sut.EnableContractRemindersCommand.ExecuteAsync(null);

        Assert.True(h.Sut.Contract.ShowReminderOffHint);
        await h.Notifications.Received(1).OpenSystemSettingsAsync();
    }

    [Fact]
    public async Task SkipNextInstanceAndRemoveException_NotifyDataChanged()
    {
        var h = CreateContractSut(hasPro: true);
        var order = FitnessWithContract();
        h.Repo.GetRecurringTransactionsAsync().Returns(new List<RecurringTransaction> { order });
        h.Sut.RecurringTransaction = order;

        await h.Sut.AddSkipNextInstanceCommand.ExecuteAsync(null);
        h.Events.Received(1).NotifyDataChanged();

        await h.Sut.RemoveExceptionCommand.ExecuteAsync(h.Sut.Exceptions[0]);
        h.Events.Received(2).NotifyDataChanged();
    }

    [Fact]
    public async Task Reload_AfterSelectionPopupCloses_KeepsWhatTheUserPicked()
    {
        var gate = Task.CompletedTask;
        var categories = Substitute.For<ICategoryRepository>();
        categories.GetCategoriesAsync().Returns(async _ =>
        {
            await gate;
            return new List<Category> { new() { Id = "cat-1", Name = "Miete" }, new() { Id = "cat-2", Name = "Sport" } };
        });
        var accounts = Substitute.For<IAccountRepository>();
        accounts.GetAccountsAsync().Returns(new List<Account> { new() { Id = "acc-1", Name = "Giro" }, new() { Id = "acc-2", Name = "Spar" } });
        var sut = CreateSut(categories, accounts);
        sut.RecurringTransaction = new RecurringTransaction { Id = "rec-1", KategorieId = "cat-1", AccountId = "acc-1" };
        await sut.LoadKategorienCommand.ExecuteAsync(null);

        var pending = new TaskCompletionSource();
        gate = pending.Task;
        var reload = sut.LoadKategorienCommand.ExecuteAsync(null);
        sut.SelectedKategorie = sut.Kategorien.Single(k => k.Id == "cat-2");
        sut.SelectedAccount = sut.Accounts.Single(a => a.Id == "acc-2");
        pending.SetResult();
        await reload;

        Assert.Equal("cat-2", sut.SelectedKategorie?.Id);
        Assert.Equal("acc-2", sut.SelectedAccount?.Id);
    }
}
