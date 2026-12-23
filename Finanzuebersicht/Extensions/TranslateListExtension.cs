using System.Globalization;
using Finanzuebersicht.Services;
using Microsoft.Maui.Controls.Xaml;

namespace Finanzuebersicht.Extensions;

/// <summary>
/// Like <see cref="TranslateExtension"/>, but for a list of texts, separated by "|".
/// Usage: Segments="{loc:TranslateList Lbl_Monat|Lbl_Jahr}"
/// </summary>
[ContentProperty(nameof(Keys))]
public class TranslateListExtension : IMarkupExtension<BindingBase>
{
    private static readonly ToListConverter ListConverter = new();

    public string Keys { get; set; } = string.Empty;

    public BindingBase ProvideValue(IServiceProvider serviceProvider)
    {
        var binding = new MultiBinding { Mode = BindingMode.OneWay, Converter = ListConverter };
        foreach (var key in Keys.Split('|', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
            binding.Bindings.Add(new TranslateExtension { Key = key }.ProvideValue(serviceProvider));
        return binding;
    }

    object IMarkupExtension.ProvideValue(IServiceProvider serviceProvider)
        => ProvideValue(serviceProvider);

    private sealed class ToListConverter : IMultiValueConverter
    {
        // Always as many entries as keys: a shorter list would drop the selection of a segmented control.
        public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
            => values.Select(value => value as string ?? string.Empty).ToArray();

        public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture)
            => throw new NotSupportedException();
    }
}
