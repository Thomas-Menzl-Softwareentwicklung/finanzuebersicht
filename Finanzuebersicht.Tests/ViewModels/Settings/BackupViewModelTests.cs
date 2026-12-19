using Finanzuebersicht.Application.UseCases.Backup;
using Finanzuebersicht.Application.UseCases.Export;
using Finanzuebersicht.Core.Licensing;
using Finanzuebersicht.Models;
using Finanzuebersicht.Core.Constants;
using Finanzuebersicht.Navigation;
using Finanzuebersicht.Resources.Strings;
using Finanzuebersicht.Tests.TestHelpers;
using Finanzuebersicht.ViewModels;

namespace Finanzuebersicht.Tests.ViewModels.Settings;

public class BackupViewModelTests
{
    [Fact]
    public async Task CreateBackup_WhenSuccessful_ShowsSuccessAlert()
    {
        using var settingsScope = new SettingsScope(nameof(BackupViewModelTests));
        var backupService = Substitute.For<IBackupService>();
        backupService.CreateBackupAsync(Arg.Any<string?>())
            .Returns(Task.FromResult(new BackupMetadata
            {
                EntityCounts = new Dictionary<string, int>
                {
                    [BackupEntityKeys.Categories] = 2,
                    [BackupEntityKeys.Transactions] = 3,
                    [BackupEntityKeys.Recurring] = 4
                }
            }));

        var dialogService = CreateDialogService();
        var sut = CreateSut(settingsScope.Settings, backupService, dialogService);

        await sut.CreateBackupCommand.ExecuteAsync(null);

        await backupService.Received(1).CreateBackupAsync(Arg.Any<string?>());
        await dialogService.Received(1).ShowAlertAsync(
            ResourceKeys.Msg_BackupSuccessTitle,
            Arg.Any<string>(),
            ResourceKeys.Btn_OK);
    }

