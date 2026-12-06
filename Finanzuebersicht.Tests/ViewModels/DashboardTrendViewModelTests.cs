using System.Globalization;
using Finanzuebersicht.Application.UseCases.Dashboard;
using Finanzuebersicht.Models;
using Finanzuebersicht.Presentation.Services;
using Finanzuebersicht.Resources.Strings;
using Finanzuebersicht.ViewModels;

namespace Finanzuebersicht.Tests.ViewModels;

public class DashboardTrendViewModelTests
{
    private static (DashboardTrendViewModel Sut, ILocalizationService Loc) CreateSut(params Transaction[] transactions)
    {
        var repo = Substitute.For<ITransactionRepository>();
        repo.GetTransactionsAsync(Arg.Any<DateTime>(), Arg.Any<DateTime>()).Returns(transactions.ToList());
        var loc = Substitute.For<ILocalizationService>();
        loc.GetString(Arg.Any<string>(), Arg.Any<object[]>())
            .Returns(ci => $"{ci.ArgAt<string>(0)}|{string.Join(";", ci.ArgAt<object[]>(1))}");
        return (new DashboardTrendViewModel(new LoadMonthTrendUseCase(repo), loc), loc);
    }

    [Fact]
    public async Task LoadAsync_WithBookings_ShowsSixBarsAndHighlightsSelectedMonth()
    {
        var (sut, _) = CreateSut(
            new Transaction { Typ = TransactionType.Einnahme, Betrag = 2000m, Datum = new DateTime(2026, 11, 2) },
            new Transaction { Typ = TransactionType.Ausgabe, Betrag = 800m, Datum = new DateTime(2026, 11, 5) });

        await sut.LoadAsync(new DateTime(2026, 11, 1), accountId: null, isForecast: false);

        Assert.True(sut.IsVisible);
        Assert.Equal(6, sut.Bars.Count);
        Assert.True(sut.Bars[^1].IsSelected);
        Assert.False(sut.Bars[0].IsSelected);
        Assert.Equal(2000m, sut.Bars[^1].Einnahmen);
        Assert.Equal(800m, sut.Bars[^1].Ausgaben);
        Assert.Equal(1200m, sut.Gespart);
    }

    [Fact]
    public async Task LoadAsync_FormatsSavingsRateAndBestMonth()
    {
        var (sut, _) = CreateSut(
            new Transaction { Typ = TransactionType.Einnahme, Betrag = 2000m, Datum = new DateTime(2026, 11, 2) },
            new Transaction { Typ = TransactionType.Ausgabe, Betrag = 1500m, Datum = new DateTime(2026, 11, 5) },
            new Transaction { Typ = TransactionType.Einnahme, Betrag = 2000m, Datum = new DateTime(2026, 8, 2) },
            new Transaction { Typ = TransactionType.Ausgabe, Betrag = 500m, Datum = new DateTime(2026, 8, 5) });

        await sut.LoadAsync(new DateTime(2026, 11, 1), accountId: null, isForecast: false);

        Assert.Equal($"{ResourceKeys.Fmt_DashboardSparquote}|25", sut.SparQuoteText);
        Assert.Equal(new DateTime(2026, 8, 1).ToString("MMMM", CultureInfo.CurrentCulture), sut.BesterMonatText);
        Assert.StartsWith($"{ResourceKeys.Fmt_DashboardBesterMonatGespart}|", sut.BesterMonatDetail);
        Assert.Equal($"{ResourceKeys.Fmt_DashboardMonate}|2", sut.DurchschnittDetail);
        Assert.Equal(1000m, sut.DurchschnittAusgaben);
    }

    [Fact]
    public async Task LoadAsync_WithoutBookings_IsHidden()
    {
        var (sut, _) = CreateSut();

        await sut.LoadAsync(new DateTime(2026, 11, 1), accountId: null, isForecast: false);

        Assert.False(sut.IsVisible);
    }

    [Fact]
    public async Task LoadAsync_ForForecastMonth_IsHidden()
    {
        var (sut, _) = CreateSut(
            new Transaction { Typ = TransactionType.Ausgabe, Betrag = 10m, Datum = new DateTime(2026, 11, 5) });

        await sut.LoadAsync(new DateTime(2026, 12, 1), accountId: null, isForecast: true);

        Assert.False(sut.IsVisible);
    }

    [Fact]
    public async Task LoadAsync_WithoutSavingMonth_ShowsDashForBestMonth()
    {
        var (sut, _) = CreateSut(
            new Transaction { Typ = TransactionType.Ausgabe, Betrag = 10m, Datum = new DateTime(2026, 11, 5) });

        await sut.LoadAsync(new DateTime(2026, 11, 1), accountId: null, isForecast: false);

        Assert.Equal("–", sut.BesterMonatText);
        Assert.Equal(string.Empty, sut.BesterMonatDetail);
        Assert.Equal(string.Empty, sut.SparQuoteText);
    }
}
