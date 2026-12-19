using System.Globalization;
using Finanzuebersicht.Presentation;

namespace Finanzuebersicht.Tests.Presentation;

public class ListSearchTests
{
    [Theory]
    [InlineData(null, "Lebensmittel", true)]
    [InlineData("   ", "Lebensmittel", true)]
    [InlineData("mittel", "Lebensmittel", true)]
    [InlineData("LEBENS", "Lebensmittel", true)]
    [InlineData("cafe", "Café", true)]
    [InlineData(" giro ", "Girokonto", true)]
    [InlineData("Urlaub", "Lebensmittel", false)]
    public void Matches_IgnoresCaseAccentsAndSurroundingSpaces(string? query, string field, bool expected)
    {
        var previous = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = new CultureInfo("de-DE");
        try
        {
            Assert.Equal(expected, ListSearch.Matches(query, field));
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    [Fact]
    public void Matches_SkipsEmptyFields()
        => Assert.True(ListSearch.Matches("giro", null, "", "Girokonto"));

    [Fact]
    public void Filter_WithoutQuery_KeepsAllItemsInOrder()
    {
        var result = ListSearch.Filter(["b", "a", "c"], "", s => [s]);
        Assert.Equal(["b", "a", "c"], result);
    }

    [Fact]
    public void Filter_WithQuery_KeepsOnlyMatches()
    {
        var result = ListSearch.Filter(["Miete", "Strom", "Mietkaution"], "miet", s => [s]);
        Assert.Equal(["Miete", "Mietkaution"], result);
    }
}
