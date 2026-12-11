using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Finanzuebersicht.Application.UseCases.Dashboard;
using Finanzuebersicht.Core.Licensing;
using Finanzuebersicht.Core.Services;
using Finanzuebersicht.Navigation;
using Finanzuebersicht.Presentation.Services;
using Finanzuebersicht.Resources.Strings;
using Microsoft.Extensions.Logging;

namespace Finanzuebersicht.ViewModels;

/// <summary>
/// Monthly review page (Free): savings rate, budgets, savings goals and categories vs. the previous month.
/// With Pro it adds "Aufgefallen" (largest expense, price increases, categories above usual); Free sees a locked card.
/// </summary>
public partial class MonthReviewViewModel(
    LoadMonthReviewUseCase loadMonthReviewUseCase,
    ILocalizationService localization,
    IClock clock,
    LoadMonthHighlightsUseCase? loadMonthHighlightsUseCase = null,
    ILicenseService? license = null,
    IProOverviewService? proOverview = null,
    ILogger<MonthReviewViewModel>? logger = null,
    CultureInfo? culture = null) : ObservableObject, IApplyQueryAttributes, ILocalizableViewModel, IAutoLoadViewModel
{
    private MonthReviewData? _data;
    private MonthHighlights? _highlights;
    private bool _highlightsFailed;
    private DateTime _month = FirstOfMonth(clock.Today).AddMonths(-1);

    private CultureInfo Culture => culture ?? CultureInfo.CurrentCulture;
    private static CultureInfo Money => CurrencyCulture.Instance;

    [ObservableProperty]
    private bool isLoading;

    [ObservableProperty]
    private bool hasData;

    [ObservableProperty]
    private IReadOnlyList<MonthReviewCategoryItem> kategorien = [];

    [ObservableProperty]
    private IReadOnlyList<MonthReviewGoalItem> sparziele = [];

    [ObservableProperty]
    private IReadOnlyList<MonthHighlightItem> highlights = [];

    public System.Windows.Input.ICommand AutoLoadCommand => LoadCommand;

    /// <summary>The "Aufgefallen" card is shown once the month has data (never inside the shared image).</summary>
    public bool ShowHighlights => HasData && loadMonthHighlightsUseCase is not null && !_highlightsFailed;
    public bool IsHighlightsLocked => !(license?.HasPro ?? false);
    public bool HasNoHighlights => !IsHighlightsLocked && _highlights is { IsEmpty: true };

    public DateTime Month => _month;
    public string MonthTitle => _month.ToString("MMMM yyyy", Culture);
    public bool IsMonthInProgress => _month == FirstOfMonth(clock.Today);
    public bool CanGoNext => _month < FirstOfMonth(clock.Today);

    public decimal Gespart => _data?.Gespart ?? 0;
    public bool SavedPositive => Gespart >= 0;
    public string SavedLabel => localization.GetString(SavedPositive ? ResourceKeys.Review_Saved : ResourceKeys.Review_Overspent);
    public string SavedAmountText => Math.Abs(Gespart).ToString("C", Money);

    public string SavingsRateText => _data?.Sparquote is { } rate && rate > 0
        ? localization.GetString(ResourceKeys.Review_Fmt_SavingsRate, Math.Round(rate, MidpointRounding.AwayFromZero).ToString("0", Culture))
        : string.Empty;

    public string IncomeExpensesText => localization.GetString(ResourceKeys.Review_Fmt_IncomeExpenses,
        (_data?.Einnahmen ?? 0).ToString("C", Money),
        (_data?.Ausgaben ?? 0).ToString("C", Money));

    public string ComparisonText
    {
        get
        {
            if (_data is null || _data.GespartDifferenz == 0)
                return string.Empty;
            var key = _data.GespartDifferenz > 0 ? ResourceKeys.Review_Fmt_SavedMore : ResourceKeys.Review_Fmt_SavedLess;
            return localization.GetString(key, Math.Abs(_data.GespartDifferenz).ToString("C", Money), _month.AddMonths(-1).ToString("MMMM", Culture));
        }
    }

    public bool HasBudgets => _data?.BudgetsGesamt > 0;
    public bool BudgetsOverspent => _data?.UeberschritteneBudgets.Count > 0;

    public string BudgetsValue => HasBudgets
        ? localization.GetString(ResourceKeys.Review_Fmt_BudgetsKept, _data!.BudgetsEingehalten, _data.BudgetsGesamt)
        : "–";

    public string BudgetsDetail
    {
        get
        {
            if (!HasBudgets)
                return localization.GetString(ResourceKeys.Review_NoBudgets);
            return BudgetsOverspent
                ? localization.GetString(ResourceKeys.Review_Fmt_BudgetsOver, string.Join(", ", _data!.UeberschritteneBudgets))
                : localization.GetString(ResourceKeys.Review_BudgetsAllKept);
        }
    }

    public bool HasGoals => Sparziele.Count > 0;

    public string PreviousMonthText => localization.GetString(ResourceKeys.Review_Fmt_Btn_ViewMonth,
        _month.AddMonths(-1).ToString("MMMM", Culture));

    public string NextMonthText => localization.GetString(ResourceKeys.Review_Fmt_Btn_ViewMonth,
        _month.AddMonths(1).ToString("MMMM", Culture));

    public string ShareTitle => localization.GetString(ResourceKeys.Review_Fmt_ShareTitle, MonthTitle);

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue(NavigationQueryKeys.Month, out var value) && value is DateTime month)
            _month = FirstOfMonth(month);
    }

    [RelayCommand]
    private async Task Load()
    {
        IsLoading = true;
        try
        {
            _data = await loadMonthReviewUseCase.ExecuteAsync(_month, clock.Today);
            HasData = _data.HasData;
            Kategorien = _data.Kategorien.Select(ToItem).ToList();
            Sparziele = _data.Sparziele.Select(ToItem).ToList();
            await LoadHighlightsAsync();
        }
        catch (Exception ex)
        {
            logger?.LogError(ex, "MonthReviewViewModel: loading {Month} failed", _month);
            _data = null;
            HasData = false;
            Kategorien = [];
            Sparziele = [];
            _highlights = null;
            _highlightsFailed = false;
            Highlights = [];
        }
        finally
        {
            IsLoading = false;
            RaiseAll();
        }
    }

    private async Task LoadHighlightsAsync()
    {
        _highlights = null;
        _highlightsFailed = false;
        Highlights = [];
        if (!HasData || loadMonthHighlightsUseCase is null || IsHighlightsLocked)
            return;

        var month = _month;
        try
        {
            var highlights = await loadMonthHighlightsUseCase.ExecuteAsync(month);
            if (month != _month)
                return; // the user switched months meanwhile; that load fills the card
            _highlights = highlights;
            Highlights = ToItems(highlights);
        }
        catch (Exception ex)
        {
            // The Free part of the review stays usable; the card is hidden instead of showing up empty.
            logger?.LogError(ex, "MonthReviewViewModel: loading highlights for {Month} failed", month);
            if (month == _month)
                _highlightsFailed = true;
        }
    }

    [RelayCommand]
    private Task OpenProOverview() =>
        proOverview?.ShowAsync(new ProOverviewRequest(
            ProOverviewSource.Gate, localization.GetString(ResourceKeys.Pro_ReasonReviewHighlights)))
        ?? Task.CompletedTask;

    [RelayCommand]
    private Task PreviousMonth()
    {
        _month = _month.AddMonths(-1);
        return Load();
    }

    [RelayCommand]
    private Task NextMonth()
    {
        if (!CanGoNext)
            return Task.CompletedTask;
        _month = _month.AddMonths(1);
        return Load();
    }

    public void RefreshLocalizedStrings()
    {
        if (_data is not null)
        {
            Kategorien = _data.Kategorien.Select(ToItem).ToList();
            Sparziele = _data.Sparziele.Select(ToItem).ToList();
        }
        if (_highlights is not null)
            Highlights = ToItems(_highlights);
        RaiseAll();
    }

    private List<MonthHighlightItem> ToItems(MonthHighlights highlights)
    {
        var items = new List<MonthHighlightItem>();
        if (highlights.LargestExpense is { } largest)
        {
            items.Add(new MonthHighlightItem(
                "💸",
                localization.GetString(ResourceKeys.Review_HighlightLargest),
                largest.Title.Length > 0 ? largest.Title : CategoryName(largest.CategoryName),
                largest.Amount.ToString("C", Money),
                $"{CategoryName(largest.CategoryName)} · {largest.Date.ToString("M", Culture)}"));
        }

        foreach (var price in highlights.PriceIncreases)
        {
            items.Add(new MonthHighlightItem(
                "📈",
                localization.GetString(ResourceKeys.Review_HighlightPrice),
                price.Title,
                $"{price.OldAmount.ToString("C", Money)} → {price.NewAmount.ToString("C", Money)}",
                localization.GetString(ResourceKeys.Review_Fmt_PriceDetail,
                    price.Since.ToString("M", Culture), price.YearlyExtra.ToString("C", Money))));
        }

        foreach (var spike in highlights.CategorySpikes)
        {
            items.Add(new MonthHighlightItem(
                "⚠️",
                localization.GetString(ResourceKeys.Review_HighlightSpike),
                $"{spike.CategoryIcon} {CategoryName(spike.CategoryName)}".Trim(),
                spike.Amount.ToString("C", Money),
                localization.GetString(ResourceKeys.Review_Fmt_SpikeDetail, spike.Extra.ToString("C", Money))));
        }

        return items;
    }

    private string CategoryName(string name)
        => string.IsNullOrEmpty(name) ? localization.GetString(ResourceKeys.Btn_UnkategorisiertFilterZero) : name;

    private MonthReviewCategoryItem ToItem(MonthReviewCategory category)
    {
        var change = category.AenderungProzent is { } value
            ? Math.Round(value, MidpointRounding.AwayFromZero)
            : (decimal?)null;
        var changeText = change switch
        {
            null => localization.GetString(ResourceKeys.Review_CategoryNew),
            > 0 => $"+{change.Value.ToString("0", Culture)} %",
            < 0 => $"−{Math.Abs(change.Value).ToString("0", Culture)} %",
            _ => "±0 %"
        };
        return new MonthReviewCategoryItem(
            category.Name,
            category.Icon,
            category.Color,
            category.Betrag.ToString("C", Money),
            changeText,
            change > 0,
            change < 0,
            category.Anteil);
    }

    private MonthReviewGoalItem ToItem(MonthReviewGoal goal) => new(
        goal.Titel,
        goal.Icon,
        goal.BeitragImMonat > 0 ? "+" + goal.BeitragImMonat.ToString("C", Money) : string.Empty,
        goal.Erreicht
            ? localization.GetString(ResourceKeys.Review_GoalReached)
            : localization.GetString(ResourceKeys.Review_Fmt_GoalProgress,
                Math.Floor(goal.FortschrittProzent).ToString("0", Culture)),
        (double)(goal.FortschrittProzent / 100));

    private void RaiseAll()
    {
        foreach (var name in new[]
                 {
                     nameof(Month), nameof(MonthTitle), nameof(IsMonthInProgress), nameof(CanGoNext),
                     nameof(Gespart), nameof(SavedPositive), nameof(SavedLabel), nameof(SavedAmountText),
                     nameof(SavingsRateText), nameof(IncomeExpensesText), nameof(ComparisonText),
                     nameof(HasBudgets), nameof(BudgetsOverspent), nameof(BudgetsValue), nameof(BudgetsDetail),
                     nameof(HasGoals), nameof(PreviousMonthText), nameof(NextMonthText), nameof(ShareTitle),
                     nameof(ShowHighlights), nameof(IsHighlightsLocked), nameof(HasNoHighlights)
                 })
            OnPropertyChanged(name);
    }

    private static DateTime FirstOfMonth(DateTime value) => new(value.Year, value.Month, 1);
}

public sealed record MonthReviewCategoryItem(
    string Name,
    string Icon,
    string? Color,
    string AmountText,
    string ChangeText,
    bool IsIncrease,
    bool IsDecrease,
    double Share);

public sealed record MonthReviewGoalItem(
    string Titel,
    string Icon,
    string ContributionText,
    string ProgressText,
    double Progress)
{
    /// <summary>False when nothing was saved towards the goal in this month: the amount is hidden instead of showing 0.</summary>
    public bool HasContribution => !string.IsNullOrEmpty(ContributionText);
}

/// <summary>One row of the "Aufgefallen" card (Pro).</summary>
public sealed record MonthHighlightItem(string Icon, string Label, string Title, string Value, string Detail)
{
    /// <summary>The whole row as one sentence for screen readers.</summary>
    public string Description => $"{Label}: {Title}, {Value}. {Detail}";
}
