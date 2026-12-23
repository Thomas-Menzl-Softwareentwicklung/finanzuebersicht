using System.Globalization;
using Finanzuebersicht.Core.Services;

namespace Finanzuebersicht.Models;

public class TransactionGroup(DateTime datum, IEnumerable<Transaction> transaktionen, bool isMonthGroup = false) : List<Transaction>(transaktionen)
{
    public DateTime Datum { get; } = datum;
    public bool IsMonthGroup { get; } = isMonthGroup;
    public string DatumFormatiert { get; } = isMonthGroup
        ? datum.ToString("MMMM yyyy", System.Globalization.CultureInfo.CurrentCulture)
        : datum.ToString("dd. MMMM yyyy", System.Globalization.CultureInfo.CurrentCulture);

    /// <summary>Group header: weekday + day for day groups ("Montag, 26. Oktober"), month + year for month groups.</summary>
    public string KopfText => FormatKopfText(Datum, IsMonthGroup, CultureInfo.CurrentCulture, DateTime.Today);

    /// <summary>Net amount of the group: income minus expenses. Transfers are excluded.</summary>
    public decimal Summe => this
        .Where(t => !t.IsTransfer)
        .Sum(t => t.Typ == TransactionType.Einnahme ? Math.Abs(t.Betrag) : -Math.Abs(t.Betrag));

    /// <summary>False when the group only holds transfers (no meaningful sum to show).</summary>
    public bool HasSumme => this.Any(t => !t.IsTransfer);

    /// <summary>Signed sum in the display currency, e.g. "-58,19 €" / "+4.132,60 €".</summary>
    public string SummeFormatiert => HasSumme ? FormatSigned(Summe, CurrencyCulture.Instance) : string.Empty;

    /// <summary>Screen reader text for the group header (header text plus sum).</summary>
    public string KopfBeschreibung => HasSumme ? $"{KopfText}, {SummeFormatiert}" : KopfText;

    public static string FormatKopfText(DateTime datum, bool isMonthGroup, CultureInfo culture, DateTime today)
    {
        if (isMonthGroup)
            return datum.ToString("MMMM yyyy", culture);

        var weekday = datum.ToString("dddd", culture);
        var monthDay = datum.ToString(culture.DateTimeFormat.MonthDayPattern, culture);
        var text = $"{weekday}, {monthDay}";
        return datum.Year == today.Year ? text : $"{text} {datum.Year.ToString(culture)}";
    }

    public static string FormatSigned(decimal amount, CultureInfo currencyCulture)
    {
        var sign = amount >= 0 ? "+" : "-";
        return $"{sign}{Math.Abs(amount).ToString("C", currencyCulture)}";
    }
}
