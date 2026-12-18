using Finanzuebersicht.Application.UseCases.Backup;
using Finanzuebersicht.Application.UseCases.RecurringTransactions;
using Finanzuebersicht.Core.Services;
using Finanzuebersicht.Models;
using Finanzuebersicht.Navigation;
using Finanzuebersicht.Presentation.Services;
using Finanzuebersicht.ViewModels;

namespace Finanzuebersicht.Tests.ViewModels;

/// <summary>Widgets, planned notifications and the sidebar only refresh on <see cref="IAppEvents.DataChanged"/>.</summary>
public class DataChangeNotificationTests
{
    private readonly IAppEvents _events = Substitute.For<IAppEvents>();
    private readonly IDialogService _dialogs = Substitute.For<IDialogService>();
    private readonly ILocalizationService _loc = Substitute.For<ILocalizationService>();

    public DataChangeNotificationTests()
    {
        _loc.GetString(Arg.Any<string>()).Returns(c => c.ArgAt<string>(0));
        _dialogs.ShowConfirmationAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>()).Returns(true);
    }

    [Fact]
    public async Task ShiftInstance_NotifiesDataChanged()
    {
        var repository = Substitute.For<IRecurringTransactionRepository>();
        repository.GetRecurringTransactionsAsync().Returns(new List<RecurringTransaction> { new() { Id = "rent", Titel = "Miete" } });
        var sut = new RecurringInstanceShiftViewModel(
            new ShiftRecurringInstanceUseCase(repository), Substitute.For<INavigationService>(), _dialogs, _loc, appEvents: _events);
        sut.ApplyQueryAttributes(new Dictionary<string, object>
        {
            [NavigationQueryKeys.RecurringId] = "rent",
            [NavigationQueryKeys.InstanceDate] = new DateTime(2026, 12, 20)
        });

        await sut.SaveCommand.ExecuteAsync(null);

        _events.Received(1).NotifyDataChanged();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task RestoreBackup_NotifiesOnlyOnSuccess(bool success)
    {
        var backups = Substitute.For<IBackupService>();
        backups.RestoreBackupAsync(Arg.Any<string>(), Arg.Any<string>()).Returns(new RestoreResult { Success = success });
        var sut = new BackupListViewModel(
            new ListBackupsUseCase(backups), new RestoreBackupUseCase(backups), Substitute.For<ISettingsService>(),
            _dialogs, _loc, Substitute.For<INavigationService>(), appEvents: _events);
        _loc.GetString(Arg.Any<string>(), Arg.Any<object[]>()).Returns(c => c.ArgAt<string>(0));

        await sut.RestoreBackupCommand.ExecuteAsync(new BackupMetadata { Id = "b1" });

        _events.Received(success ? 1 : 0).NotifyDataChanged();
    }
}
