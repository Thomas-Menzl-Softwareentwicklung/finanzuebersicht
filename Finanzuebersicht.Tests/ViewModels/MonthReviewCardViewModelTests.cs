using Finanzuebersicht.Models;
using Finanzuebersicht.Navigation;
using Finanzuebersicht.Resources.Strings;
using Finanzuebersicht.ViewModels;

namespace Finanzuebersicht.Tests.ViewModels;

public class MonthReviewCardViewModelTests
{
    private readonly Dictionary<string, string> _store = new();
    private readonly InMemoryFinanceStore _finance = new();
    private readonly INavigationService _navigation = Substitute.For<INavigationService>();
    private readonly FixedClock _clock = new(new DateTime(2026, 12, 3));

    public MonthReviewCardViewModelTests()
        => _finance.SetTransactions([new Transaction { Datum = new DateTime(2026, 11, 10), Betrag = 20m }]);

    [Fact]
    public async Task Hint_ShowsInTheFirstWeekForThePreviousMonth()
    {
        var sut = await CreateAsync();

        Assert.True(sut.ShowHint);
        Assert.Equal($"{ResourceKeys.Review_Fmt_HintTitle}|November", sut.HintTitle);
    }

    [Fact]
    public async Task Hint_IsGoneAfterTheFirstWeek()
    {
        _clock.Set(new DateTime(2026, 12, 8));

        var sut = await CreateAsync();

        Assert.False(sut.ShowHint);
    }

    [Fact]
    public async Task Hint_NeedsTransactionsInThePreviousMonth()
    {
        _finance.SetTransactions([new Transaction { Datum = new DateTime(2026, 12, 1), Betrag = 20m }]);

        var sut = await CreateAsync();

        Assert.False(sut.ShowHint);
    }

    [Fact]
    public async Task DismissHint_HidesItUntilTheNextMonth()
    {
        var sut = await CreateAsync();

        sut.DismissHintCommand.Execute(null);

        Assert.False(sut.ShowHint);
        Assert.False((await CreateAsync()).ShowHint);

        _clock.Set(new DateTime(2027, 1, 2));
        _finance.SetTransactions([new Transaction { Datum = new DateTime(2026, 12, 10), Betrag = 20m }]);
        Assert.True((await CreateAsync()).ShowHint);
    }

    [Fact]
    public async Task OpenHintReview_OpensThePreviousMonth()
    {
        var sut = await CreateAsync();

        await sut.OpenHintReviewCommand.ExecuteAsync(null);

        await _navigation.Received(1).GoToAsync(Routes.MonthReview,
            Arg.Is<IDictionary<string, object>>(q => (DateTime)q[NavigationQueryKeys.Month] == new DateTime(2026, 11, 1)));
    }

    [Fact]
    public async Task Link_OpensTheSelectedMonth()
    {
        var sut = await CreateAsync();
        sut.Month = new DateTime(2026, 9, 1);

        await sut.OpenReviewCommand.ExecuteAsync(null);

        Assert.True(sut.ShowLink);
        Assert.Equal($"{ResourceKeys.Review_Fmt_DashboardLink}|September", sut.LinkText);
        await _navigation.Received(1).GoToAsync(Routes.MonthReview,
            Arg.Is<IDictionary<string, object>>(q => (DateTime)q[NavigationQueryKeys.Month] == new DateTime(2026, 9, 1)));
    }

    [Fact]
    public async Task Link_NamesTheYearForOtherYears()
    {
        var sut = await CreateAsync();

        sut.Month = new DateTime(2025, 9, 1);

        Assert.Equal($"{ResourceKeys.Review_Fmt_DashboardLink}|September 2025", sut.LinkText);
    }

    [Fact]
    public async Task Link_IsHiddenForFutureMonths()
    {
        var sut = await CreateAsync();

        sut.Month = new DateTime(2027, 1, 1);

        Assert.False(sut.ShowLink);
    }

    [Fact]
    public async Task Link_IsHiddenWhileTheHintPointsToTheSameMonth()
    {
        var sut = await CreateAsync();

        sut.Month = new DateTime(2026, 11, 1);

        Assert.False(sut.ShowLink);
        sut.DismissHintCommand.Execute(null);
        Assert.True(sut.ShowLink);
    }

    private async Task<MonthReviewCardViewModel> CreateAsync()
    {
        var loc = Substitute.For<ILocalizationService>();
        loc.GetString(Arg.Any<string>()).Returns(c => c.ArgAt<string>(0));
        loc.GetString(Arg.Any<string>(), Arg.Any<object[]>())
            .Returns(c => $"{c.ArgAt<string>(0)}|{string.Join("|", c.ArgAt<object[]>(1))}");
        var sut = new MonthReviewCardViewModel(InMemorySettings.Create(_store), loc, _navigation, _finance, _clock,
            System.Globalization.CultureInfo.GetCultureInfo("en-US"));
        sut.Month = new DateTime(2026, 12, 1);
        await sut.RefreshAsync();
        return sut;
    }
}
