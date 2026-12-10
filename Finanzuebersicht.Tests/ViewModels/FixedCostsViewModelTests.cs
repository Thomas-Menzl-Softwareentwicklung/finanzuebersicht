using System.Globalization;
using Finanzuebersicht.Application.UseCases.RecurringTransactions;
using Finanzuebersicht.Core.Licensing;
using Finanzuebersicht.Models;
using Finanzuebersicht.Navigation;
using Finanzuebersicht.Resources.Strings;
using Finanzuebersicht.ViewModels;

namespace Finanzuebersicht.Tests.ViewModels;

public class FixedCostsViewModelTests
{
    private static readonly DateTime Today = new(2026, 12, 6);

    private static RecurringTransaction Expense(
        string titel,
        decimal betrag,
        string kategorieId,
        RecurrenceInterval interval = RecurrenceInterval.Monthly,
        int factor = 1) => new()
    {
        Titel = titel,
        Betrag = betrag,
        KategorieId = kategorieId,
        Typ = TransactionType.Ausgabe,
        Interval = interval,
        IntervalFactor = factor,
        Startdatum = new DateTime(2025, 1, 1),
        Aktiv = true
    };

    private sealed class Harness
    {
        public required FixedCostsViewModel Sut { get; init; }
        public required ILicenseService License { get; init; }
        public required IProOverviewService ProOverview { get; init; }
        public required INavigationService Navigation { get; init; }
    }

    private static Harness Create(
        List<RecurringTransaction> recurring,
        List<Category>? categories = null,
        bool hasPro = false,
        string currency = "de-DE")
    {
        var recurringRepository = Substitute.For<IRecurringTransactionRepository>();
        recurringRepository.GetRecurringTransactionsAsync().Returns(recurring);
        var categoryRepository = Substitute.For<ICategoryRepository>();
        categoryRepository.GetCategoriesAsync().Returns(categories ?? []);
        var useCase = new LoadFixedCostsUseCase(recurringRepository, categoryRepository, new FixedClock(Today));

        var loc = Substitute.For<ILocalizationService>();
        loc.GetString(Arg.Any<string>()).Returns(call => call.ArgAt<string>(0));
        loc.GetString(Arg.Any<string>(), Arg.Any<object[]>())
            .Returns(call => $"{call.ArgAt<string>(0)}({string.Join("|", call.ArgAt<object[]>(1))})");

        var license = Substitute.For<ILicenseService>();
        license.HasPro.Returns(hasPro);
        var proOverview = Substitute.For<IProOverviewService>();
        proOverview.ShowAsync(Arg.Any<ProOverviewRequest>()).Returns(Task.CompletedTask);
        var navigation = Substitute.For<INavigationService>();
        var currencyService = Substitute.For<IDisplayCurrencyService>();
        currencyService.FormatCulture.Returns(CultureInfo.GetCultureInfo(currency));

        var sut = new FixedCostsViewModel(
            useCase,
            loc,
            Substitute.For<IDialogService>(),
            navigation,
            license,
            proOverview,
            currencyService,
            clock: new FixedClock(Today));
        return new Harness { Sut = sut, License = license, ProOverview = proOverview, Navigation = navigation };
    }

    private static readonly List<Category> Categories =
    [
        new() { Id = "wohnen", Name = "Wohnen", Color = "#007AFF" },
        new() { Id = "abos", Name = "Abos", Color = "#5856D6" },
        new() { Id = "vers", Name = "Versicherungen", Color = "#FF9500" },
        new() { Id = "mobil", Name = "Mobilität", Color = "#34C759" },
        new() { Id = "handy", Name = "Telefon", Color = "#FF2D55" }
    ];

    [Fact]
    public async Task Load_FormatsTotalsInDisplayCurrency()
    {
        var h = Create([Expense("Miete", 850m, "wohnen"), Expense("Zeitung", 288m, "abos", RecurrenceInterval.Yearly)], Categories);

        await h.Sut.LoadCommand.ExecuteAsync(null);

        Assert.Equal(874m.ToString("C", CultureInfo.GetCultureInfo("de-DE")), h.Sut.MonthlyTotalText);
        Assert.Equal(10488m.ToString("C", CultureInfo.GetCultureInfo("de-DE")), h.Sut.YearlyTotalText);
        Assert.True(h.Sut.HasItems);
    }

    [Theory]
    [InlineData("en-US")]
    [InlineData("ja-JP")]
    [InlineData("de-CH")]
    public async Task Load_ForeignDisplayCurrency_FormatsWithoutConverting(string culture)
    {
        var h = Create([Expense("Rent", 1200m, "wohnen")], Categories, currency: culture);

        await h.Sut.LoadCommand.ExecuteAsync(null);

        Assert.Contains(CultureInfo.GetCultureInfo(culture).NumberFormat.CurrencySymbol, h.Sut.MonthlyTotalText);
        Assert.Equal(1200m.ToString("C", CultureInfo.GetCultureInfo(culture)), h.Sut.MonthlyTotalText);
        Assert.Equal(14400m.ToString("C", CultureInfo.GetCultureInfo(culture)), h.Sut.YearlyTotalText);
    }

