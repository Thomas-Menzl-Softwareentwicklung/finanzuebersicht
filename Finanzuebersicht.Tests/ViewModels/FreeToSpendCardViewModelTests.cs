using Finanzuebersicht.Application.UseCases.Dashboard;
using Finanzuebersicht.Models;
using Finanzuebersicht.Navigation;
using Finanzuebersicht.Resources.Strings;
using Finanzuebersicht.Tests.TestHelpers;
using Finanzuebersicht.ViewModels;

namespace Finanzuebersicht.Tests.ViewModels;

public class FreeToSpendCardViewModelTests
{
    private readonly List<CategoryBudget> _budgets = [];
    private readonly List<Transaction> _transactions = [];
    private readonly INavigationService _navigation = Substitute.For<INavigationService>();

    private FreeToSpendCardViewModel CreateSut(DateTime today)
    {
        var budgetRepository = Substitute.For<IBudgetRepository>();
        budgetRepository.GetBudgetsAsync().Returns(_ => _budgets.ToList());
        var transactionRepository = Substitute.For<ITransactionRepository>();
        transactionRepository.GetTransactionsAsync(Arg.Any<DateTime>(), Arg.Any<DateTime>())
            .Returns(_ => _transactions.ToList());
        var recurringRepository = Substitute.For<IRecurringTransactionRepository>();
        recurringRepository.GetRecurringTransactionsAsync().Returns(new List<RecurringTransaction>());

        var localization = Substitute.For<ILocalizationService>();
        localization.GetString(Arg.Any<string>()).Returns(call => call.ArgAt<string>(0));
        localization.GetString(Arg.Any<string>(), Arg.Any<object[]>())
            .Returns(call => call.ArgAt<string>(0) + "(" + string.Join("|", call.ArgAt<object[]>(1)) + ")");

        var useCase = new LoadFreeToSpendUseCase(budgetRepository, transactionRepository, recurringRepository, new FixedClock(today));
        return new FreeToSpendCardViewModel(useCase, localization, _navigation);
    }

    private static string Money(decimal amount) => amount.ToString("C", CurrencyCulture.Instance);

    [Fact]
    public async Task LoadAsync_WhenNotShown_HidesCardAndHint()
    {
        _budgets.Add(new CategoryBudget { KategorieId = "food", Betrag = 310m });
        var sut = CreateSut(new DateTime(2026, 12, 10));

        await sut.LoadAsync(show: false);

        Assert.False(sut.ShowCard);
        Assert.False(sut.ShowSetupHint);
    }

    [Fact]
    public async Task LoadAsync_WithoutBudgets_ShowsSetupHintOnly()
    {
        var sut = CreateSut(new DateTime(2026, 12, 10));

        await sut.LoadAsync(show: true);

        Assert.False(sut.ShowCard);
        Assert.True(sut.ShowSetupHint);
    }

    [Fact]
    public async Task LoadAsync_WithBudget_FillsAmountPaceAndBar()
    {
        _budgets.Add(new CategoryBudget { KategorieId = "food", Betrag = 310m });
        _transactions.Add(new Transaction { KategorieId = "food", Betrag = 55m, Typ = TransactionType.Ausgabe, Datum = new DateTime(2026, 12, 4) });
        var sut = CreateSut(new DateTime(2026, 12, 10));

        await sut.LoadAsync(show: true);

        Assert.True(sut.ShowCard);
        Assert.False(sut.ShowSetupHint);
        Assert.Equal(Money(255m), sut.AmountText);
        Assert.False(sut.IsOverBudget);
        Assert.False(sut.IsPaceWarning);
        Assert.Equal($"{ResourceKeys.Fmt_FreiVerfuegbarDetail}(22|{Money(11.59m)})", sut.DetailText);
        Assert.Equal($"{ResourceKeys.Fmt_TempoUnterPlan}({Money(45m)})", sut.PaceText);
        Assert.Equal($"{ResourceKeys.Fmt_TempoStrich}(10|31)", sut.ScaleText);
        Assert.Equal(55d / 310d, sut.SpentProgress, 6);
        Assert.Equal(10d / 31d, sut.ExpectedProgress, 6);
        Assert.False(string.IsNullOrWhiteSpace(sut.AccessibilityDescription));
    }

    [Fact]
    public async Task LoadAsync_AheadOfPlan_FlagsPaceWarning()
    {
        _budgets.Add(new CategoryBudget { KategorieId = "food", Betrag = 310m });
        _transactions.Add(new Transaction { KategorieId = "food", Betrag = 200m, Typ = TransactionType.Ausgabe, Datum = new DateTime(2026, 12, 4) });
        var sut = CreateSut(new DateTime(2026, 12, 10));

        await sut.LoadAsync(show: true);

        Assert.True(sut.IsPaceWarning);
        Assert.Equal($"{ResourceKeys.Fmt_TempoUeberPlan}({Money(100m)})", sut.PaceText);
    }

    [Fact]
    public async Task LoadAsync_OverBudget_ShowsOverspentAmountAndFullBar()
    {
        _budgets.Add(new CategoryBudget { KategorieId = "food", Betrag = 100m });
        _transactions.Add(new Transaction { KategorieId = "food", Betrag = 130m, Typ = TransactionType.Ausgabe, Datum = new DateTime(2026, 12, 4) });
        var sut = CreateSut(new DateTime(2026, 12, 10));

        await sut.LoadAsync(show: true);

        Assert.True(sut.IsOverBudget);
        Assert.Equal(Money(-30m), sut.AmountText);
        Assert.Equal($"{ResourceKeys.Fmt_FreiVerfuegbarUeberBudget}({Money(30m)})", sut.DetailText);
        Assert.Equal(ResourceKeys.Lbl_TempoUeberBudget, sut.PaceText);
        Assert.Equal(1d, sut.SpentProgress);
    }

    [Fact]
    public async Task LoadAsync_OnLastDay_UsesSingleDayText()
    {
        _budgets.Add(new CategoryBudget { KategorieId = "food", Betrag = 310m });
        var sut = CreateSut(new DateTime(2026, 12, 31));

        await sut.LoadAsync(show: true);

        Assert.Equal($"{ResourceKeys.Fmt_FreiVerfuegbarDetailLetzterTag}({Money(310m)})", sut.DetailText);
    }

    [Fact]
    public async Task OpenBudgets_NavigatesToCategories()
    {
        var sut = CreateSut(new DateTime(2026, 12, 10));

        await sut.OpenBudgetsCommand.ExecuteAsync(null);

        await _navigation.Received(1).GoToAsync(Routes.CategoriesTab, Arg.Any<IDictionary<string, object>?>());
    }
}
