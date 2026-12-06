using Finanzuebersicht.Application.UseCases.Dashboard;
using Finanzuebersicht.Models;

namespace Finanzuebersicht.Tests.Application.UseCases;

public class LoadMonthTrendUseCaseTests
{
    [Fact]
    public async Task ExecuteAsync_ReturnsSixMonthsEndingAtSelectedMonth_OldestFirst()
    {
        var repo = Substitute.For<ITransactionRepository>();
        repo.GetTransactionsAsync(Arg.Any<DateTime>(), Arg.Any<DateTime>()).Returns(new List<Transaction>());

        var result = await new LoadMonthTrendUseCase(repo).ExecuteAsync(new DateTime(2026, 2, 1));

        Assert.Equal(6, result.Monate.Count);
        Assert.Equal((2025, 9), (result.Monate[0].Year, result.Monate[0].Month));
        Assert.Equal((2026, 2), (result.Monate[^1].Year, result.Monate[^1].Month));
        await repo.Received(1).GetTransactionsAsync(new DateTime(2025, 9, 1), new DateTime(2026, 2, 28, 23, 59, 59));
    }

    [Fact]
    public async Task ExecuteAsync_SumsIncomeAndExpensesPerMonth_WithoutTransfers()
    {
        var repo = Substitute.For<ITransactionRepository>();
        repo.GetTransactionsAsync(Arg.Any<DateTime>(), Arg.Any<DateTime>()).Returns(new List<Transaction>
        {
            new() { Typ = TransactionType.Einnahme, Betrag = 2000m, Datum = new DateTime(2026, 11, 1) },
            new() { Typ = TransactionType.Ausgabe, Betrag = -800m, Datum = new DateTime(2026, 11, 3) },
            new() { Typ = TransactionType.Ausgabe, Betrag = 500m, Datum = new DateTime(2026, 10, 30) },
            new() { Typ = TransactionType.Ausgabe, Betrag = 999m, Datum = new DateTime(2026, 11, 4), IsTransfer = true }
        });

        var result = await new LoadMonthTrendUseCase(repo).ExecuteAsync(new DateTime(2026, 11, 1));

        var nov = result.Monate[^1];
        Assert.Equal(2000m, nov.Einnahmen);
        Assert.Equal(800m, nov.Ausgaben);
        Assert.Equal(500m, result.Monate[^2].Ausgaben);
        Assert.Equal(1200m, result.Gespart);
    }

    [Fact]
    public async Task ExecuteAsync_FiltersByAccount()
    {
        var repo = Substitute.For<ITransactionRepository>();
        repo.GetTransactionsAsync(Arg.Any<DateTime>(), Arg.Any<DateTime>()).Returns(new List<Transaction>
        {
            new() { Typ = TransactionType.Ausgabe, Betrag = 100m, Datum = new DateTime(2026, 11, 2), AccountId = "a" },
            new() { Typ = TransactionType.Ausgabe, Betrag = 300m, Datum = new DateTime(2026, 11, 2), AccountId = "b" }
        });

        var result = await new LoadMonthTrendUseCase(repo).ExecuteAsync(new DateTime(2026, 11, 1), "a");

        Assert.Equal(100m, result.Monate[^1].Ausgaben);
    }
}