    [Fact]
    public async Task Load_RowSubtitle_ShowsIntervalAndPerOccurrenceAmountWhenNotMonthly()
    {
        var de = CultureInfo.GetCultureInfo("de-DE");
        var h = Create([
            Expense("Miete", 850m, "wohnen"),
            Expense("Zeitung", 288m, "abos", RecurrenceInterval.Yearly),
            Expense("Verein", 30m, "abos", RecurrenceInterval.Monthly, factor: 2)
        ], Categories);

        await h.Sut.LoadCommand.ExecuteAsync(null);

        var miete = h.Sut.Items.Single(i => i.Title == "Miete");
        Assert.Equal(ResourceKeys.RecurrenceInterval_Monthly, miete.Subtitle);
        Assert.Equal(850m.ToString("C", de), miete.MonthlyAmountText);

        var zeitung = h.Sut.Items.Single(i => i.Title == "Zeitung");
        Assert.Equal(
            $"{ResourceKeys.Lbl_FixkostenAufMonatGerechnet}({ResourceKeys.RecurrenceInterval_Yearly}|{288m.ToString("C", de)})",
            zeitung.Subtitle);
        Assert.Equal(24m.ToString("C", de), zeitung.MonthlyAmountText);

        var verein = h.Sut.Items.Single(i => i.Title == "Verein");
        Assert.StartsWith($"{ResourceKeys.Lbl_FixkostenAufMonatGerechnet}({ResourceKeys.Lbl_FixkostenAlleMonate}(2)|", verein.Subtitle);
    }

    [Fact]
    public async Task Load_VariableAmount_IsMarked()
    {
        var strom = Expense("Strom", 70m, "wohnen");
        strom.IsVariableAmount = true;
        strom.LastBookedAmount = 72m;
        var h = Create([strom], Categories);

        await h.Sut.LoadCommand.ExecuteAsync(null);

        Assert.EndsWith(ResourceKeys.Lbl_FixkostenVariabel, Assert.Single(h.Sut.Items).Subtitle);
    }

    [Fact]
    public async Task Load_MoreThanFourCategories_CollapsesRestIntoOther()
    {
        var h = Create([
            Expense("Miete", 900m, "wohnen"),
            Expense("Haftpflicht", 200m, "vers"),
            Expense("Netflix", 100m, "abos"),
            Expense("Bahn", 50m, "mobil"),
            Expense("Handy", 20m, "handy")
        ], Categories);

        await h.Sut.LoadCommand.ExecuteAsync(null);

        Assert.Equal(4, h.Sut.Segments.Count);
        Assert.Equal(["Wohnen", "Versicherungen", "Abos", ResourceKeys.Lbl_FixkostenSonstige],
            h.Sut.Segments.Select(s => s.Name));
        var other = h.Sut.Segments[3];
        Assert.Equal(70m, other.MonthlyAmount);
        Assert.Equal(1m, h.Sut.Segments.Sum(s => s.Share));
    }

    [Fact]
    public async Task Load_FourCategories_AreShownWithoutOther()
    {
        var h = Create([
            Expense("Miete", 900m, "wohnen"),
            Expense("Haftpflicht", 200m, "vers"),
            Expense("Netflix", 100m, "abos"),
            Expense("Bahn", 50m, "mobil")
        ], Categories);

        await h.Sut.LoadCommand.ExecuteAsync(null);

        Assert.Equal(["Wohnen", "Versicherungen", "Abos", "Mobilität"], h.Sut.Segments.Select(s => s.Name));
    }

    [Fact]
    public async Task Load_UnknownCategory_UsesNoCategoryLabel()
    {
        var h = Create([Expense("Handy", 20m, "weg")], Categories);

        await h.Sut.LoadCommand.ExecuteAsync(null);

        Assert.Equal(ResourceKeys.Lbl_OhneKategorie, Assert.Single(h.Sut.Segments).Name);
    }

    [Fact]
    public async Task Load_PausedAndEnded_ShowNotCountedHint()
    {
        var paused = Expense("Fitness", 39.90m, "abos");
        paused.Aktiv = false;
        var h = Create([Expense("Miete", 850m, "wohnen"), paused], Categories);

        await h.Sut.LoadCommand.ExecuteAsync(null);

        Assert.Equal($"{ResourceKeys.Lbl_FixkostenNichtMitgerechnet}(1)", h.Sut.NotCountedText);
        Assert.True(h.Sut.HasNotCounted);
        Assert.Single(h.Sut.Items);
    }

    [Fact]
    public async Task Load_NothingCounted_HasNoItems()
    {
        var h = Create([]);

        await h.Sut.LoadCommand.ExecuteAsync(null);

        Assert.False(h.Sut.HasItems);
        Assert.False(h.Sut.HasNotCounted);
    }

