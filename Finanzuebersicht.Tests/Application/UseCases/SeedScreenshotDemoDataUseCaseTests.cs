using System.Globalization;
using Finanzuebersicht.Application.UseCases.Dashboard;
using Finanzuebersicht.Application.UseCases.ScreenshotDemo;
using Finanzuebersicht.Constants;
using Finanzuebersicht.Core.Services;
using Finanzuebersicht.Core.Services.ScreenshotDemo;
using Finanzuebersicht.Models;
using Finanzuebersicht.Tests.TestHelpers;

namespace Finanzuebersicht.Tests.Application.UseCases;

public class SeedScreenshotDemoDataUseCaseTests
{
    private static readonly DateTime FixedToday = new(2026, 8, 12);

    [Fact]
    public async Task ExecuteAsync_WritesDeterministicAccountsAndTransactions()
    {
        var categories = Substitute.For<ICategoryRepository>();
        var accounts = Substitute.For<IAccountRepository>();
        var transactions = Substitute.For<ITransactionRepository>();
        var recurring = Substitute.For<IRecurringTransactionRepository>();
        var budgets = Substitute.For<IBudgetRepository>();
        var sparZiele = Substitute.For<ISparZielRepository>();

        IEnumerable<Account>? capturedAccounts = null;
        IEnumerable<Category>? capturedCategories = null;
        IEnumerable<Transaction>? capturedTransactions = null;
        IEnumerable<RecurringTransaction>? capturedRecurring = null;
        IEnumerable<SparZiel>? capturedSparZiele = null;

        categories.ReplaceAllCategoriesAsync(NonNullArg.Do<IEnumerable<Category>>(c => capturedCategories = c))
            .Returns(Task.CompletedTask);
        accounts.ReplaceAllAccountsAsync(NonNullArg.Do<IEnumerable<Account>>(a => capturedAccounts = a))
            .Returns(Task.CompletedTask);
        transactions.ReplaceAllTransactionsAsync(NonNullArg.Do<IEnumerable<Transaction>>(t => capturedTransactions = t))
            .Returns(Task.CompletedTask);
        recurring.ReplaceAllRecurringTransactionsAsync(NonNullArg.Do<IEnumerable<RecurringTransaction>>(r => capturedRecurring = r))
            .Returns(Task.CompletedTask);
        budgets.ReplaceAllBudgetsAsync(Arg.Any<IEnumerable<CategoryBudget>>()).Returns(Task.CompletedTask);
        sparZiele.ReplaceAllSparZieleAsync(NonNullArg.Do<IEnumerable<SparZiel>>(s => capturedSparZiele = s))
            .Returns(Task.CompletedTask);

        var clock = new FixedClock(FixedToday);
        var sut = new SeedScreenshotDemoDataUseCase(
            categories,
            accounts,
            transactions,
            recurring,
            budgets,
            sparZiele,
            clock);

        await sut.ExecuteAsync();

        await accounts.Received(1).ReplaceAllAccountsAsync(Arg.Any<IEnumerable<Account>>());
        await categories.Received(1).ReplaceAllCategoriesAsync(Arg.Any<IEnumerable<Category>>());
        await transactions.Received(1).ReplaceAllTransactionsAsync(Arg.Any<IEnumerable<Transaction>>());
        await recurring.Received(1).ReplaceAllRecurringTransactionsAsync(Arg.Any<IEnumerable<RecurringTransaction>>());
        await budgets.Received(1).ReplaceAllBudgetsAsync(Arg.Any<IEnumerable<CategoryBudget>>());
        await sparZiele.Received(1).ReplaceAllSparZieleAsync(Arg.Any<IEnumerable<SparZiel>>());

        var accountList = capturedAccounts!.ToList();
        Assert.Equal(2, accountList.Count);
        Assert.Contains(accountList, a => a.Name == "Girokonto" && a.Type == AccountType.Girokonto);
        Assert.Contains(accountList, a => a.Name == "Sparkonto" && a.Type == AccountType.Tagesgeld);

        var categoryList = capturedCategories!.ToList();
        Assert.True(categoryList.Count >= 7);
        Assert.Contains(categoryList, c => c.SystemKey == SystemCategoryKeys.Gehalt);
        Assert.Contains(categoryList, c => c.SystemKey == SystemCategoryKeys.Lebensmittel);

        var transactionList = capturedTransactions!.ToList();
        Assert.True(transactionList.Count >= 40);
        Assert.Contains(transactionList, t => t.Typ == TransactionType.Einnahme);
        Assert.Contains(transactionList, t => t.Typ == TransactionType.Ausgabe);
        Assert.Contains(transactionList, t => t.Datum.Month == FixedToday.Month && t.Datum.Year == FixedToday.Year);
        Assert.Contains(transactionList, t => t.Datum.Month == FixedToday.AddMonths(-1).Month);

        var recurringList = capturedRecurring!.ToList();
        Assert.Contains(recurringList, r => r.Aktiv && r.Titel.Length > 0);
        Assert.Contains(recurringList, r => r.LetzteAusfuehrung.HasValue);

        var sparZielList = capturedSparZiele!.ToList();
        Assert.Contains(sparZielList, s => s.ZielBetrag > 0 && s.AktuellerBetrag > 0);
    }

