using System.Globalization;
using System.Text;
using Finanzuebersicht.Application.UseCases.Export;
using Finanzuebersicht.Models;

namespace Finanzuebersicht.Tests.Application.UseCases.Export;

public class ExportTransactionsCsvUseCaseTests
{
    private static readonly TransactionExportTexts Texts = new(
        "Datum", "Titel", "Betrag", "Typ", "Kategorie", "Konto", "Verwendungszweck",
        "Einnahme", "Ausgabe", "Summe pro Kategorie", "Summe");

    private static readonly DateTime From = new(2025, 1, 1);
    private static readonly DateTime To = new(2025, 12, 31);

    private static ExportTransactionsCsvUseCase CreateSut(params Transaction[] transactions)
    {
        var transactionRepository = Substitute.For<ITransactionRepository>();
        transactionRepository.GetTransactionsAsync(Arg.Any<DateTime>(), Arg.Any<DateTime>())
            .Returns(call =>
            {
                var from = call.ArgAt<DateTime>(0);
                var to = call.ArgAt<DateTime>(1);
                return Task.FromResult(transactions.Where(t => t.Datum >= from && t.Datum <= to).ToList());
            });

        var categoryRepository = Substitute.For<ICategoryRepository>();
        categoryRepository.GetCategoriesAsync().Returns(
        [
            new Category { Id = "cat-food", Name = "Lebensmittel" },
            new Category { Id = "cat-salary", Name = "Gehalt" }
        ]);

        var accountRepository = Substitute.For<IAccountRepository>();
        accountRepository.GetAccountsAsync().Returns(
        [
            new Account { Id = "acc-giro", Name = "Giro" },
            new Account { Id = "acc-old", Name = "Altes Konto", IsArchived = true }
        ]);

        return new ExportTransactionsCsvUseCase(transactionRepository, categoryRepository, accountRepository);
    }

    private static Transaction Booking(string titel, decimal betrag, TransactionType typ, DateTime datum,
        string kategorie = "cat-food", string account = "acc-giro", bool transfer = false) => new()
    {
        Id = titel, Titel = titel, Betrag = betrag, Typ = typ, Datum = datum,
        KategorieId = kategorie, AccountId = account, IsTransfer = transfer
    };

    private static async Task<(string Csv, int Count)> Export(ExportTransactionsCsvUseCase sut, TransactionExportFilter filter)
    {
        var result = await sut.ExecuteAsync(filter, Texts);
        Assert.True(result.IsSuccess);
        using var reader = new StreamReader(result.Value!.Csv, Encoding.UTF8);
        return (await reader.ReadToEndAsync(), result.Value.Count);
    }

    [Fact]
    public async Task UsesCommaAndDecimalPoint_EvenInGerman_SignedAmounts_AndCategoryTotals()
    {
        // Numbers on iPhone only splits commas into columns (#64 test 1.30.14), so the format ignores the language.
        var previous = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = new CultureInfo("de-DE");
        try
        {
            await AssertCommaFormat();
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    private static async Task AssertCommaFormat()
    {
        var sut = CreateSut(
            Booking("Supermarkt", 42.5m, TransactionType.Ausgabe, new DateTime(2025, 3, 10)),
            Booking("Lohn", 2000m, TransactionType.Einnahme, new DateTime(2025, 3, 1), kategorie: "cat-salary"));

        var (csv, count) = await Export(sut, new TransactionExportFilter(From, To));
        var lines = csv.Split("\r\n");

        Assert.Equal(2, count);
        Assert.Equal("Datum,Titel,Betrag,Typ,Kategorie,Konto,Verwendungszweck", lines[0]);
        Assert.Equal("2025-03-01,Lohn,2000.00,Einnahme,Gehalt,Giro,", lines[1]);
        Assert.Equal("2025-03-10,Supermarkt,-42.50,Ausgabe,Lebensmittel,Giro,", lines[2]);
        Assert.Contains("Gehalt,2000.00", lines);
        Assert.Contains("Lebensmittel,-42.50", lines);
        Assert.Contains("Summe,1957.50", lines);
    }

    [Fact]
    public async Task Filter_KeepsPeriodAccountAndCategory_AndLeavesOutTransfers()
    {
        var sut = CreateSut(
            Booking("In", 10m, TransactionType.Ausgabe, new DateTime(2025, 6, 1)),
            Booking("LetzterTag", 10m, TransactionType.Ausgabe, new DateTime(2025, 12, 31, 18, 0, 0)),
            Booking("Vorjahr", 10m, TransactionType.Ausgabe, new DateTime(2024, 12, 31)),
            Booking("AnderesKonto", 10m, TransactionType.Ausgabe, new DateTime(2025, 6, 1), account: "acc-old"),
            Booking("AndereKategorie", 10m, TransactionType.Einnahme, new DateTime(2025, 6, 1), kategorie: "cat-salary"),
            Booking("Umbuchung", 10m, TransactionType.Ausgabe, new DateTime(2025, 6, 1), transfer: true));

        var (csv, count) = await Export(sut, new TransactionExportFilter(From, To, "acc-giro", "cat-food"));

        Assert.Equal(2, count);
        Assert.Contains("In,", csv);
        Assert.Contains("LetzterTag,", csv);
        Assert.DoesNotContain("Vorjahr", csv);
        Assert.DoesNotContain("AnderesKonto", csv);
        Assert.DoesNotContain("AndereKategorie", csv);
        Assert.DoesNotContain("Umbuchung", csv);
    }

    [Fact]
    public async Task Cells_AreQuotedWhenNeeded_AndFormulasAreDefused()
    {
        var booking = Booking("Bäcker, Café", 5m, TransactionType.Ausgabe, new DateTime(2025, 2, 2));
        booking.Verwendungszweck = "=HYPERLINK(\"x\")";
        var sut = CreateSut(booking);

        var (csv, _) = await Export(sut, new TransactionExportFilter(From, To));

        Assert.Contains("\"Bäcker, Café\"", csv);
        Assert.Contains("\"'=HYPERLINK(\"\"x\"\")\"", csv);
    }

    [Fact]
    public async Task NoMatches_GivesOnlyTheHeader()
    {
        var (csv, count) = await Export(CreateSut(), new TransactionExportFilter(From, To));

        Assert.Equal(0, count);
        Assert.Equal("Datum,Titel,Betrag,Typ,Kategorie,Konto,Verwendungszweck\r\n", csv);
    }

    [Fact]
    public async Task LoadOptions_IncludesArchivedAccountsLast()
    {
        var (accounts, categories) = await CreateSut().LoadOptionsAsync();

        Assert.Equal(["Giro", "Altes Konto"], accounts.Select(a => a.Name));
        Assert.Equal(["Gehalt", "Lebensmittel"], categories.Select(c => c.Name));
    }
}
