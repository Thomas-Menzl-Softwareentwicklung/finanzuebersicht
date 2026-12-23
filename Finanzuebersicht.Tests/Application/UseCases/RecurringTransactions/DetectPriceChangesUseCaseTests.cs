using Finanzuebersicht.Application.UseCases.RecurringTransactions;
using Finanzuebersicht.Application.UseCases.Sync;
using Finanzuebersicht.Application.UseCases.Transactions;
using Finanzuebersicht.Constants;
using Finanzuebersicht.Core.Sync;
using Finanzuebersicht.Models;
using Finanzuebersicht.Tests.TestHelpers;

namespace Finanzuebersicht.Tests.Application.UseCases.RecurringTransactions;

public class DetectPriceChangesUseCaseTests
{
    private static readonly DateTime Today = new(2026, 12, 10);

    private readonly IRecurringTransactionRepository _recurrings = Substitute.For<IRecurringTransactionRepository>();
    private readonly ITransactionRepository _transactions = Substitute.For<ITransactionRepository>();
    private readonly ICloudSyncOrchestrator _sync = Substitute.For<ICloudSyncOrchestrator>();
    private readonly List<RecurringTransaction> _recurringList = [];
    private readonly List<Transaction> _bookings = [];

    public DetectPriceChangesUseCaseTests()
    {
        _recurrings.GetRecurringTransactionsAsync().Returns(_ => _recurringList.ToList());
        _transactions.GetTransactionsAsync(Arg.Any<DateTime>(), Arg.Any<DateTime>())
            .Returns(ci => _bookings.Where(b => b.Datum >= ci.ArgAt<DateTime>(0) && b.Datum <= ci.ArgAt<DateTime>(1)).ToList());
    }

    private DetectPriceChangesUseCase CreateSut() => new(_recurrings, _transactions, new FixedClock(Today), _sync);

    private RecurringTransaction AddRecurring(string id)
    {
        var r = new RecurringTransaction { Id = id, Titel = id, Betrag = 13.99m, Startdatum = new DateTime(2025, 1, 1) };
        _recurringList.Add(r);
        return r;
    }

    private void AddBookings(string recurringId, DateTime first, params decimal[] amounts)
    {
        for (var i = 0; i < amounts.Length; i++)
            _bookings.Add(new Transaction { Id = $"{recurringId}-{i}", DauerauftragId = recurringId, Datum = first.AddMonths(i), Betrag = amounts[i] });
    }

    [Fact]
    public async Task Execute_NetflixHistory_SavesOnceWithEntriesAndWatermark()
    {
        var r = AddRecurring("netflix");
        AddBookings("netflix", new DateTime(2026, 7, 1), 13.99m, 13.99m, 13.99m, 13.99m, 15.99m, 15.99m);

        var saved = await CreateSut().ExecuteAsync();

        Assert.Equal(1, saved);
        await _recurrings.Received(1).SaveRecurringTransactionAsync(r);
        await _sync.Received(1).NotifyLocalUpsertAsync(SyncEntityType.RecurringTransaction, "netflix", Arg.Any<CancellationToken>());
        Assert.Equal([13.99m, 15.99m], r.PriceHistory.Select(p => p.Amount));
        Assert.Equal(new DateTime(2026, 12, 1), r.PriceCheckedUntil);
        Assert.NotNull(r.UpdatedAt);
    }

    [Fact]
    public async Task Execute_NothingNew_SavesNothing()
    {
        AddRecurring("netflix");
        AddBookings("netflix", new DateTime(2026, 7, 1), 13.99m, 13.99m, 13.99m, 13.99m, 15.99m, 15.99m);
        var sut = CreateSut();
        await sut.ExecuteAsync();
        _recurrings.ClearReceivedCalls();

        var saved = await sut.ExecuteAsync();

        Assert.Equal(0, saved);
        await _recurrings.DidNotReceive().SaveRecurringTransactionAsync(Arg.Any<RecurringTransaction>());
    }

    [Fact]
    public async Task Execute_ErrorOnOne_ContinuesWithOthers()
    {
        var broken = AddRecurring("broken");
        var ok = AddRecurring("ok");
        AddBookings("broken", new DateTime(2026, 9, 1), 13.99m, 13.99m, 15.99m, 15.99m);
        AddBookings("ok", new DateTime(2026, 9, 1), 13.99m, 13.99m, 15.99m, 15.99m);
        _recurrings.SaveRecurringTransactionAsync(broken).Returns(Task.FromException(new IOException("disk")));

        var saved = await CreateSut().ExecuteAsync();

        Assert.Equal(1, saved);
        await _recurrings.Received(1).SaveRecurringTransactionAsync(ok);
    }

