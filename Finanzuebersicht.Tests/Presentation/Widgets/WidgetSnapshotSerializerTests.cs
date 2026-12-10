using Finanzuebersicht.Application.UseCases.Dashboard;
using Finanzuebersicht.Application.UseCases.Widgets;
using Finanzuebersicht.Presentation.Services.Widgets;

namespace Finanzuebersicht.Tests.Presentation.Widgets;

public class WidgetSnapshotSerializerTests
{
    [Fact]
    public void Serialize_UsesCamelCaseAndDateOnly()
    {
        var snapshot = new WidgetSnapshot
        {
            GeneratedAt = new DateTime(2026, 12, 20, 8, 30, 0, DateTimeKind.Utc),
            ValidUntil = new DateTime(2026, 12, 31),
            CurrencyCode = "EUR",
            LanguageCode = "de",
            HasPro = true,
            HideOnLockScreen = true,
            Days =
            [
                new WidgetDay(new DateTime(2026, 12, 20), true, 412.5m, 34.38m, 12, 0.62m, 0.645m, 15m,
                    FreeToSpendPace.OverPlan,
                    [new WidgetCategoryDay("food", "Lebensmittel", 0.78m, FreeToSpendPace.OverPlan)],
                    new WidgetFixedCost("Miete", new DateTime(2026, 12, 23), 850m, 3))
            ],
            Goals = [new WidgetGoal("g1", "Urlaub", "🏖", 3000m, 2040m)],
            Categories = [new WidgetCategoryOption("food", "Lebensmittel")]
        };

        var json = WidgetSnapshotSerializer.Serialize(snapshot);

        Assert.Contains("\"schemaVersion\":1", json);
        Assert.Contains("\"validUntil\":\"2026-12-31\"", json);
        Assert.Contains("\"date\":\"2026-12-20\"", json);
        Assert.Contains("\"pace\":\"overPlan\"", json);
        Assert.Contains("\"freeToSpend\":412.5", json);
        Assert.Contains("\"nextFixedCost\":{\"title\":\"Miete\",\"date\":\"2026-12-23\",\"amount\":850,\"daysUntil\":3}", json);
        Assert.Contains("\"generatedAt\":\"2026-12-20T08:30:00", json);
        Assert.Contains("Urlaub", json);
    }

    [Fact]
    public void Serialize_NullFixedCost_WritesNull()
    {
        var snapshot = new WidgetSnapshot
        {
            Days = [new WidgetDay(new DateTime(2026, 12, 20), false, 0, 0, 12, 1, 0.6m, 0, FreeToSpendPace.OnPlan, [], null)]
        };

        Assert.Contains("\"nextFixedCost\":null", WidgetSnapshotSerializer.Serialize(snapshot));
    }
}
