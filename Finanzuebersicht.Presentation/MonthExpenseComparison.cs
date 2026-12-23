using System.Globalization;

namespace Finanzuebersicht.Presentation;

/// <summary>
/// Expenses of the shown month against the month before (transactions list header).
/// Amounts are positive expense totals.
/// </summary>
public sealed record MonthExpenseComparison(decimal Aktuell, decimal Vormonat)
{
    public const string MinusSign = "−";

    public bool HasData => Aktuell > 0 || Vormonat > 0;

    public bool HasVormonat => Vormonat > 0;

    /// <summary>Change against the previous month in percent, rounded to whole numbers; null without previous data.</summary>
    public decimal? ChangePercent => HasVormonat
        ? Math.Round((Aktuell - Vormonat) / Vormonat * 100m, 0, MidpointRounding.AwayFromZero)
        : null;

    /// <summary>True when less was spent than in the previous month (shown in green).</summary>
    public bool IsLower => HasVormonat && Aktuell < Vormonat;

    /// <summary>Share of the larger of both months, 0..1, for the mini bars.</summary>
    public double AktuellRatio => Ratio(Aktuell);

    public double VormonatRatio => Ratio(Vormonat);

    /// <summary>"−46 %" (de) / "+12%" (en); empty without previous data.</summary>
    public string FormatChange(CultureInfo culture)
    {
        if (ChangePercent is not { } percent)
            return string.Empty;

        var sign = percent < 0 ? MinusSign : percent > 0 ? "+" : string.Empty;
        return sign + (Math.Abs(percent) / 100m).ToString("P0", culture);
    }

    private double Ratio(decimal value)
    {
        var max = Math.Max(Aktuell, Vormonat);
        return max <= 0 ? 0 : (double)(value / max);
    }
}
