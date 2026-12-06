using Microsoft.Maui.Layouts;

namespace Finanzuebersicht.Controls;

/// <summary>
/// Horizontal progress bar with a vertical marker line: the fill shows the spent share,
/// the marker where spending may stand today (budget pace).
/// </summary>
public class PaceBar : ContentView
{
    private const double TrackHeight = 8;
    private const double MarkerWidth = 2;
    private const double MarkerOverhang = 3;

    public static readonly BindableProperty ProgressProperty = BindableProperty.Create(
        nameof(Progress), typeof(double), typeof(PaceBar), 0d, propertyChanged: OnLayoutChanged);

    public static readonly BindableProperty MarkerProperty = BindableProperty.Create(
        nameof(Marker), typeof(double), typeof(PaceBar), 0d, propertyChanged: OnLayoutChanged);

    public static readonly BindableProperty FillColorProperty = BindableProperty.Create(
        nameof(FillColor), typeof(Color), typeof(PaceBar), Colors.Green,
        propertyChanged: (b, _, n) => ((PaceBar)b)._fill.Color = (Color)n);

    public static readonly BindableProperty TrackColorProperty = BindableProperty.Create(
        nameof(TrackColor), typeof(Color), typeof(PaceBar), Colors.LightGray,
        propertyChanged: (b, _, n) => ((PaceBar)b)._track.Color = (Color)n);

    public static readonly BindableProperty MarkerColorProperty = BindableProperty.Create(
        nameof(MarkerColor), typeof(Color), typeof(PaceBar), Colors.Black,
        propertyChanged: (b, _, n) => ((PaceBar)b)._marker.Color = (Color)n);

    private readonly BoxView _track = new() { CornerRadius = TrackHeight / 2 };
    private readonly BoxView _fill = new() { CornerRadius = TrackHeight / 2 };
    private readonly BoxView _marker = new() { CornerRadius = 1 };
    private readonly AbsoluteLayout _layout = new();

    public PaceBar()
    {
        HeightRequest = TrackHeight + 2 * MarkerOverhang;
        AutomationProperties.SetIsInAccessibleTree(this, false);
        _track.Color = TrackColor;
        _fill.Color = FillColor;
        _marker.Color = MarkerColor;
        _layout.Children.Add(_track);
        _layout.Children.Add(_fill);
        _layout.Children.Add(_marker);
        Content = _layout;
        _layout.SizeChanged += (_, _) => UpdateLayoutBounds();
        UpdateLayoutBounds();
    }

    /// <summary>Filled share, 0..1.</summary>
    public double Progress
    {
        get => (double)GetValue(ProgressProperty);
        set => SetValue(ProgressProperty, value);
    }

    /// <summary>Marker position, 0..1.</summary>
    public double Marker
    {
        get => (double)GetValue(MarkerProperty);
        set => SetValue(MarkerProperty, value);
    }

    public Color FillColor
    {
        get => (Color)GetValue(FillColorProperty);
        set => SetValue(FillColorProperty, value);
    }

    public Color TrackColor
    {
        get => (Color)GetValue(TrackColorProperty);
        set => SetValue(TrackColorProperty, value);
    }

    public Color MarkerColor
    {
        get => (Color)GetValue(MarkerColorProperty);
        set => SetValue(MarkerColorProperty, value);
    }

    private static void OnLayoutChanged(BindableObject bindable, object oldValue, object newValue)
        => ((PaceBar)bindable).UpdateLayoutBounds();

    private void UpdateLayoutBounds()
    {
        var width = Math.Max(0, _layout.Width);
        var progress = Math.Clamp(Progress, 0, 1);
        var marker = Math.Clamp(Marker, 0, 1);

        _layout.SetLayoutFlags(_track, AbsoluteLayoutFlags.WidthProportional);
        _layout.SetLayoutBounds(_track, new Rect(0, MarkerOverhang, 1, TrackHeight));

        _layout.SetLayoutFlags(_fill, AbsoluteLayoutFlags.None);
        _layout.SetLayoutBounds(_fill, new Rect(0, MarkerOverhang, width * progress, TrackHeight));
        _fill.IsVisible = progress > 0;

        _layout.SetLayoutFlags(_marker, AbsoluteLayoutFlags.None);
        _layout.SetLayoutBounds(_marker, new Rect(
            Math.Clamp(width * marker - MarkerWidth / 2, 0, Math.Max(0, width - MarkerWidth)),
            0,
            MarkerWidth,
            TrackHeight + 2 * MarkerOverhang));
    }
}
