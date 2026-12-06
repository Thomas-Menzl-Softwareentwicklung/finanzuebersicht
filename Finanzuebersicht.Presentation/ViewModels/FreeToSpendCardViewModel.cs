using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Finanzuebersicht.Application.UseCases.Dashboard;
using Finanzuebersicht.Core.Services;
using Finanzuebersicht.Navigation;
using Finanzuebersicht.Presentation.Services;
using Finanzuebersicht.Resources.Strings;
using Microsoft.Extensions.Logging;

namespace Finanzuebersicht.ViewModels;

/// <summary>
/// Dashboard card "Frei verfügbar" with the budget pace bar (Free feature).
/// Numbers come from <see cref="LoadFreeToSpendUseCase"/>; this class only formats them.
/// </summary>
public partial class FreeToSpendCardViewModel(
    LoadFreeToSpendUseCase loadFreeToSpendUseCase,
    ILocalizationService localizationService,
    INavigationService navigationService,
    ILogger<FreeToSpendCardViewModel>? logger = null) : ObservableObject
{
    private readonly LoadFreeToSpendUseCase _useCase = loadFreeToSpendUseCase;
    private readonly ILocalizationService _loc = localizationService;
    private readonly INavigationService _navigationService = navigationService;
    private readonly ILogger<FreeToSpendCardViewModel>? _logger = logger;
    private FreeToSpendResult? _result;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasContent))]
    private bool showCard;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasContent))]
    private bool showSetupHint;

    /// <summary>True when either the card or the setup hint is shown.</summary>
    public bool HasContent => ShowCard || ShowSetupHint;

    [ObservableProperty]
    private string amountText = string.Empty;

    [ObservableProperty]
    private bool isOverBudget;

    [ObservableProperty]
    private bool isPaceWarning;

    [ObservableProperty]
    private string detailText = string.Empty;

    [ObservableProperty]
    private string paceText = string.Empty;

    [ObservableProperty]
    private string scaleText = string.Empty;

    [ObservableProperty]
    private string breakdownText = string.Empty;

    /// <summary>Spent share of the variable budget for the bar, clamped to 0..1.</summary>
    [ObservableProperty]
    private double spentProgress;

    /// <summary>Position of the pace marker (elapsed share of the month), 0..1.</summary>
    [ObservableProperty]
    private double expectedProgress;

    [ObservableProperty]
    private string accessibilityDescription = string.Empty;

    /// <summary>Loads the numbers. <paramref name="show"/> is false outside the current month or in the year view.</summary>
    public async Task LoadAsync(bool show)
    {
        if (!show)
        {
            _result = null;
            ShowCard = false;
            ShowSetupHint = false;
            return;
        }

        try
        {
            _result = await _useCase.ExecuteAsync();
        }
        catch (Exception ex)
        {
            _logger?.LogError(ex, "FreeToSpendCardViewModel: LoadAsync failed");
            _result = null;
        }

        ShowCard = _result?.HasBudget == true;
        ShowSetupHint = _result is { HasBudget: false };
        RefreshTexts();
    }

    /// <summary>Re-formats the texts after a language or currency change.</summary>
    public void RefreshTexts()
    {
        var result = _result;
        if (result is not { HasBudget: true })
            return;

        IsOverBudget = result.Pace == FreeToSpendPace.OverBudget;
        IsPaceWarning = result.Pace == FreeToSpendPace.OverPlan;
        AmountText = Money(result.FreeToSpend);

        DetailText = IsOverBudget
            ? _loc.GetString(ResourceKeys.Fmt_FreiVerfuegbarUeberBudget, Money(Math.Abs(result.FreeToSpend)))
            : result.RemainingDays == 1
                ? _loc.GetString(ResourceKeys.Fmt_FreiVerfuegbarDetailLetzterTag, Money(result.DailyAllowance))
                : _loc.GetString(ResourceKeys.Fmt_FreiVerfuegbarDetail, result.RemainingDays, Money(result.DailyAllowance));

        PaceText = result.Pace switch
        {
            FreeToSpendPace.OverBudget => _loc.GetString(ResourceKeys.Lbl_TempoUeberBudget),
            FreeToSpendPace.OverPlan => _loc.GetString(ResourceKeys.Fmt_TempoUeberPlan, Money(result.PaceDifference)),
            FreeToSpendPace.UnderPlan => _loc.GetString(ResourceKeys.Fmt_TempoUnterPlan, Money(-result.PaceDifference)),
            _ => _loc.GetString(ResourceKeys.Lbl_TempoImPlan)
        };

        ScaleText = _loc.GetString(ResourceKeys.Fmt_TempoStrich, result.DayOfMonth, result.DaysInMonth);
        BreakdownText = _loc.GetString(
            ResourceKeys.Fmt_FreiVerfuegbarRechnung,
            Money(result.BudgetTotal),
            Money(result.FixedCosts),
            Money(result.VariableSpent));

        SpentProgress = Math.Clamp((double)result.SpentRatio, 0d, 1d);
        ExpectedProgress = Math.Clamp((double)result.ExpectedRatio, 0d, 1d);

        AccessibilityDescription = string.Join(". ",
            _loc.GetString(ResourceKeys.Lbl_FreiVerfuegbar) + " " + AmountText,
            DetailText,
            PaceText,
            BreakdownText);
    }

    [RelayCommand]
    private Task OpenBudgets() => _navigationService.GoToAsync(Routes.CategoriesTab);

    private static string Money(decimal amount) => amount.ToString("C", CurrencyCulture.Instance);
}
