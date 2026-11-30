using System.Globalization;
using Finanzuebersicht.Models;
using Finanzuebersicht.Presentation;
using Finanzuebersicht.Resources.Strings;
using Finanzuebersicht.Services;

namespace Finanzuebersicht.Converters;

/// <summary>
/// values[0] = Transaction, values[1] = CategoryNameMap, values[2] = AccountMap →
/// "Kategorie · Konto · Dauerauftrag".
/// </summary>
public class TransactionSubtitleConverter : IMultiValueConverter
{
    public object Convert(object[] values, Type targetType, object? parameter, CultureInfo culture)
    {
        if (values.Length < 1 || values[0] is not Transaction transaction)
            return string.Empty;

        var categoryNames = values.Length >= 2 ? values[1] as IReadOnlyDictionary<string, string> : null;
        var accountNames = values.Length >= 3 ? values[2] as IReadOnlyDictionary<string, string> : null;
        var recurringLabel = LocalizationResourceManager.Current[ResourceKeys.Lbl_AusDauerauftrag];

        return TransactionRowText.BuildSubtitle(transaction, categoryNames, accountNames, recurringLabel);
    }

    public object[] ConvertBack(object value, Type[] targetTypes, object? parameter, CultureInfo culture)
        => throw new NotImplementedException();
}
