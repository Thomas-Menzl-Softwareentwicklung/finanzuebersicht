using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Finanzuebersicht.Core.Services;
using Finanzuebersicht.Navigation;
using Finanzuebersicht.Presentation.Services;
using Finanzuebersicht.Resources.Strings;

namespace Finanzuebersicht.ViewModels;

/// <summary>
/// Dashboard entry to the monthly review: a link for the selected month and, in the first days of a
/// month, a dismissible hint that last month's review is ready.
/// </summary>
public partial class MonthReviewCardViewModel(
    ISettingsService settings,
    ILocalizationService localization,
    INavigationService navigation,
    ITransactionRepository transactions,
    IClock clock,
    CultureInfo? culture = null) : ObservableObject, ILocalizableViewModel
{
    /// <summary>The hint shows on days 1 to <see cref="HintDays"/> of a month.</summary>
    public const int HintDays = 7;

    private CultureInfo Culture => culture ?? CultureInfo.CurrentCulture;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(LinkText))]
    [NotifyPropertyChangedFor(nameof(ShowLink))]
    private DateTime month;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowLink))]
    [NotifyPropertyChangedFor(nameof(HintTitle))]
    private bool showHint;

    private DateTime PreviousMonth
    {
        get
        {
            var today = clock.Today;
            return new DateTime(today.Year, today.Month, 1).AddMonths(-1);
        }
    }

    public string HintTitle => localization.GetString(ResourceKeys.Review_Fmt_HintTitle, MonthName(PreviousMonth));

    public string LinkText => localization.GetString(ResourceKeys.Review_Fmt_DashboardLink, MonthName(Month));

    public bool ShowLink
    {
        get
        {
            var today = clock.Today;
            var selected = new DateTime(Month.Year, Month.Month, 1);
            if (Month == default || selected > new DateTime(today.Year, today.Month, 1))
                return false;
            return !(ShowHint && selected == PreviousMonth);
        }
    }

    public async Task RefreshAsync()
    {
        if (clock.Today.Day > HintDays || settings.Get(SettingsKeys.MonthReviewHintDismissedMonth) == Key(PreviousMonth))
        {
            ShowHint = false;
            return;
        }

        var start = PreviousMonth;
        var inMonth = await transactions.GetTransactionsAsync(start, start.AddMonths(1).AddTicks(-1));
        ShowHint = inMonth.Any(t => !t.IsTransfer);
    }

    [RelayCommand]
    private void DismissHint()
    {
        settings.Set(SettingsKeys.MonthReviewHintDismissedMonth, Key(PreviousMonth));
        ShowHint = false;
    }

    [RelayCommand]
    private Task OpenHintReview() => OpenAsync(PreviousMonth);

    [RelayCommand]
    private Task OpenReview() => OpenAsync(new DateTime(Month.Year, Month.Month, 1));

    public void RefreshLocalizedStrings()
    {
        OnPropertyChanged(nameof(HintTitle));
        OnPropertyChanged(nameof(LinkText));
    }

    private Task OpenAsync(DateTime target)
        => navigation.GoToAsync(Routes.MonthReview, new Dictionary<string, object>
        {
            [NavigationQueryKeys.Month] = target
        });

    private string MonthName(DateTime value)
        => value.ToString(value.Year == clock.Today.Year ? "MMMM" : "MMMM yyyy", Culture);

    private static string Key(DateTime value) => value.ToString("yyyy-MM", CultureInfo.InvariantCulture);
}