    [Fact]
    public void Fixture_Create_UsesGermanNames_ByDefault()
    {
        var clock = new FixedClock(FixedToday);
        var snapshot = ScreenshotDemoFixture.Create(clock);

        Assert.Contains(snapshot.Accounts, a => a.Name == "Girokonto");
        Assert.Contains(snapshot.Transactions, t => t.Titel == "Gehalt");
        Assert.Contains(snapshot.SparZiele, s => s.Titel == "Urlaub 2027");
    }

    [Fact]
    public void Fixture_Create_UsesEnglishNames_WhenCultureIsEnglish()
    {
        var clock = new FixedClock(FixedToday);
        var snapshot = ScreenshotDemoFixture.Create(clock, new CultureInfo("en-US"));

        Assert.Contains(snapshot.Accounts, a => a.Name == "Checking Account");
        Assert.Contains(snapshot.Transactions, t => t.Titel == "Salary");
        Assert.Contains(snapshot.SparZiele, s => s.Titel == "Vacation 2027");
        Assert.Equal(snapshot.Accounts.Select(a => a.Id), ScreenshotDemoFixture.Create(clock).Accounts.Select(a => a.Id));
    }

    [Theory]
    [InlineData("de-DE")]
    [InlineData("en-US")]
    [InlineData("es-ES")]
    [InlineData("fr-FR")]
    public void Fixture_ShowsSeveralRealisticPlanningExamples(string culture)
    {
        var snapshot = ScreenshotDemoFixture.Create(new FixedClock(FixedToday), new CultureInfo(culture));

        Assert.True(snapshot.RecurringTransactions.Count >= 5);
        Assert.Contains(snapshot.RecurringTransactions, r => r.Typ == TransactionType.Einnahme);
        Assert.Contains(snapshot.RecurringTransactions, r => r.IsVariableAmount && r.LastBookedAmount.HasValue);
        Assert.True(snapshot.SparZiele.Count >= 3);
        Assert.True(snapshot.Budgets.Count >= 3);
        Assert.All(snapshot.RecurringTransactions, r =>
        {
            Assert.Contains(snapshot.Accounts, a => a.Id == r.AccountId);
            Assert.Contains(snapshot.Categories, c => c.Id == r.KategorieId);
        });
        Assert.All(snapshot.SparZiele, goal => Assert.InRange(goal.AktuellerBetrag, 1m, goal.ZielBetrag));
    }

