using System.Globalization;
using Finanzuebersicht.Models;

namespace Finanzuebersicht.Converters;

/// <summary>
/// Amount colour in the transaction list: income green, expenses in the normal text colour,
/// transfers grey. Red stays reserved for warnings (budget exceeded, errors).
/// </summary>
public class TransactionAmountColorConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is not Transaction t)
            return Colors.Gray;

        if (t.IsTransfer)
            return ColorResourceHelper.GetThemeColor("TextTertiary", "Gray600", Color.FromArgb("#8E8E93"), Color.FromArgb("#8E8E93"));

        return t.Typ == TransactionType.Einnahme
            ? ColorResourceHelper.GetThemeColor("Einnahme", "EinnahmeDark", Color.FromArgb("#34C759"), Color.FromArgb("#30D158"))
            : ColorResourceHelper.GetThemeColor("TextPrimary", "TextPrimaryDark", Color.FromArgb("#000000"), Color.FromArgb("#FFFFFF"));
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotImplementedException();
}
