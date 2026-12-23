using System.Globalization;
using Finanzuebersicht.Models;

namespace Finanzuebersicht.Tests.Models;

public class TransactionGroupTests
{
    private static readonly CultureInfo De = CultureInfo.GetCultureInfo("de-DE");
    private static readonly CultureInfo En = CultureInfo.GetCultureInfo("en-US");

    [Fact]
    public void Summe_IncomeMinusExpenses_IgnoresTransfers()
    {
        var group = new TransactionGroup(new DateTime(2026, 10, 5),
        [
            new Transaction { Betrag = 4200m, Typ = TransactionType.Einnahme },
            new Transaction { Betrag = 67.40m, Typ = TransactionType.Ausgabe },
            new Transaction { Betrag = 500m, Typ = TransactionType.Ausgabe, IsTransfer = true },
        ]);

        Assert.Equal(4132.60m, group.Summe);
        Assert.True(group.HasSumme);
    }

    [Fact]
    public void Summe_TreatsNegativeStoredExpenseLikePositive()
    {
        var group = new TransactionGroup(new DateTime(2026, 10, 8),
        [
            new Transaction { Betrag = -45.20m, Typ = TransactionType.Ausgabe },
            new Transaction { Betrag = 12.99m, Typ = TransactionType.Ausgabe },
        ]);

        Assert.Equal(-58.19m, group.Summe);
    }

    [Fact]
    public void HasSumme_FalseWhenOnlyTransfers()
    {
        var group = new TransactionGroup(new DateTime(2026, 10, 8),
        [
            new Transaction { Betrag = 100m, Typ = TransactionType.Ausgabe, IsTransfer = true },
            new Transaction { Betrag = 100m, Typ = TransactionType.Einnahme, IsTransfer = true },
        ]);

        Assert.False(group.HasSumme);
        Assert.Equal(string.Empty, group.SummeFormatiert);
    }

    [Fact]
    public void FormatKopfText_DayGroup_GermanWeekdayWithoutYearInCurrentYear()
    {
        var text = TransactionGroup.FormatKopfText(new DateTime(2026, 10, 26), isMonthGroup: false, De, today: new DateTime(2026, 11, 30));

        Assert.Equal("Montag, 26. Oktober", text);
    }

    [Fact]
    public void FormatKopfText_DayGroup_AppendsYearForOtherYears()
    {
        var text = TransactionGroup.FormatKopfText(new DateTime(2025, 12, 31), isMonthGroup: false, De, today: new DateTime(2026, 11, 30));

        Assert.Equal("Mittwoch, 31. Dezember 2025", text);
    }

    [Fact]
    public void FormatKopfText_DayGroup_English()
    {
        var text = TransactionGroup.FormatKopfText(new DateTime(2026, 10, 26), isMonthGroup: false, En, today: new DateTime(2026, 11, 30));

        Assert.Equal("Monday, October 26", text);
    }

    [Fact]
    public void FormatKopfText_MonthGroup_MonthAndYear()
    {
        var text = TransactionGroup.FormatKopfText(new DateTime(2026, 10, 1), isMonthGroup: true, De, today: new DateTime(2026, 11, 30));

        Assert.Equal("Oktober 2026", text);
    }

    [Fact]
    public void FormatSigned_PrefixesSign()
    {
        // ICU formats de-DE currency with a non-breaking space before the symbol.
        static string Plain(string s) => s.Replace('\u00A0', ' ').Replace('\u202F', ' ');

        Assert.Equal("+4.132,60 €", Plain(TransactionGroup.FormatSigned(4132.60m, De)));
        Assert.Equal("-58,19 €", Plain(TransactionGroup.FormatSigned(-58.19m, De)));
    }
}