    [Theory]
    [InlineData("es-ES", "Cuenta corriente", "Nómina", "Vacaciones 2027")]
    [InlineData("fr-FR", "Compte courant", "Salaire", "Vacances 2027")]
    public void Fixture_Create_UsesSpanishAndFrenchNames(string culture, string account, string salary, string goal)
    {
        var snapshot = ScreenshotDemoFixture.Create(new FixedClock(FixedToday), new CultureInfo(culture));

        Assert.Contains(snapshot.Accounts, a => a.Name == account);
        Assert.Contains(snapshot.Transactions, t => t.Titel == salary);
        Assert.Contains(snapshot.SparZiele, s => s.Titel == goal);
        Assert.DoesNotContain(snapshot.Transactions, t => t.Titel is "REWE" or "EDEKA" or "Deutsche Bahn");
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(8)]
    [InlineData(31)]
    public async Task Fixture_FillsSixMonthsReviewAndBudgets_OnAnyDay(int day)
    {
        var today = new DateTime(2026, 12, day);
        var snapshot = ScreenshotDemoFixture.Create(new FixedClock(today));
        var store = new InMemoryFinanceStore();
        store.SetCategories(snapshot.Categories);
        store.SetTransactions(snapshot.Transactions);
        store.SetBudgets(snapshot.Budgets);
        store.SetSparZiele(snapshot.SparZiele);

        Assert.All(snapshot.Transactions, t => Assert.True(t.Datum <= today));
        for (var back = 0; back < 6; back++)
        {
            var month = today.AddMonths(-back);
            Assert.Contains(snapshot.Transactions, t => t.Datum.Year == month.Year && t.Datum.Month == month.Month);
        }

        var review = await new LoadMonthReviewUseCase(
            new LoadDashboardMonthUseCase(store, store, store, store), store, store)
            .ExecuteAsync(new DateTime(2026, 11, 1), today);
        Assert.InRange(review.Sparquote!.Value, 20m, 45m);
        Assert.Equal(3, review.BudgetsGesamt);
        Assert.Contains(review.Sparziele, g => g.BeitragImMonat > 0);
        Assert.Contains(review.Kategorien, k => k.AenderungProzent > 0);
        Assert.Contains(review.Kategorien, k => k.AenderungProzent < 0);

        // The UI test and the store image rely on 56 % for the holiday goal.
        var goal = snapshot.SparZiele[0];
        var linked = snapshot.Transactions
            .Where(t => t.SparZielId == goal.Id && t.Typ == TransactionType.Einnahme).Sum(t => t.Betrag);
        Assert.Equal(2800m, goal.AktuellerBetrag + linked);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(18)]
    [InlineData(31)]
    public void Fixture_ShowsContractDeadlineYearlyPaymentAndPriceIncrease_OnAnyDay(int day)
    {
        var today = new DateTime(2026, 12, day);
        var snapshot = ScreenshotDemoFixture.Create(new FixedClock(today));

        var hints = FixedCostHintCalculator.Build(snapshot.RecurringTransactions, today);

        Assert.Equal(
            [FixedCostHintKind.CancellationDeadline, FixedCostHintKind.YearlyPayment, FixedCostHintKind.PriceIncrease],
            hints.Select(h => h.Kind));
        Assert.All(hints.Take(2), h => Assert.InRange(h.DaysUntil, 7, 28));
        Assert.NotNull(hints[0].ReminderDate);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(18)]
    [InlineData(31)]
    public void Fixture_ReviewOfPreviousMonth_HasOneHighlightOfEachKind(int day)
    {
        var snapshot = ScreenshotDemoFixture.Create(new FixedClock(new DateTime(2026, 12, day)));

        var highlights = MonthHighlightsCalculator.Calculate(
            new DateTime(2026, 11, 1), snapshot.Transactions, snapshot.Categories, snapshot.RecurringTransactions);

        Assert.Equal("Optiker", highlights.LargestExpense!.Title);
        Assert.Equal("Netflix", Assert.Single(highlights.PriceIncreases).Title);
        Assert.Equal("Gesundheit", Assert.Single(highlights.CategorySpikes).CategoryName);
    }

    [Fact]
    public void Fixture_BookedAmountsFollowThePriceIncrease()
    {
        var snapshot = ScreenshotDemoFixture.Create(new FixedClock(new DateTime(2026, 12, 18)));
        var streaming = Assert.Single(snapshot.RecurringTransactions, r => r.Titel == "Netflix");

        var booked = snapshot.Transactions.Where(t => t.DauerauftragId == streaming.Id).OrderBy(t => t.Datum).ToList();

        Assert.Equal(6, booked.Count);
        Assert.All(booked, t => Assert.Equal(
            streaming.PriceHistory.Last(p => p.ValidFrom <= t.Datum).Amount, Math.Abs(t.Betrag)));
        Assert.Equal(streaming.Betrag, Math.Abs(booked[^1].Betrag));
    }

    [Fact]
    public void Fixture_Create_IsDeterministicForSameClock()
    {
        var clock = new FixedClock(FixedToday);
        var first = ScreenshotDemoFixture.Create(clock);
        var second = ScreenshotDemoFixture.Create(clock);

        Assert.Equal(first.Accounts.Select(a => a.Id), second.Accounts.Select(a => a.Id));
        Assert.Equal(first.Transactions.Select(t => t.Id), second.Transactions.Select(t => t.Id));
        Assert.Equal(first.Transactions.Count, second.Transactions.Count);
    }
}