    [Fact]
    public async Task ExportAsCSV_WhenFileSaverNull_DoesNothing()
    {
        using var settingsScope = new SettingsScope(nameof(BackupViewModelTests));
        var backupService = Substitute.For<IBackupService>();
        var dialogService = CreateDialogService();
        var sut = CreateSut(
            settingsScope.Settings,
            backupService,
            dialogService,
            fileSaver: null,
            clock: new FixedClock(new DateTime(2026, 3, 15)));

        await sut.ExportAsCSVCommand.ExecuteAsync(null);

        await backupService.DidNotReceive().ExportAsCSVAsync();
        await dialogService.DidNotReceive().ShowAlertAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>());
    }

    [Fact]
    public async Task RestoreBackup_NavigatesToBackupListRoute()
    {
        using var settingsScope = new SettingsScope(nameof(BackupViewModelTests));
        var navigationService = Substitute.For<INavigationService>();
        var sut = CreateSut(
            settingsScope.Settings,
            Substitute.For<IBackupService>(),
            CreateDialogService(),
            navigationService: navigationService);

        await sut.RestoreBackupCommand.ExecuteAsync(null);

        await navigationService.Received(1).GoToAsync(
            Routes.BackupList,
            Arg.Is<IDictionary<string, object>?>(parameters => parameters == null));
    }

    [Fact]
    public async Task BrowseBackups_WhenNoBackups_ShowsEmptyAlert()
    {
        using var settingsScope = new SettingsScope(nameof(BackupViewModelTests));
        var backupService = Substitute.For<IBackupService>();
        backupService.ListBackupsAsync(Arg.Any<string>())
            .Returns(Task.FromResult<IEnumerable<BackupMetadata>>(Array.Empty<BackupMetadata>()));

        var dialogService = CreateDialogService();
        var sut = CreateSut(settingsScope.Settings, backupService, dialogService);

        await sut.BrowseBackupsCommand.ExecuteAsync(null);

        await dialogService.Received(1).ShowAlertAsync(
            ResourceKeys.Msg_NoBackupsTitle,
            ResourceKeys.Msg_NoBackupsDesc,
            ResourceKeys.Btn_OK);
    }

    [Fact]
    public void RefreshLastBackupInfo_PicksUpBackupMadeElsewhere()
    {
        using var settingsScope = new SettingsScope(nameof(BackupViewModelTests));
        var sut = CreateSut(settingsScope.Settings, Substitute.For<IBackupService>(), CreateDialogService());
        Assert.Equal(ResourceKeys.Stn_NoBackupYet, sut.LastBackupInfo);

        settingsScope.Settings.Set(SettingsKeys.LastBackupTime, DateTime.UtcNow.ToString("O"));
        sut.RefreshLastBackupInfo();

        Assert.Equal(ResourceKeys.Stn_LastBackupSeconds, sut.LastBackupInfo);
    }

    private sealed record ExportSetup(BackupViewModel Sut, IFileSaver FileSaver, ITransactionExportSheetService Sheet, IDialogService Dialogs, List<bool> SheetResults);

    /// <summary>Pro user, one transaction last year; the fake sheet presses „Exportieren“ once and records the result.</summary>
    private static ExportSetup CreateExportSut(FileSaverResult saveResult, bool withTransaction = true)
    {
        using var settingsScope = new SettingsScope(nameof(BackupViewModelTests) + "Export");
        var transactions = Substitute.For<ITransactionRepository>();
        transactions.GetTransactionsAsync(Arg.Any<DateTime>(), Arg.Any<DateTime>()).Returns(Task.FromResult(withTransaction
            ? new List<Transaction> { new() { Id = "t1", Titel = "Miete", Betrag = 800m, KategorieId = "c1", Datum = new DateTime(2025, 5, 1) } }
            : new List<Transaction>()));
        var categories = Substitute.For<ICategoryRepository>();
        categories.GetCategoriesAsync().Returns([new Category { Id = "c1", Name = "Wohnen" }]);
        var accounts = Substitute.For<IAccountRepository>();
        accounts.GetAccountsAsync().Returns(Task.FromResult(new List<Account>()));

        var license = Substitute.For<ILicenseService>();
        license.HasFeature(AppFeature.FilteredExport).Returns(true);
        var fileSaver = Substitute.For<IFileSaver>();
        fileSaver.SaveAsync(Arg.Any<string>(), Arg.Any<Stream>(), Arg.Any<CancellationToken>()).Returns(Task.FromResult(saveResult));
        var sheetResults = new List<bool>();
        var sheet = Substitute.For<ITransactionExportSheetService>();
        sheet.ShowAsync(Arg.Any<TransactionExportViewModel>(), Arg.Any<Func<Task<bool>>>())
            .Returns(async call =>
            {
                var closed = await call.ArgAt<Func<Task<bool>>>(1)();
                sheetResults.Add(closed);
                return closed;
            });
        var dialogs = CreateDialogService();
        var exportVm = new TransactionExportViewModel(
            new ExportTransactionsCsvUseCase(transactions, categories, accounts),
            CreateLocalizationService(),
            new FixedClock(new DateTime(2026, 12, 19)));

        var sut = new BackupViewModel(
            settingsScope.Settings,
            new CreateBackupUseCase(Substitute.For<IBackupService>()),
            new ListBackupsUseCase(Substitute.For<IBackupService>()),
            new ExportCsvUseCase(Substitute.For<IBackupService>()),
            dialogs,
            CreateLocalizationService(),
            Substitute.For<INavigationService>(),
            fileSaver,
            licenseService: license,
            exportViewModel: exportVm,
            exportSheet: sheet);
        return new ExportSetup(sut, fileSaver, sheet, dialogs, sheetResults);
    }

    [Fact]
    public async Task ExportFiltered_SavesWhileTheSheetIsOpen_AndClosesItAfterwards()
    {
        var setup = CreateExportSut(new FileSaverResult(true, "/tmp/x.csv", null));

        await setup.Sut.ExportFilteredCommand.ExecuteAsync(null);

        await setup.FileSaver.Received(1).SaveAsync("Finanzuebersicht_Export_2025-01-01_2025-12-31.csv", Arg.Any<Stream>(), Arg.Any<CancellationToken>());
        Assert.Equal([true], setup.SheetResults);
        await setup.Dialogs.Received(1).ShowAlertAsync(ResourceKeys.Msg_CSVExportedTitle, Arg.Any<string>(), Arg.Any<string>());
    }

    [Fact]
    public async Task ExportFiltered_CancelledSaveDialog_KeepsTheSheetOpen()
    {
        var setup = CreateExportSut(new FileSaverResult(false, null, new OperationCanceledException()));

        await setup.Sut.ExportFilteredCommand.ExecuteAsync(null);

        Assert.Equal([false], setup.SheetResults);
        await setup.Dialogs.DidNotReceive().ShowAlertAsync(ResourceKeys.Msg_CSVExportedTitle, Arg.Any<string>(), Arg.Any<string>());
    }

    [Fact]
    public async Task ExportFiltered_NoMatches_SaysSoAndKeepsTheSheetOpen()
    {
        var setup = CreateExportSut(new FileSaverResult(true, "/tmp/x.csv", null), withTransaction: false);

        await setup.Sut.ExportFilteredCommand.ExecuteAsync(null);

        Assert.Equal([false], setup.SheetResults);
        await setup.FileSaver.DidNotReceive().SaveAsync(Arg.Any<string>(), Arg.Any<Stream>(), Arg.Any<CancellationToken>());
        await setup.Dialogs.Received(1).ShowAlertAsync(ResourceKeys.Title_TransaktionenExportieren, ResourceKeys.Msg_ExportKeineBuchungen, Arg.Any<string>());
    }

    private static BackupViewModel CreateSut(
        ISettingsService settings,
        IBackupService backupService,
        IDialogService dialogService,
        INavigationService? navigationService = null,
        IFileSaver? fileSaver = null,
        IClock? clock = null)
        => new(
            settings,
            new CreateBackupUseCase(backupService),
            new ListBackupsUseCase(backupService),
            new ExportCsvUseCase(backupService),
            dialogService,
            CreateLocalizationService(),
            navigationService ?? Substitute.For<INavigationService>(),
            fileSaver,
            clock);

    private static IDialogService CreateDialogService()
    {
        var dialogService = Substitute.For<IDialogService>();
        dialogService.ShowAlertAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>())
            .Returns(Task.CompletedTask);
        return dialogService;
    }

    private static ILocalizationService CreateLocalizationService()
    {
        var localizationService = Substitute.For<ILocalizationService>();
        localizationService.GetString(Arg.Any<string>()).Returns(call => call.ArgNotNull<string>());
        localizationService.GetString(Arg.Any<string>(), Arg.Any<object[]>()).Returns(call => call.ArgAtNotNull<string>(0));
        return localizationService;
    }
}
