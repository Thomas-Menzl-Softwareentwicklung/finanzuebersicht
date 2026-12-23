using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Finanzuebersicht.Application.UseCases.RecurringTransactions;
using Finanzuebersicht.Core.Licensing;
using Finanzuebersicht.Models;
using Finanzuebersicht.Navigation;
using Finanzuebersicht.Presentation;
using Finanzuebersicht.Presentation.Services;
using Finanzuebersicht.Presentation.Services.Notifications;
using Finanzuebersicht.Resources.Strings;
using Microsoft.Extensions.Logging;

namespace Finanzuebersicht.ViewModels;

/// <summary>One part of the category bar and its legend entry.</summary>
public sealed record FixedCostSegment(string Name, string Color, decimal MonthlyAmount, decimal Share, string LegendText);

/// <summary>One row of the fixed cost list.</summary>
public sealed record FixedCostRow(
    RecurringTransaction Recurring,
    string Title,
    string Subtitle,
    string MonthlyAmountText,
    string Initial,
    string Color,
    string? ContractText = null,
    bool IsContractDueSoon = false,
    string? PriceIncreaseText = null)
{
    public bool HasContractText => !string.IsNullOrEmpty(ContractText);

    /// <summary>Pro: „+2,00 €“ under the amount after a recent price rise.</summary>
    public bool HasPriceIncrease => !string.IsNullOrEmpty(PriceIncreaseText);
}

/// <summary>One hint card in the fixed cost view (Pro, 1.29).</summary>
public sealed record FixedCostHintCard(
    Finanzuebersicht.Core.Services.FixedCostHintKind Kind,
    RecurringTransaction Recurring,
    string Title,
    string Detail)
{
    public bool IsPriceIncrease => Kind == Finanzuebersicht.Core.Services.FixedCostHintKind.PriceIncrease;
    public bool IsCancellationDeadline => Kind == Finanzuebersicht.Core.Services.FixedCostHintKind.CancellationDeadline;
    public bool IsYearlyPayment => Kind == Finanzuebersicht.Core.Services.FixedCostHintKind.YearlyPayment;
}

