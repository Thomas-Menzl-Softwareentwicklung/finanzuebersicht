using Finanzuebersicht.Application.UseCases.Dashboard;
using Finanzuebersicht.Core.Services;
using Finanzuebersicht.Models;

namespace Finanzuebersicht.Tests.Application.UseCases;

public class LoadMonthHighlightsUseCaseTests
{
    [Fact]
    public async Task ExecuteAsync_LoadsMonthAndSixPreviousMonths()
    {
        var transactions = Substitute.For<ITransactionRepository>();
        transactions.GetTransactionsAsync(Arg.Any<DateTime>(), Arg.Any<DateTime>()).Returns(new List<Transaction>());
        var categories = Substitute.For<ICategoryRepository>();
        categories.GetCategoriesAsync().Returns(new List<Category>());
        var recurring = Substitute.For<IRecurringTransactionRepository>();
        recurring.GetRecurringTransactionsAsync().Returns(new List<RecurringTransaction>());

        await new LoadMonthHighlightsUseCase(transactions, categories, recurring).ExecuteAsync(new DateTime(2026, 11, 15));

        await transactions.Received(1).GetTransactionsAsync(new DateTime(2026, 5, 1), new DateTime(2026, 11, 30));
    }

    [Fact]
    public async Task ExecuteAsync_PassesDataToCalculator()
    {
        var store = new InMemoryFinanceStore();
        store.SetCategories([new Category { Id = "haus", Name = "Haushalt", Icon = "🏠" }]);
        store.SetTransactions([new Transaction { Betrag = 649m, Datum = new DateTime(2026, 11, 14), KategorieId = "haus", Titel = "Waschmaschine", Typ = TransactionType.Ausgabe }]);

        var result = await new LoadMonthHighlightsUseCase(store, store, store).ExecuteAsync(new DateTime(2026, 11, 1));

        Assert.Equal("Waschmaschine", result.LargestExpense?.Title);
    }

    [Fact]
    public async Task ExecuteAsync_IgnoresForecastOfUnbookedStandingOrders()
    {
        var store = new InMemoryFinanceStore();
        store.SetCategories([new Category { Id = "haus", Name = "Haushalt" }]);
        store.SetRecurring([new RecurringTransaction
        {
            Id = "miete", Titel = "Miete", Betrag = 900m, KategorieId = "haus", Typ = TransactionType.Ausgabe,
            Interval = RecurrenceInterval.Monthly, Startdatum = new DateTime(2026, 1, 1), Aktiv = true
        }]);

        var result = await new LoadMonthHighlightsUseCase(store, store, store).ExecuteAsync(new DateTime(2027, 1, 1));

        Assert.True(result.IsEmpty);
    }
}
