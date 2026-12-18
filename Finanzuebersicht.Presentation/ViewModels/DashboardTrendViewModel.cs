using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using Finanzuebersicht.Application.UseCases.Dashboard;
using Finanzuebersicht.Core.Services;
using Finanzuebersicht.Presentation.Services;
using Finanzuebersicht.Resources.Strings;

namespace Finanzuebersicht.ViewModels;

/// <summary>Ein Monat im Balkendiagramm „Letzte 6 Monate“.</summary>
public record TrendBarItem(int Year, int Month, string Label, decimal Einnahmen, decimal Ausgaben, bool IsSelected);

/// <summary>
/// Verlauf im Dashboard (Free): Einnahmen/Ausgaben der letzten sechs Monate plus die Kennzahlen
/// Gespart, Ø Ausgaben und bester Monat. Wird vom <see cref="DashboardViewModel"/> geladen.
/// </summary>
public partial class DashboardTrendViewModel(
    LoadMonthTrendUseCase loadMonthTrendUseCase,
    ILocalizationService localizationService) : ObservableObject
{
    private const string NoValue = "–";

    private readonly LoadMonthTrendUseCase _loadMonthTrendUseCase = loadMonthTrendUseCase;
    private readonly ILocalizationService _loc = localizationService;
    private MonthTrendData? _data;

    [ObservableProperty]
    private bool isVisible;

    [ObservableProperty]
    private IReadOnlyList<TrendBarItem> bars = [];

    [ObservableProperty]
    private decimal gespart;

    [ObservableProperty]
    private string sparQuoteText = string.Empty;

    [ObservableProperty]
    private decimal durchschnittAusgaben;

    [ObservableProperty]
    private string durchschnittDetail = string.Empty;

    [ObservableProperty]
    private string besterMonatText = NoValue;

    [ObservableProperty]
    private string besterMonatDetail = string.Empty;

    [ObservableProperty]
    private string accessibilitySummary = string.Empty;

    public async Task LoadAsync(DateTime selectedMonth, string? accountId, bool isForecast)
    {
        if (isForecast)
        {
            // Für Prognose-Monate gibt es noch keine Buchungen; der Verlauf würde nur leere Balken zeigen.
            _data = null;
            IsVisible = false;
            return;
        }

        _data = await _loadMonthTrendUseCase.ExecuteAsync(selectedMonth, accountId);
        Apply();
    }

    /// <summary>Formatiert Texte neu, z. B. nach einem Sprach- oder Währungswechsel.</summary>
    public void Refresh()
    {
        if (_data != null)
            Apply();
    }

    private void Apply()
    {
        var data = _data!;
        var culture = CultureInfo.CurrentCulture;
        var currency = CurrencyCulture.Instance;
        var last = data.Monate.Count > 0 ? data.Monate[^1] : null;

        Bars = data.Monate
            .Select(m => new TrendBarItem(
                m.Year,
                m.Month,
                new DateTime(m.Year, m.Month, 1).ToString("MMM", culture),
                m.Einnahmen,
                m.Ausgaben,
                ReferenceEquals(m, last)))
            .ToList();

        Gespart = data.Gespart;
        SparQuoteText = data.SparQuote is { } quote
            ? _loc.GetString(ResourceKeys.Fmt_DashboardSparquote, Math.Round(quote, MidpointRounding.AwayFromZero).ToString("0", culture))
            : string.Empty;

        DurchschnittAusgaben = data.DurchschnittAusgaben;
        DurchschnittDetail = data.MonateMitDaten == 1
            ? _loc.GetString(ResourceKeys.Lbl_DashboardEinMonat)
            : _loc.GetString(ResourceKeys.Fmt_DashboardMonate, data.MonateMitDaten);

        if (data.BesterMonat is { } best)
        {
            BesterMonatText = new DateTime(best.Year, best.Month, 1).ToString("MMMM", culture);
            BesterMonatDetail = _loc.GetString(ResourceKeys.Fmt_DashboardBesterMonatGespart, best.Netto.ToString("C0", currency));
        }
        else
        {
            BesterMonatText = NoValue;
            BesterMonatDetail = string.Empty;
        }

        AccessibilitySummary = BuildAccessibilitySummary(culture, currency);
        IsVisible = data.HasData;
        OnPropertyChanged(nameof(Gespart));
        OnPropertyChanged(nameof(DurchschnittAusgaben));
    }

    private string BuildAccessibilitySummary(CultureInfo culture, IFormatProvider currency)
    {
        var months = Bars.Select(b => _loc.GetString(
            ResourceKeys.Fmt_A11yTrendMonat,
            new DateTime(b.Year, b.Month, 1).ToString("MMMM", culture),
            b.Einnahmen.ToString("C", currency),
            b.Ausgaben.ToString("C", currency)));
        return $"{_loc.GetString(ResourceKeys.A11y_TrendChart)}. {string.Join("; ", months)}";
    }
}