/// <summary>
/// „Planung“ → Fixkosten: totals per month and year, split by category and list, all from the existing
/// standing orders (Free). Pro shows hint cards (price rise, cancellation deadline, yearly payment);
/// Free sees a blurred preview of them that opens the Pro overview.
/// </summary>
public partial class FixedCostsViewModel(
    LoadFixedCostsUseCase loadFixedCostsUseCase,
    ILocalizationService localizationService,
    IDialogService dialogService,
    INavigationService navigationService,
    ILicenseService? licenseService = null,
    IProOverviewService? proOverview = null,
    IDisplayCurrencyService? displayCurrency = null,
    ILogger<FixedCostsViewModel>? logger = null,
    Finanzuebersicht.Core.Services.IClock? clock = null,
    ILocalNotificationService? notifications = null) : ObservableObject, IAutoLoadViewModel, ICurrencyRefreshViewModel
{
    /// <summary>Bar and legend show this many categories; with more, the rest becomes „Sonstiges“.</summary>
    internal const int MaxSegments = 4;

    private const string OtherColor = "#8E8E93";

    /// <summary>A last cancellation day at most this many days away is highlighted.</summary>
    internal const int ContractDueSoonDays = 30;

    private readonly Finanzuebersicht.Core.Services.IClock _clock = clock ?? Finanzuebersicht.Core.Services.SystemClock.Instance;

    private readonly ILocalizationService _loc = localizationService;
    private readonly ILicenseService _license = licenseService ?? UnrestrictedLicenseService.Instance;
    private FixedCostsOverview? _overview;

    public System.Windows.Input.ICommand AutoLoadCommand => LoadCommand;

    [ObservableProperty]
    private bool isLoading;

    [ObservableProperty]
    private string monthlyTotalText = string.Empty;

    [ObservableProperty]
    private string yearlyTotalText = string.Empty;

    [ObservableProperty]
    private ObservableCollection<FixedCostSegment> segments = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasItems))]
    private ObservableCollection<FixedCostRow> items = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNotCounted))]
    private string? notCountedText;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasFreeLimit))]
    private string? freeLimitText;

    /// <summary>Free tier: card for Pro; a tap opens the Pro overview.</summary>
    [ObservableProperty]
    private bool isProHintsLocked;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasHintCards))]
    private ObservableCollection<FixedCostHintCard> hintCards = [];

    /// <summary>Pro with at least one hint.</summary>
    public bool HasHintCards => HintCards.Count > 0;

    public bool HasItems => Items.Count > 0;

    public bool HasNotCounted => !string.IsNullOrEmpty(NotCountedText);

    public bool HasFreeLimit => !string.IsNullOrEmpty(FreeLimitText);

    private CultureInfo Culture => displayCurrency?.FormatCulture ?? CurrencyCulture.Instance;

    [RelayCommand]
    private async Task Load()
    {
        CurrencyRefreshRegistry.Register(this);
        if (IsLoading) return;
        IsLoading = true;
        try
        {
            _overview = await loadFixedCostsUseCase.ExecuteAsync();
            Apply(_overview);
        }
        catch (Exception ex)
        {
            logger?.LogError(ex, "FixedCostsViewModel load failed");
            await dialogService.ShowAlertAsync(
                _loc.GetString(ResourceKeys.Err_Titel),
                _loc.GetString(ResourceKeys.Err_LadenFehlgeschlagen, ex.Message),
                _loc.GetString(ResourceKeys.Btn_OK));
        }
        finally
        {
            IsLoading = false;
        }
    }

    [RelayCommand]
    private Task ShowProOverview() =>
        ProGate.ShowAsync(
            proOverview,
            dialogService,
            _loc,
            new ProOverviewRequest(ProOverviewSource.Gate));

    [RelayCommand]
    private Task OpenItem(FixedCostRow? row)
    {
        if (row is null) return Task.CompletedTask;
        return navigationService.GoToAsync(
            Routes.RecurringTransactionDetail,
            new Dictionary<string, object> { [NavigationQueryKeys.RecurringTransaction] = row.Recurring });
    }

    [RelayCommand]
    private Task OpenHint(FixedCostHintCard? card)
    {
        if (card is null) return Task.CompletedTask;
        return navigationService.GoToAsync(
            Routes.RecurringTransactionDetail,
            new Dictionary<string, object> { [NavigationQueryKeys.RecurringTransaction] = card.Recurring });
    }

    public void RefreshCurrencyDisplay()
    {
        if (_overview is not null)
            Apply(_overview);
    }

    private void Apply(FixedCostsOverview overview)
    {
        var culture = Culture;
        MonthlyTotalText = overview.MonthlyTotal.ToString("C", culture);
        YearlyTotalText = overview.YearlyTotal.ToString("C", culture);
        Segments = new ObservableCollection<FixedCostSegment>(BuildSegments(overview.Categories, culture));
        Items = new ObservableCollection<FixedCostRow>(overview.Items.Select(item => BuildRow(item, culture)));
        NotCountedText = overview.NotCountedCount > 0
            ? _loc.GetString(ResourceKeys.Lbl_FixkostenNichtMitgerechnet, overview.NotCountedCount)
            : null;
        IsProHintsLocked = !_license.HasPro;
        HintCards = _license.HasPro
            ? new ObservableCollection<FixedCostHintCard>(overview.Hints.Select(h => BuildHintCard(h, culture)))
            : [];
        FreeLimitText = _license.HasPro
            ? null
            : _loc.GetString(ResourceKeys.Lbl_FixkostenFreeLimit, overview.StandingOrderCount, FreeTierLimits.MaxRecurringTransactions);
    }

    private List<FixedCostSegment> BuildSegments(IReadOnlyList<FixedCostCategoryShare> categories, CultureInfo culture)
    {
        var shown = categories.Count > MaxSegments ? categories.Take(MaxSegments - 1).ToList() : [.. categories];
        var segments = shown
            .Select(c => Segment(c.CategoryName ?? _loc.GetString(ResourceKeys.Lbl_OhneKategorie),
                c.CategoryColor ?? OtherColor, c.MonthlyAmount, c.Share, culture))
            .ToList();

        if (categories.Count > MaxSegments)
        {
            var rest = categories.Skip(MaxSegments - 1).Sum(c => c.MonthlyAmount);
            var share = Math.Max(0m, 1m - shown.Sum(c => c.Share));
            segments.Add(Segment(_loc.GetString(ResourceKeys.Lbl_FixkostenSonstige), OtherColor, rest, share, culture));
        }

        return segments;
    }

    private static FixedCostSegment Segment(string name, string color, decimal monthly, decimal share, CultureInfo culture)
        => new(name, color, monthly, share, $"{name} {monthly.ToString("C0", culture)}");

    private FixedCostRow BuildRow(FixedCostItem item, CultureInfo culture)
    {
        var recurring = item.Recurring;
        var factor = Math.Max(1, recurring.IntervalFactor);
        var intervalText = factor > 1
            ? _loc.GetString(EveryNKey(recurring.Interval), factor)
            : _loc.GetString(EnumResourceKeys.GetRecurrenceInterval(recurring.Interval));

        var subtitle = recurring.Interval == RecurrenceInterval.Monthly && factor == 1
            ? intervalText
            : _loc.GetString(ResourceKeys.Lbl_FixkostenAufMonatGerechnet, intervalText, item.AmountPerOccurrence.ToString("C", culture));
        if (item.IsVariableAmount)
            subtitle = $"{subtitle} · {_loc.GetString(ResourceKeys.Lbl_FixkostenVariabel)}";

        var title = recurring.Titel;
        var initial = string.IsNullOrWhiteSpace(title) ? "·" : title.Trim()[..1].ToUpper(CultureInfo.CurrentCulture);
        var (contractText, dueSoon) = BuildContractInfo(recurring);
        return new FixedCostRow(
            recurring,
            title,
            subtitle,
            item.MonthlyAmount.ToString("C", culture),
            initial,
            item.CategoryColor ?? OtherColor,
            contractText,
            dueSoon,
            _license.HasPro && item.RecentIncrease is { } increase
                ? "+" + (increase.NewAmount - increase.OldAmount).ToString("C", culture)
                : null);
    }

    private FixedCostHintCard BuildHintCard(Finanzuebersicht.Core.Services.FixedCostHint hint, CultureInfo culture)
    {
        var title = hint.Recurring.Titel;
        var dateCulture = CultureInfo.CurrentCulture;
        switch (hint.Kind)
        {
            case Finanzuebersicht.Core.Services.FixedCostHintKind.CancellationDeadline:
                var detail = _loc.GetString(ResourceKeys.Lbl_HinweisAusVertrag);
                if (hint.ReminderDate is { } reminder && notifications?.IsAvailable != false)
                    detail += _loc.GetString(ResourceKeys.Lbl_HinweisErinnerungAm, reminder.ToString("d", dateCulture));
                return new FixedCostHintCard(hint.Kind, hint.Recurring,
                    _loc.GetString(ResourceKeys.Lbl_HinweisKuendbar, title, hint.Date.ToString("d", dateCulture)), detail);

            case Finanzuebersicht.Core.Services.FixedCostHintKind.YearlyPayment:
                var yearlyTitle = hint.DaysUntil switch
                {
                    0 => _loc.GetString(ResourceKeys.Lbl_HinweisJahreszahlungHeute, title),
                    1 => _loc.GetString(ResourceKeys.Lbl_HinweisJahreszahlungMorgen, title),
                    _ => _loc.GetString(ResourceKeys.Lbl_HinweisJahreszahlung, title, hint.DaysUntil)
                };
                return new FixedCostHintCard(hint.Kind, hint.Recurring, yearlyTitle,
                    _loc.GetString(ResourceKeys.Lbl_HinweisJahreszahlungDetail,
                        hint.Amount.ToString("C", culture), hint.Date.ToString("d", dateCulture)));

            default:
                var inc = hint.Increase!;
                return new FixedCostHintCard(hint.Kind, hint.Recurring,
                    _loc.GetString(ResourceKeys.Lbl_HinweisTeurer, title),
                    _loc.GetString(ResourceKeys.Lbl_HinweisTeurerDetail,
                        inc.OldAmount.ToString("C", culture),
                        inc.NewAmount.ToString("C", culture),
                        inc.Since.ToString("MMMM", dateCulture),
                        Math.Round(inc.YearlyExtra, 0, MidpointRounding.AwayFromZero).ToString("C0", culture)));
        }
    }

    /// <summary>„kündbar bis …“ / „jederzeit kündbar“; shown whenever contract details exist (also in Free), until the contract is cancelled.</summary>
    private (string? Text, bool DueSoon) BuildContractInfo(RecurringTransaction recurring)
    {
        var today = _clock.Today.Date;
        if (recurring.Contract is not { } contract
            || ContractDeadlineCalculator.TryCalculate(contract, today) is not { } deadline
            || ContractDeadlineCalculator.IsAlreadyCancelled(recurring, deadline))
            return (null, false);

        if (deadline.LastCancellationDay is not { } last)
            return (_loc.GetString(ResourceKeys.Lbl_FixkostenJederzeitKuendbar), false);

        var text = _loc.GetString(ResourceKeys.Lbl_FixkostenKuendbarBis, last.ToString("d", CultureInfo.CurrentCulture));
        return (text, (last - today).TotalDays <= ContractDueSoonDays);
    }

    private static string EveryNKey(RecurrenceInterval interval) => interval switch
    {
        RecurrenceInterval.Daily => ResourceKeys.Lbl_FixkostenAlleTage,
        RecurrenceInterval.Weekly => ResourceKeys.Lbl_FixkostenAlleWochen,
        RecurrenceInterval.Quarterly => ResourceKeys.Lbl_FixkostenAlleQuartale,
        RecurrenceInterval.Yearly => ResourceKeys.Lbl_FixkostenAlleJahre,
        _ => ResourceKeys.Lbl_FixkostenAlleMonate
    };
}
