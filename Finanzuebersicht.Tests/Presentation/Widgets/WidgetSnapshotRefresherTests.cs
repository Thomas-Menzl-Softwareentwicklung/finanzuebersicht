using System.Globalization;
using Finanzuebersicht.Application.UseCases.Dashboard;
using Finanzuebersicht.Application.UseCases.SparZiele;
using Finanzuebersicht.Application.UseCases.Widgets;
using Finanzuebersicht.Core.Licensing;
using Finanzuebersicht.Core.Services;
using Finanzuebersicht.Models;
using Finanzuebersicht.Presentation.Services;
using Finanzuebersicht.Presentation.Services.Widgets;
using Finanzuebersicht.Tests.TestHelpers;

namespace Finanzuebersicht.Tests.Presentation.Widgets;

public class WidgetSnapshotRefresherTests
{
    private sealed class RecordingWriter(bool supported = true) : IWidgetSnapshotWriter
    {
        public List<string> Written { get; } = [];
        public bool IsSupported => supported;
        public void Write(string json) { lock (Written) Written.Add(json); }
    }

    private sealed class CountingReloader : IWidgetTimelineReloader
    {
        public int Calls;
        public void ReloadAll() => Interlocked.Increment(ref Calls);
    }

    private readonly IBudgetRepository _budgets = Substitute.For<IBudgetRepository>();
    private readonly RecordingWriter _writer = new();
    private readonly CountingReloader _reloader = new();
    private readonly InMemoryWidgetSettingsStore _settings = new();
    private readonly ILicenseService _license = Substitute.For<ILicenseService>();
    private readonly IDisplayCurrencyService _currency = Substitute.For<IDisplayCurrencyService>();

    public WidgetSnapshotRefresherTests()
    {
        _budgets.GetBudgetsAsync().Returns(_ => [new CategoryBudget { KategorieId = "food", Betrag = 300m }]);
        _currency.CurrencyCode.Returns("EUR");
    }

    private WidgetSnapshotRefresher Create(IWidgetSnapshotWriter? writer = null, TimeSpan? debounce = null, IBudgetRepository? budgets = null)
    {
        var clock = new FixedClock(new DateTime(2026, 12, 20));
        var transactions = Substitute.For<ITransactionRepository>();
        transactions.GetTransactionsAsync(Arg.Any<DateTime>(), Arg.Any<DateTime>()).Returns(_ => new List<Transaction>());
        var recurring = Substitute.For<IRecurringTransactionRepository>();
        recurring.GetRecurringTransactionsAsync().Returns(_ => new List<RecurringTransaction>());
        var categories = Substitute.For<ICategoryRepository>();
        categories.GetCategoriesAsync().Returns(_ => new List<Category>());
        var goals = Substitute.For<ISparZielRepository>();
        goals.GetSparZieleAsync().Returns(_ => new List<SparZiel>());
        var build = new BuildWidgetSnapshotUseCase(
            new LoadFreeToSpendUseCase(budgets ?? _budgets, transactions, recurring, clock),
            new LoadSparZieleUseCase(goals, transactions, clock),
            categories,
            recurring,
            clock);
        return new WidgetSnapshotRefresher(build, writer ?? _writer, _reloader, _settings, _license, _currency,
            debounce: debounce ?? TimeSpan.FromMilliseconds(50));
    }

    [Fact]
    public async Task RefreshNow_WritesSnapshotAndReloads()
    {
        await Create().RefreshNowAsync();

        var json = Assert.Single(_writer.Written);
        Assert.Contains("\"currencyCode\":\"EUR\"", json);
        Assert.Equal(1, _reloader.Calls);
    }

    [Fact]
    public async Task RefreshNow_WriterNotSupported_DoesNothing()
    {
        var writer = new RecordingWriter(supported: false);

        await Create(writer).RefreshNowAsync();

        Assert.Empty(writer.Written);
        Assert.Equal(0, _reloader.Calls);
        await _budgets.DidNotReceive().GetBudgetsAsync();
    }

    [Fact]
    public async Task RequestRefresh_ManyCallsWithinDebounce_WritesOnce()
    {
        var sut = Create();

        for (var i = 0; i < 10; i++)
            sut.RequestRefresh();
        await Task.Delay(400);

        Assert.Single(_writer.Written);
        Assert.Equal(1, _reloader.Calls);
    }

    [Fact]
    public async Task RequestRefresh_ConcurrentCalls_NeverThrow()
    {
        var sut = Create(debounce: TimeSpan.FromSeconds(5));
        var start = new ManualResetEventSlim();
        var errors = 0;

        var threads = Enumerable.Range(0, 8).Select(_ => new Thread(() =>
        {
            start.Wait();
            for (var i = 0; i < 5000; i++)
            {
                try { sut.RequestRefresh(); }
                catch (ObjectDisposedException) { Interlocked.Increment(ref errors); }
            }
        })).ToList();
        threads.ForEach(t => t.Start());
        start.Set();
        threads.ForEach(t => t.Join());

        Assert.Equal(0, errors);
        await Task.CompletedTask;
    }

    [Fact]
    public async Task RefreshNow_BuildThrows_LogsAndDoesNotThrow()
    {
        var failing = Substitute.For<IBudgetRepository>();
        failing.GetBudgetsAsync().Returns<List<CategoryBudget>>(_ => throw new InvalidOperationException("boom"));

        await Create(budgets: failing).RefreshNowAsync();

        Assert.Empty(_writer.Written);
        Assert.Equal(0, _reloader.Calls);
    }

    [Fact]
    public async Task RefreshNow_PassesHideOnLockScreenHasProAndLanguage()
    {
        _settings.HideOnLockScreen = false;
        _license.HasPro.Returns(true);
        var previous = CultureInfo.CurrentUICulture;
        CultureInfo.CurrentUICulture = new CultureInfo("fr-FR");
        try
        {
            await Create().RefreshNowAsync();
        }
        finally
        {
            CultureInfo.CurrentUICulture = previous;
        }

        var json = Assert.Single(_writer.Written);
        Assert.Contains("\"hideOnLockScreen\":false", json);
        Assert.Contains("\"hasPro\":true", json);
        Assert.Contains("\"languageCode\":\"fr\"", json);
    }
}
