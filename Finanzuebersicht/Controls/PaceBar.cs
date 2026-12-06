using MauiApplication = Microsoft.Maui.Controls.Application;

namespace Finanzuebersicht.Controls;

/// <summary>
/// Horizontal progress bar with a vertical marker line: the fill shows the spent share,
/// the marker where spending may stand today (budget pace).
/// </summary>
public class PaceBar : GraphicsView
{
    private const float TrackHeight = 8f;
    private const float MarkerWidth = 2f;
    private const float MarkerOverhang = 3f;

    public static readonly BindableProperty ProgressProperty = BindableProperty.Create(
        nameof(Progress), typeof(double), typeof(PaceBar), 0d, propertyChanged: OnVisualChanged);

    public static readonly BindableProperty MarkerProperty = BindableProperty.Create(
        nameof(Marker), typeof(double), typeof(PaceBar), 0d, propertyChanged: OnVisualChanged);

    public static readonly BindableProperty FillColorProperty = BindableProperty.Create(
        nameof(FillColor), typeof(Color), typeof(PaceBar), Colors.Green, propertyChanged: OnVisualChanged);

    public PaceBar()
    {
        HeightRequest = TrackHeight + 2 * MarkerOverhang;
        BackgroundColor = Colors.Transparent;
        AutomationProperties.SetIsInAccessibleTree(this, false);
        Drawable = new PaceBarDrawable(this);
    }

    protected override void OnHandlerChanged()
    {
        base.OnHandlerChanged();
        if (MauiApplication.Current is not { } app)
            return;

        // Subscribe only while on screen so the app-wide event does not keep the control alive.
        app.RequestedThemeChanged -= OnThemeChanged;
        if (Handler is not null)
            app.RequestedThemeChanged += OnThemeChanged;
    }

    private void OnThemeChanged(object? sender, AppThemeChangedEventArgs e) => Invalidate();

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

    private static void OnVisualChanged(BindableObject bindable, object oldValue, object newValue)
        => ((PaceBar)bindable).Invalidate();

    private static Color ThemeColor(string lightKey, string darkKey, Color lightFallback, Color darkFallback)
    {
        var dark = MauiApplication.Current?.RequestedTheme == AppTheme.Dark;
        var key = dark ? darkKey : lightKey;
        return MauiApplication.Current?.Resources.TryGetValue(key, out var value) == true && value is Color color
            ? color
            : dark ? darkFallback : lightFallback;
    }

    private sealed class PaceBarDrawable(PaceBar owner) : IDrawable
    {
        public void Draw(ICanvas canvas, RectF dirtyRect)
        {
            var width = dirtyRect.Width;
            if (width <= 0)
                return;

            var progress = (float)Math.Clamp(owner.Progress, 0, 1);
            var marker = (float)Math.Clamp(owner.Marker, 0, 1);
            var radius = TrackHeight / 2;

            canvas.FillColor = ThemeColor("Gray200", "Gray900", Color.FromArgb("#E5E5EA"), Color.FromArgb("#3A3A3C"));
            canvas.FillRoundedRectangle(0, MarkerOverhang, width, TrackHeight, radius);

            if (progress > 0)
            {
                canvas.FillColor = owner.FillColor;
                canvas.FillRoundedRectangle(0, MarkerOverhang, Math.Max(TrackHeight, width * progress), TrackHeight, radius);
            }

            canvas.FillColor = ThemeColor("TextPrimary", "TextPrimaryDark", Colors.Black, Colors.White);
            var x = Math.Clamp(width * marker - MarkerWidth / 2, 0, Math.Max(0, width - MarkerWidth));
            canvas.FillRoundedRectangle(x, 0, MarkerWidth, TrackHeight + 2 * MarkerOverhang, 1);
        }
    }
}