    [Fact]
    public async Task Free_ShowsProCard_AndOpensProOverviewOnlyOnTap()
    {
        var h = Create([Expense("Miete", 850m, "wohnen")], Categories, hasPro: false);

        await h.Sut.LoadCommand.ExecuteAsync(null);

        Assert.True(h.Sut.IsProHintsLocked);
        await h.ProOverview.DidNotReceive().ShowAsync(Arg.Any<ProOverviewRequest>());

        await h.Sut.ShowProOverviewCommand.ExecuteAsync(null);

        await h.ProOverview.Received(1).ShowAsync(Arg.Is<ProOverviewRequest>(r =>
            r.Source == ProOverviewSource.Gate &&
            r.Reason == null));
    }

    [Fact]
    public async Task Pro_HidesProCard()
    {
        var h = Create([Expense("Miete", 850m, "wohnen")], Categories, hasPro: true);

        await h.Sut.LoadCommand.ExecuteAsync(null);

        Assert.False(h.Sut.IsProHintsLocked);
    }

    [Fact]
    public async Task Free_ShowsStandingOrderLimit()
    {
        var paused = Expense("Fitness", 39.90m, "abos");
        paused.Aktiv = false;
        var h = Create([Expense("Miete", 850m, "wohnen"), paused], Categories, hasPro: false);

        await h.Sut.LoadCommand.ExecuteAsync(null);

        Assert.Equal($"{ResourceKeys.Lbl_FixkostenFreeLimit}(2|{FreeTierLimits.MaxRecurringTransactions})", h.Sut.FreeLimitText);
    }

    [Fact]
    public async Task Pro_HasNoStandingOrderLimitText()
    {
        var h = Create([Expense("Miete", 850m, "wohnen")], Categories, hasPro: true);

        await h.Sut.LoadCommand.ExecuteAsync(null);

        Assert.Null(h.Sut.FreeLimitText);
    }

    [Fact]
    public async Task OpenItem_NavigatesToStandingOrderDetail()
    {
        var miete = Expense("Miete", 850m, "wohnen");
        var h = Create([miete], Categories);
        await h.Sut.LoadCommand.ExecuteAsync(null);

        await h.Sut.OpenItemCommand.ExecuteAsync(h.Sut.Items[0]);

        await h.Navigation.Received(1).GoToAsync(
            Routes.RecurringTransactionDetail,
            Arg.Is<IDictionary<string, object>>(p => ReferenceEquals(p[NavigationQueryKeys.RecurringTransaction], miete)));
    }

    private static RecurringTransaction WithContract(DateTime termEnd, int notice, NoticePeriodUnit unit, int renewal = 12)
    {
        var r = Expense("Fitnessstudio", 39.90m, "abos");
        r.Contract = new ContractTerms
        {
            MinimumTermEnd = termEnd,
            NoticePeriod = notice,
            NoticePeriodUnit = unit,
            RenewalMonths = renewal,
            CancellationReminderDays = 14
        };
        return r;
    }

    [Fact]
    public async Task Row_WithContract_ShowsKuendbarBis()
    {
        var h = Create([WithContract(new DateTime(2027, 3, 31), 3, NoticePeriodUnit.Months)], Categories);

        await h.Sut.LoadCommand.ExecuteAsync(null);

        var row = Assert.Single(h.Sut.Items);
        Assert.Equal(
            $"{ResourceKeys.Lbl_FixkostenKuendbarBis}({new DateTime(2026, 12, 31).ToString("d", CultureInfo.CurrentCulture)})",
            row.ContractText);
        Assert.True(row.HasContractText);
    }

    [Theory]
    [InlineData(30, true)]
    [InlineData(31, false)]
    public async Task Row_WithContractWithin30Days_IsDueSoon(int daysUntilLastDay, bool expected)
    {
        var h = Create([WithContract(Today.AddDays(daysUntilLastDay + 14), 14, NoticePeriodUnit.Days)], Categories);

        await h.Sut.LoadCommand.ExecuteAsync(null);

        Assert.Equal(expected, Assert.Single(h.Sut.Items).IsContractDueSoon);
    }

    [Fact]
    public async Task Row_MonthlyCancellableAfterTerm_ShowsJederzeit()
    {
        var h = Create([WithContract(new DateTime(2026, 1, 31), 1, NoticePeriodUnit.Months, renewal: 0)], Categories);

        await h.Sut.LoadCommand.ExecuteAsync(null);

        var row = Assert.Single(h.Sut.Items);
        Assert.Equal(ResourceKeys.Lbl_FixkostenJederzeitKuendbar, row.ContractText);
        Assert.False(row.IsContractDueSoon);
    }

    [Fact]
    public async Task Row_WithoutContract_NoText()
    {
        var h = Create([Expense("Miete", 850m, "wohnen")], Categories);

        await h.Sut.LoadCommand.ExecuteAsync(null);

        var row = Assert.Single(h.Sut.Items);
        Assert.Null(row.ContractText);
        Assert.False(row.HasContractText);
        Assert.False(row.IsContractDueSoon);
    }
}
