using System.Globalization;

namespace Finanzuebersicht.Converters;

/// <summary>
/// Turns a category color like "#5856D6" into a <see cref="Color"/> and back; the parameter sets the alpha (0–1).
/// The way back is always opaque, because categories store no transparency.
/// </summary>
public class HexColorConverter : IValueConverter
{
    private static readonly Color Fallback = Color.FromArgb("#8E8E93");

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var color = value is string hex && Color.TryParse(hex, out var parsed) ? parsed : Fallback;
        if (parameter is not null
            && float.TryParse(parameter.ToString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var alpha))
            color = color.WithAlpha(alpha);
        return color;
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => value is Color color ? color.WithAlpha(1f).ToHex() : BindableProperty.UnsetValue;
}
