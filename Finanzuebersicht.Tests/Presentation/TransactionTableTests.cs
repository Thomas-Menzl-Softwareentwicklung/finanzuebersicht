using System.Globalization;
using Finanzuebersicht.Models;
using Finanzuebersicht.Presentation;

namespace Finanzuebersicht.Tests.Presentation;

public class TransactionTableTests
{
    private static readonly CultureInfo De = CultureInfo.GetCultureInfo("de-DE");
    private static readonly Dictionary<string, string> Categories = new() { ["cat-food"] = "Lebensmittel", ["cat-sal"] = "Gehalt", ["cat-ent"] = "Unterhaltung" };
    private static readonly Dictionary<string, string> Accounts = new() { ["acc-giro"] = "Girokonto", ["acc-cc"] = "Kreditkarte" };

    private static List<TransactionTableRow> Rows() => TransactionTable.BuildRows(
        [
            new Transaction { Id = "a", Titel = "Rewe", Betrag = 58.19m, Typ = TransactionType.Ausgabe, Datum = new DateTime(2026, 10, 26), KategorieId = "cat-food", AccountId = "acc-giro" },
            new Transaction { Id = "b", Titel = "Gehalt", Betrag = 4132.60m, Typ = TransactionType.Einnahme, Datum = new DateTime(2026, 10, 1), KategorieId = "cat-sal", AccountId = "acc-giro" },
            new Transaction { Id = "c", Titel = "Kino", Betrag = 24m, Typ = TransactionType.Ausgabe, Datum = new DateTime(2026, 10, 12), KategorieId = "cat-ent", AccountId = "acc-cc" },
            new Transaction { Id = "d", Titel = "Aldi", Betrag = 312m, Typ = TransactionType.Ausgabe, Datum = new DateTime(2026, 10, 12), KategorieId = "cat-food", AccountId = "acc-cc" },
        ],
        Categories, Accounts, De, De);

    private static string Ids(IEnumerable<TransactionTableRow> rows) => string.Concat(rows.Select(r => r.Transaction.Id));

    private static string Plain(string s) => s.Replace(' ', ' ').Replace(' ', ' ');

    [Fact]
    public void BuildRows_ResolvesNamesAndFormatsTexts()
    {
        var rows = Rows();

        Assert.Equal("26.10.2026", rows[0].DateText);
        Assert.Equal("Lebensmittel", rows[0].CategoryName);
        Assert.Equal("Girokonto", rows[0].AccountName);
        Assert.Equal("-58,19 €", Plain(rows[0].AmountText));
        Assert.Equal("+4.132,60 €", Plain(rows[1].AmountText));
    }

    [Fact]
    public void BuildRows_UnknownIdsGiveEmptyNames()
    {
        var rows = TransactionTable.BuildRows(
            [new Transaction { KategorieId = "missing", AccountId = null }],
            Categories, Accounts, De, De);

        Assert.Equal(string.Empty, rows[0].CategoryName);
        Assert.Equal(string.Empty, rows[0].AccountName);
    }

    [Fact]
    public void Sort_ByDateDescending_NewestFirst_TiesByTitle()
    {
        Assert.Equal("adcb", Ids(TransactionTable.Sort(Rows(), TransactionSortColumn.Datum, ascending: false, De)));
    }

    [Fact]
    public void Sort_ByDateAscending_OldestFirst()
    {
        Assert.Equal("bdca", Ids(TransactionTable.Sort(Rows(), TransactionSortColumn.Datum, ascending: true, De)));
    }

    [Fact]
    public void Sort_ByTitle_IsAlphabetical()
    {
        Assert.Equal("dbca", Ids(TransactionTable.Sort(Rows(), TransactionSortColumn.Titel, ascending: true, De)));
        Assert.Equal("acbd", Ids(TransactionTable.Sort(Rows(), TransactionSortColumn.Titel, ascending: false, De)));
    }

    [Fact]
    public void Sort_ByAmountAscending_LargestExpenseFirst_IncomeLast()
    {
        Assert.Equal("dacb", Ids(TransactionTable.Sort(Rows(), TransactionSortColumn.Betrag, ascending: true, De)));
    }

    [Fact]
    public void Sort_ByCategory_TiesNewestFirst()
    {
        // Gehalt, Lebensmittel (Rewe 26.10. before Aldi 12.10.), Unterhaltung
        Assert.Equal("badc", Ids(TransactionTable.Sort(Rows(), TransactionSortColumn.Kategorie, ascending: true, De)));
    }

    [Fact]
    public void Sort_ByAccount_TiesNewestFirst()
    {
        // Girokonto (Rewe, Gehalt), Kreditkarte (Aldi and Kino same day → by title)
        Assert.Equal("abdc", Ids(TransactionTable.Sort(Rows(), TransactionSortColumn.Konto, ascending: true, De)));
    }

    [Theory]
    [InlineData(TransactionSortColumn.Datum, false)]
    [InlineData(TransactionSortColumn.Titel, true)]
    [InlineData(TransactionSortColumn.Kategorie, true)]
    [InlineData(TransactionSortColumn.Konto, true)]
    [InlineData(TransactionSortColumn.Betrag, true)]
    public void DefaultAscending_PerColumn(TransactionSortColumn column, bool expected)
    {
        Assert.Equal(expected, TransactionTable.DefaultAscending(column));
    }

    [Fact]
    public void Indicator_OnlyOnActiveColumn()
    {
        Assert.Equal("▲", TransactionTable.Indicator(TransactionSortColumn.Titel, TransactionSortColumn.Titel, true));
        Assert.Equal("▼", TransactionTable.Indicator(TransactionSortColumn.Titel, TransactionSortColumn.Titel, false));
        Assert.Equal(string.Empty, TransactionTable.Indicator(TransactionSortColumn.Datum, TransactionSortColumn.Titel, true));
    }
}