    [Fact]
    public async Task ExecuteFor_EditedOldBooking_RewindsWatermarkAndDetects()
    {
        var r = AddRecurring("netflix");
        r.PriceCheckedUntil = new DateTime(2026, 12, 1);
        // Bookings were all 13.99 when checked; the user corrected the last two to 15.99 afterwards.
        AddBookings("netflix", new DateTime(2026, 7, 1), 13.99m, 13.99m, 13.99m, 13.99m, 15.99m, 15.99m);

        await CreateSut().ExecuteForAsync("netflix", editedBookingDate: new DateTime(2026, 11, 1));

        Assert.Equal([13.99m, 15.99m], r.PriceHistory.Select(p => p.Amount));
        Assert.Equal(new DateTime(2026, 12, 1), r.PriceCheckedUntil);
        await _recurrings.Received(1).SaveRecurringTransactionAsync(r);
    }

    [Fact]
    public async Task ExecuteFor_UnknownId_DoesNothing()
    {
        await CreateSut().ExecuteForAsync("missing");

        await _recurrings.DidNotReceive().SaveRecurringTransactionAsync(Arg.Any<RecurringTransaction>());
    }

    [Fact]
    public async Task BookDue_CallsDetectionForThatRecurring()
    {
        var r = AddRecurring("netflix");
        r.AccountId = "acc-1";
        r.Betrag = 15.99m;
        AddBookings("netflix", new DateTime(2026, 8, 1), 13.99m, 13.99m, 13.99m, 15.99m);
        _transactions.When(t => t.SaveTransactionAsync(Arg.Any<Transaction>()))
            .Do(ci => _bookings.Add(ci.Arg<Transaction>()));
        var sut = new BookDueRecurringInstanceUseCase(
            _recurrings, _transactions, Substitute.For<IAccountRepository>(), _sync, CreateSut());

        var result = await sut.ExecuteAsync("netflix", new DateTime(2026, 12, 1));

        Assert.True(result.IsSuccess);
        Assert.Equal([13.99m, 15.99m], r.PriceHistory.Select(p => p.Amount));
    }

    [Fact]
    public async Task SaveTransaction_LinkedToRecurring_RunsDetection()
    {
        var r = AddRecurring("netflix");
        AddBookings("netflix", new DateTime(2026, 8, 1), 13.99m, 13.99m, 13.99m, 15.99m);
        var edited = _bookings[^2];
        var accounts = Substitute.For<IAccountRepository>();
        accounts.GetAccountsAsync().Returns(new List<Account> { new() { Id = "acc-1" } });
        var sut = new SaveTransactionDetailUseCase(_transactions, accounts, _sync, CreateSut());

        var result = await sut.ExecuteAsync(edited, 15.99m, edited.Titel, edited.Datum, "cat", "acc-1", TransactionType.Ausgabe, "");

        Assert.True(result.IsSuccess);
        Assert.Equal([13.99m, 15.99m], r.PriceHistory.Select(p => p.Amount));
        Assert.Equal(new DateTime(2026, 10, 1), r.PriceHistory[^1].ValidFrom);
    }

    [Fact]
    public async Task SaveTransaction_Unlinked_DoesNotTouchRecurrings()
    {
        AddRecurring("netflix");
        var accounts = Substitute.For<IAccountRepository>();
        accounts.GetAccountsAsync().Returns(new List<Account> { new() { Id = "acc-1" } });
        var sut = new SaveTransactionDetailUseCase(_transactions, accounts, _sync, CreateSut());

        await sut.ExecuteAsync(null, 5m, "Kaffee", Today, "cat", "acc-1", TransactionType.Ausgabe, "");

        await _recurrings.DidNotReceive().GetRecurringTransactionsAsync();
    }

    [Fact]
    public async Task Execute_OnlyWatermarkMoved_KeepsUpdatedAtAndDoesNotSync()
    {
        var r = AddRecurring("rent");
        var edited = new DateTime(2026, 11, 2, 8, 0, 0, DateTimeKind.Utc);
        r.UpdatedAt = edited;
        AddBookings("rent", new DateTime(2026, 10, 1), 850m, 850m, 850m);

        await CreateSut().ExecuteAsync();

        Assert.Equal(new DateTime(2026, 12, 1), r.PriceCheckedUntil);
        await _recurrings.Received(1).SaveRecurringTransactionAsync(r);
        // Stamping would let this copy win over an edit made on another device.
        Assert.Equal(edited, r.UpdatedAt);
        await _sync.DidNotReceive().NotifyLocalUpsertAsync(Arg.Any<SyncEntityType>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
    }
}
