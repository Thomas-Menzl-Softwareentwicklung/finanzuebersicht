using MauiApplication = Microsoft.Maui.Controls.Application;

namespace Finanzuebersicht.Controls;

/// <summary>
/// Circular progress: a grey track and a coloured arc from 12 o'clock clockwise.
/// Text in the middle (percent, check mark) is laid over it in XAML.
/// </summary>
public class ProgressRing : GraphicsView
{
    public static readonly BindableProperty ProgressProperty = BindableProperty.Create(
        nameof(Progress), typeof(double), typeof(ProgressRing), 0d, propertyChanged: OnVisualChanged);

    public static readonly BindableProperty FillColorProperty = BindableProperty.Create(
        nameof(FillColor), typeof(Color), typeof(ProgressRing), Colors.Green, propertyChanged: OnVisualChanged);

    public static readonly BindableProperty ThicknessProperty = BindableProperty.Create(
        nameof(Thickness), typeof(double), typeof(ProgressRing), 6d, propertyChanged: OnVisualChanged);

    public ProgressRing()
    {
        BackgroundColor = Colors.Transparent;
        AutomationProperties.SetIsInAccessibleTree(this, false);
        Drawable = new ProgressRingDrawable(this);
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

    public Color FillColor
    {
        get => (Color)GetValue(FillColorProperty);
        set => SetValue(FillColorProperty, value);
    }

    /// <summary>Stroke width of track and arc.</summary>
    public double Thickness
    {
        get => (double)GetValue(ThicknessProperty);
        set => SetValue(ThicknessProperty, value);
    }

    private static void OnVisualChanged(BindableObject bindable, object oldValue, object newValue)
        => ((ProgressRing)bindable).Invalidate();

    private static Color ThemeColor(string lightKey, string darkKey, Color lightFallback, Color darkFallback)
    {
        var dark = MauiApplication.Current?.RequestedTheme == AppTheme.Dark;
        var key = dark ? darkKey : lightKey;
        return MauiApplication.Current?.Resources.TryGetValue(key, out var value) == true && value is Color color
            ? color
            : dark ? darkFallback : lightFallback;
    }

    /// <summary>Sweep of the arc in degrees for a progress value; clamps to 0..360.</summary>
    internal static float SweepDegrees(double progress) => (float)(Math.Clamp(progress, 0, 1) * 360);

    private sealed class ProgressRingDrawable(ProgressRing owner) : IDrawable
    {
        public void Draw(ICanvas canvas, RectF dirtyRect)
        {
            var thickness = (float)Math.Max(1, owner.Thickness);
            var size = Math.Min(dirtyRect.Width, dirtyRect.Height) - thickness;
            if (size <= 0)
                return;

            var x = dirtyRect.Center.X - size / 2;
            var y = dirtyRect.Center.Y - size / 2;
            canvas.StrokeSize = thickness;
            canvas.StrokeLineCap = LineCap.Round;

            canvas.StrokeColor = ThemeColor("Gray200", "Gray900", Color.FromArgb("#E5E5EA"), Color.FromArgb("#3A3A3C"));
            canvas.DrawEllipse(x, y, size, size);

            var sweep = SweepDegrees(owner.Progress);
            if (sweep <= 0)
                return;

            canvas.StrokeColor = owner.FillColor;
            if (sweep >= 360)
            {
                canvas.DrawEllipse(x, y, size, size);
                return;
            }

            // MAUI angles: 0° = 3 o'clock, counter-clockwise positive. Start at 12 o'clock, run clockwise.
            canvas.DrawArc(x, y, size, size, 90, 90 - sweep, clockwise: true, closed: false);
        }
    }
}
