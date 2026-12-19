using Finanzuebersicht.Application.UseCases.Export;
using Finanzuebersicht.Models;
using Finanzuebersicht.Presentation.Services;
using Finanzuebersicht.Tests.TestHelpers;
using Finanzuebersicht.ViewModels;

namespace Finanzuebersicht.Tests.ViewModels;

public class TransactionExportViewModelTests
{
    [Theory]
    [InlineData(ExportPeriod.LastYear, "2025-01-01", "2025-12-31")]
    [InlineData(ExportPeriod.ThisYear, "2026-01-01", "2026-12-31")]
    [InlineData(ExportPeriod.LastMonth, "2026-02-01", "2026-02-28")]
    [InlineData(ExportPeriod.ThisMonth, "2026-03-01", "2026-03-31")]
    public void Range_GivesFirstAndLastDay(ExportPeriod period, string from, string to)
    {
        var (f, t) = TransactionExportViewModel.Range(period, new DateTime(2026, 3, 19));

        Assert.Equal(DateTime.Parse(from), f);
        Assert.Equal(DateTime.Parse(to), t);
    }

    [Fact]
    public async Task Reset_PreselectsLastYearAndAll_AndFilterFollowsTheChoice()
    {
        var accounts = Substitute.For<IAccountRepository>();
        accounts.GetAccountsAsync().Returns([new Account { Id = "acc-1", Name = "Giro" }]);
        var categories = Substitute.For<ICategoryRepository>();
        categories.GetCategoriesAsync().Returns([new Category { Id = "cat-1", Name = "Miete" }]);
        var loc = Substitute.For<ILocalizationService>();
        loc.GetString(Arg.Any<string>()).Returns(call => call.ArgNotNull<string>());
        loc.GetString(Arg.Any<string>(), Arg.Any<object[]>()).Returns(call => call.ArgNotNull<string>());

        var sut = new TransactionExportViewModel(
            new ExportTransactionsCsvUseCase(Substitute.For<ITransactionRepository>(), categories, accounts),
            loc,
            new FixedClock(new DateTime(2026, 12, 19)));

        await sut.ResetAsync();

        Assert.Equal(ExportPeriod.LastYear, sut.SelectedPeriod?.Period);
        Assert.Equal(new TransactionExportFilter(new DateTime(2025, 1, 1), new DateTime(2025, 12, 31)), sut.CreateFilter());
        Assert.Equal("Finanzuebersicht_Export_2025-01-01_2025-12-31.csv", sut.FileName());
        Assert.False(sut.IsCustomPeriod);

        sut.SelectedAccount = sut.AccountOptions[1];
        sut.SelectedCategory = sut.CategoryOptions[1];
        sut.SelectedPeriod = sut.PeriodOptions.Single(p => p.Period == ExportPeriod.Custom);
        sut.From = new DateTime(2026, 4, 1);
        sut.To = new DateTime(2026, 6, 30);

        Assert.True(sut.IsCustomPeriod);
        Assert.Equal(new TransactionExportFilter(new DateTime(2026, 4, 1), new DateTime(2026, 6, 30), "acc-1", "cat-1"), sut.CreateFilter());
    }
}
