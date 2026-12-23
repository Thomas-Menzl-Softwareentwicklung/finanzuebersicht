namespace Finanzuebersicht.Application.UseCases.Dashboard;

/// <summary>Einnahmen und Ausgaben eines Monats für den Verlauf im Dashboard.</summary>
public class MonthIncomeExpense
{
    public int Year { get; set; }
    public int Month { get; set; }
    public decimal Einnahmen { get; set; }
    public decimal Ausgaben { get; set; }
    public decimal Netto => Einnahmen - Ausgaben;
    public bool HasData => Einnahmen != 0 || Ausgaben != 0;
}

/// <summary>Verlauf der letzten Monate samt Kennzahlen (Gespart, Ø Ausgaben, bester Monat).</summary>
public class MonthTrendData
{
    /// <summary>Monate, ältester zuerst; der letzte ist der gewählte Monat.</summary>
    public List<MonthIncomeExpense> Monate { get; set; } = [];

    /// <summary>Einnahmen minus Ausgaben im gewählten (letzten) Monat.</summary>
    public decimal Gespart { get; set; }

    /// <summary>Gespart in Prozent der Einnahmen des gewählten Monats; null ohne Einnahmen.</summary>
    public decimal? SparQuote { get; set; }

    /// <summary>Durchschnittliche Ausgaben über die Monate mit Buchungen.</summary>
    public decimal DurchschnittAusgaben { get; set; }

    public int MonateMitDaten { get; set; }

    /// <summary>Monat mit dem höchsten Überschuss; null, wenn in keinem Monat etwas übrig blieb.</summary>
    public MonthIncomeExpense? BesterMonat { get; set; }

    public bool HasData => MonateMitDaten > 0;
}

public static class MonthTrendCalculator
{
    public static MonthTrendData Calculate(IReadOnlyList<MonthIncomeExpense> months)
    {
        var withData = months.Where(m => m.HasData).ToList();
        var last = months.Count > 0 ? months[^1] : null;

        var best = withData
            .Where(m => m.Netto > 0)
            .OrderByDescending(m => m.Netto)
            .FirstOrDefault();

        return new MonthTrendData
        {
            Monate = [.. months],
            Gespart = last?.Netto ?? 0m,
            SparQuote = last is { Einnahmen: > 0 } ? last.Netto / last.Einnahmen * 100m : null,
            DurchschnittAusgaben = withData.Count > 0 ? withData.Average(m => m.Ausgaben) : 0m,
            MonateMitDaten = withData.Count,
            BesterMonat = best
        };
    }
}
