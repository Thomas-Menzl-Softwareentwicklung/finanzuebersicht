using Finanzuebersicht.Converters;
using Finanzuebersicht.Models;
using Microsoft.Maui.Graphics;
using System.Collections.Generic;
using System.Linq;

namespace Finanzuebersicht.Charts;

/// <summary>
/// Zeichnet ein Donut-Diagramm für Kategorie-Ausgaben mit MAUI Graphics.
/// Segmente werden als Polygone approximiert (vermeidet PathF.AddArc-Bugs).
/// </summary>
public class DonutChartDrawable : IDrawable
{
    private const int ArcSteps = 60;
    private static readonly Color FallbackColor = ColorResourceHelper.GetColor("Primary", Color.FromArgb("#007AFF"));

    // Theme-abhängige Farben werden zur Laufzeit ausgelesen
    private static Color TextColor =>
        ColorResourceHelper.GetThemeColor(
            "Gray900",
            "Gray100",
            Color.FromArgb("#1C1C1E"),
            Color.FromArgb("#F2F2F7"));

    private static Color SecondaryTextColor =>
        ColorResourceHelper.GetThemeColor(
            "Gray600",
            "Gray600",
            Color.FromArgb("#6C6C70"),
            Color.FromArgb("#8E8E93"));

    // Der Donut steht in einer Karte: Loch in Kartenfarbe.
    private static Color HoleColor =>
        ColorResourceHelper.GetThemeColor(
            "CardBackground",
            "CardBackgroundDark",
            Color.FromArgb("#FFFFFF"),
            Color.FromArgb("#2C2C2E"));

    public IReadOnlyList<CategorySummary> Items { get; set; } = [];

    /// <summary>Legende rechts neben dem Ring zeichnen. Aus: Ring zentriert und so groß wie die Fläche.</summary>
    public bool ShowLegend { get; set; } = true;

    /// <summary>Optionaler Text in der Mitte (z. B. Gesamtbetrag), nur ohne Legende.</summary>
    public string? CenterText { get; set; }

    /// <summary>Optionale zweite Zeile in der Mitte (z. B. „ausgegeben“).</summary>
    public string? CenterSubText { get; set; }

    public void Draw(ICanvas canvas, RectF dirtyRect)
    {
        var items = Items.Where(i => i.Total > 0).ToList();
        if (items.Count == 0) return;

        canvas.Antialias = true;

        // Layout: Donut links, Legende rechts – oder zentriert ohne Legende
        float donutSize = ShowLegend
            ? Math.Min(dirtyRect.Height, dirtyRect.Width * 0.45f)
            : Math.Min(dirtyRect.Height, dirtyRect.Width);
        float cx = ShowLegend ? donutSize / 2f : dirtyRect.Width / 2f;
        float cy = dirtyRect.Height / 2f;
        float outerR = ShowLegend ? donutSize * 0.44f : donutSize * 0.48f;
        float innerR = outerR * (ShowLegend ? 0.55f : 0.68f);

        // --- Segmente als Polygon-Annäherung zeichnen ---
        decimal total = items.Sum(i => i.Total);
        float startDeg = -90f;

        foreach (var item in items)
        {
            float sweep = (float)((double)item.Total / (double)total * 360.0);
            canvas.FillColor = ParseColor(item.Color);
            canvas.FillPath(BuildWedge(cx, cy, outerR, startDeg, sweep));
            startDeg += sweep;
        }

        // --- Donut-Loch ---
        canvas.FillColor = HoleColor;
        canvas.FillCircle(cx, cy, innerR);

        if (!ShowLegend)
        {
            DrawCenterText(canvas, cx, cy, innerR);
            return;
        }

        // --- Legende rechts ---
        float legendX = donutSize + 12f;
        float availWidth = dirtyRect.Width - legendX - 4f;
        if (availWidth < 60) return;

        float rowH = Math.Min(22f, dirtyRect.Height / Math.Max(items.Count, 1));
        float dotR = Math.Max(4f, rowH * 0.25f);
        float fontSize = Math.Max(11f, rowH * 0.58f);
        float totalLegendH = items.Count * rowH;
        float legendY = (dirtyRect.Height - totalLegendH) / 2f;

        foreach (var item in items)
        {
            float midY = legendY + rowH / 2f;

            // Farbpunkt
            canvas.FillColor = ParseColor(item.Color);
            canvas.FillCircle(legendX + dotR, midY, dotR);

            float textX = legendX + dotR * 2 + 5f;
            float textW = availWidth - dotR * 2 - 5f;

            // Kategoriename
            canvas.FontSize = fontSize;
            canvas.FontColor = TextColor;
            canvas.DrawString(
                item.CategoryName,
                textX, legendY, textW, rowH,
                HorizontalAlignment.Left, VerticalAlignment.Center);

            // Prozentzahl
            if (total > 0)
            {
                string pct = $"{(double)item.Total / (double)total:P0}";
                canvas.FontSize = Math.Max(10f, fontSize - 2f);
                canvas.FontColor = SecondaryTextColor;
                canvas.DrawString(pct,
                    textX, legendY, textW - 2f, rowH,
                    HorizontalAlignment.Right, VerticalAlignment.Center);
            }

            legendY += rowH;
        }
    }

    private void DrawCenterText(ICanvas canvas, float cx, float cy, float innerR)
    {
        if (string.IsNullOrEmpty(CenterText)) return;

        float width = innerR * 1.8f;
        bool hasSub = !string.IsNullOrEmpty(CenterSubText);
        float mainSize = Math.Clamp(innerR * 0.36f, 11f, 18f);
        float subSize = Math.Max(10f, mainSize * 0.62f);

        canvas.Font = Microsoft.Maui.Graphics.Font.DefaultBold;
        canvas.FontSize = mainSize;
        canvas.FontColor = TextColor;
        float mainY = hasSub ? cy - mainSize * 0.95f : cy - mainSize * 0.7f;
        canvas.DrawString(CenterText, cx - width / 2f, mainY, width, mainSize * 1.4f,
            HorizontalAlignment.Center, VerticalAlignment.Center);
        canvas.Font = Microsoft.Maui.Graphics.Font.Default;

        if (hasSub)
        {
            canvas.FontSize = subSize;
            canvas.FontColor = SecondaryTextColor;
            canvas.DrawString(CenterSubText, cx - width / 2f, cy + mainSize * 0.4f, width, subSize * 1.4f,
                HorizontalAlignment.Center, VerticalAlignment.Center);
        }
    }

    /// <summary>Baut einen Tortenschnitt als PathF aus Liniensegmenten.</summary>
    private static PathF BuildWedge(float cx, float cy, float r, float startDeg, float sweepDeg)
    {
        var path = new PathF();
        path.MoveTo(cx, cy);

        int steps = Math.Max(3, (int)(ArcSteps * sweepDeg / 360f));
        for (int i = 0; i <= steps; i++)
        {
            float deg = startDeg + sweepDeg * i / steps;
            float rad = DegToRad(deg);
            path.LineTo(cx + r * MathF.Cos(rad), cy + r * MathF.Sin(rad));
        }

        path.Close();
        return path;
    }

    private static float DegToRad(float deg) => deg * MathF.PI / 180f;

    private static Color ParseColor(string? hex)
    {
        if (string.IsNullOrWhiteSpace(hex)) return FallbackColor;
        try { return Color.FromArgb(hex); }
        catch { return FallbackColor; }
    }
}

