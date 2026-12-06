using Finanzuebersicht.Converters;
using Finanzuebersicht.ViewModels;
using Microsoft.Maui.Graphics;
using System.Collections.Generic;
using System.Linq;

namespace Finanzuebersicht.Charts;

/// <summary>
/// Gruppiertes Balkendiagramm „Einnahmen/Ausgaben der letzten Monate“ für das Dashboard.
/// Pro Monat ein grüner Einnahmen- und ein blauer Ausgabenbalken; der gewählte Monat ist fett beschriftet.
/// (Der 12-Monats-Verlauf der Jahresansicht bleibt im <see cref="BarChartDrawable"/>.)
/// </summary>
public class IncomeExpenseBarChartDrawable : IDrawable
{
    public IReadOnlyList<TrendBarItem> Months { get; set; } = [];

    private static Color IncomeColor => ColorResourceHelper.GetThemeColor("Einnahme", "EinnahmeDark",
        Color.FromArgb("#34C759"), Color.FromArgb("#30D158"));

    private static Color ExpenseColor => ColorResourceHelper.GetThemeColor("Primary", "PrimaryDark",
        Color.FromArgb("#007AFF"), Color.FromArgb("#0A84FF"));

    private static Color LabelColor => ColorResourceHelper.GetThemeColor("Gray600", "Gray400",
        Color.FromArgb("#6C6C70"), Color.FromArgb("#AEAEB2"));

    private static Color SelectedLabelColor => ColorResourceHelper.GetThemeColor("Gray900", "Gray100",
        Color.FromArgb("#1C1C1E"), Color.FromArgb("#F2F2F7"));

    private static Color GridColor => ColorResourceHelper.GetThemeColor("Gray200", "Gray700",
        Color.FromArgb("#E5E5EA"), Color.FromArgb("#3A3A3C"));

    public void Draw(ICanvas canvas, RectF dirtyRect)
    {
        var months = Months;
        if (months.Count == 0) return;

        canvas.Antialias = true;

        const float paddingTop = 6f;
        const float labelHeight = 18f;
        float chartHeight = dirtyRect.Height - paddingTop - labelHeight;
        float baseY = paddingTop + chartHeight;
        if (chartHeight <= 0) return;

        decimal maxVal = months.Max(m => Math.Max(m.Einnahmen, m.Ausgaben));
        if (maxVal <= 0) maxVal = 1;

        float slot = dirtyRect.Width / months.Count;
        float barWidth = Math.Clamp(slot * 0.22f, 6f, 16f);
        const float gap = 3f;

        canvas.StrokeColor = GridColor;
        canvas.StrokeSize = 1f;
        canvas.DrawLine(0, baseY, dirtyRect.Width, baseY);

        for (int i = 0; i < months.Count; i++)
        {
            var month = months[i];
            float center = slot * i + slot / 2f;

            DrawBar(canvas, center - gap / 2f - barWidth, baseY, barWidth, chartHeight, month.Einnahmen, maxVal, IncomeColor);
            DrawBar(canvas, center + gap / 2f, baseY, barWidth, chartHeight, month.Ausgaben, maxVal, ExpenseColor);

            canvas.FontSize = 11f;
            canvas.FontColor = month.IsSelected ? SelectedLabelColor : LabelColor;
            canvas.Font = month.IsSelected ? Microsoft.Maui.Graphics.Font.DefaultBold : Microsoft.Maui.Graphics.Font.Default;
            canvas.DrawString(month.Label, slot * i, baseY + 3f, slot, labelHeight - 3f,
                HorizontalAlignment.Center, VerticalAlignment.Top);
        }

        canvas.Font = Microsoft.Maui.Graphics.Font.Default;
    }

    private static void DrawBar(ICanvas canvas, float x, float baseY, float width, float chartHeight, decimal value, decimal maxVal, Color color)
    {
        if (value <= 0) return;

        float height = Math.Max(2f, chartHeight * (float)(value / maxVal));
        canvas.FillColor = color;
        // Nur oben abgerundet, unten bündig auf der Grundlinie.
        canvas.FillRoundedRectangle(x, baseY - height, width, height, 3f, 3f, 0f, 0f);
    }
}
