using Finanzuebersicht.Models;

namespace Finanzuebersicht.Tests.Models;

public class SparZielSummaryTests
{
    private static SparZielSummary Summary(decimal ziel, decimal aktuell, decimal verknuepft = 0m) => new()
    {
        SparZiel = new SparZiel { Id = "goal-1", Titel = "Urlaub", ZielBetrag = ziel, AktuellerBetrag = aktuell },
        VerknuepfterBetrag = verknuepft
    };

    [Theory]
    [InlineData(1000, 400, 0, false)]
    [InlineData(1000, 1000, 0, true)]
    [InlineData(1000, 700, 300, true)]  // linked bookings count towards the goal
    [InlineData(1000, 1200, 0, true)]
    [InlineData(0, 50, 0, false)]       // no target amount: never "reached"
    public void IsErreicht_ReflectsWhetherTheTargetIsMet(decimal ziel, decimal aktuell, decimal verknuepft, bool expected)
        => Assert.Equal(expected, Summary(ziel, aktuell, verknuepft).IsErreicht);

    [Fact]
    public void FortschrittDecimal_IsCappedAtOne_ForTheRing()
        => Assert.Equal(1d, Summary(1000, 1500).FortschrittDecimal);
}
