using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Finanzuebersicht.Core.Licensing;
using Finanzuebersicht.Presentation.Services;
using Finanzuebersicht.Presentation.Services.Notifications;
using Finanzuebersicht.Resources.Strings;

namespace Finanzuebersicht.ViewModels;

/// <summary>Settings › Notifications: monthly review (1.28), due standing orders and cancellation deadlines (1.29, Pro).</summary>
public partial class NotificationSettingsViewModel(
    MonthReviewNotificationScheduler monthReview,
    ILocalNotificationService notifications,
    ILocalizationService localization,
    RecurringNotificationScheduler? recurringNotifications = null,
    IProOverviewService? proOverview = null) : ObservableObject, ILocalizableViewModel
{
    private bool _loaded;
    private bool _suppressApply;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SummaryText))]
    private bool isMonthReviewEnabled;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SummaryText))]
    private bool isRecurringDueEnabled;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SummaryText))]
    private bool isContractsEnabled;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowContractsProHint))]
    [NotifyPropertyChangedFor(nameof(ShowContractsSwitch))]
    [NotifyPropertyChangedFor(nameof(SummaryText))]
    private bool hasContractsAccess;

    [ObservableProperty]
    private bool showPermissionHint;

    [ObservableProperty]
    private bool isBusy;

    /// <summary>The 1.29 standing-order rows (absent when the scheduler is not registered).</summary>
    public bool ShowRecurringOptions => recurringNotifications is not null;

    public bool ShowContractsSwitch => ShowRecurringOptions && HasContractsAccess;

    public bool ShowContractsProHint => ShowRecurringOptions && !HasContractsAccess;

    /// <summary>Value for the row on the Settings overview. Cancellation reminders count only with Pro.</summary>
    public string SummaryText => localization.GetString(
        IsMonthReviewEnabled || IsRecurringDueEnabled || (IsContractsEnabled && HasContractsAccess)
            ? ResourceKeys.Sync_RowOn
            : ResourceKeys.Sync_RowOff);

    partial void OnIsMonthReviewEnabledChanged(bool value)
    {
        if (CanApply())
            _ = ApplyCommand.ExecuteAsync(null);
    }

    partial void OnIsRecurringDueEnabledChanged(bool value)
    {
        if (CanApply())
            _ = ApplyRecurringDueCommand.ExecuteAsync(null);
    }

    partial void OnIsContractsEnabledChanged(bool value)
    {
        if (CanApply())
            _ = ApplyContractsCommand.ExecuteAsync(null);
    }

    [RelayCommand]
    private async Task Load()
    {
        Silently(() =>
        {
            IsMonthReviewEnabled = monthReview.IsEnabled;
            IsRecurringDueEnabled = recurringNotifications?.IsDueEnabled ?? false;
            IsContractsEnabled = recurringNotifications?.IsContractsEnabled ?? false;
            HasContractsAccess = recurringNotifications?.HasContractsAccess ?? false;
        });
        var anyOn = IsMonthReviewEnabled || IsRecurringDueEnabled || (IsContractsEnabled && HasContractsAccess);
        ShowPermissionHint = anyOn
            && await notifications.GetPermissionAsync() == LocalNotificationPermission.Denied;
        _loaded = true;
    }

    [RelayCommand]
    private async Task Apply()
    {
        await RunAsync(async () =>
        {
            if (IsMonthReviewEnabled)
            {
                var enabled = await monthReview.EnableAsync();
                ShowPermissionHint = !enabled;
                Silently(() => IsMonthReviewEnabled = enabled);
            }
            else
            {
                await monthReview.DisableAsync();
                ShowPermissionHint = false;
            }
        });
    }

    [RelayCommand]
    private async Task ApplyRecurringDue()
    {
        if (recurringNotifications is null)
            return;
        await RunAsync(async () =>
        {
            var wanted = IsRecurringDueEnabled;
            var enabled = await recurringNotifications.SetDueEnabledAsync(wanted);
            ShowPermissionHint = wanted && !enabled;
            Silently(() => IsRecurringDueEnabled = enabled);
        });
    }

    [RelayCommand]
    private async Task ApplyContracts()
    {
        if (recurringNotifications is null)
            return;
        await RunAsync(async () =>
        {
            var wanted = IsContractsEnabled;
            var enabled = await recurringNotifications.SetContractsEnabledAsync(wanted);
            ShowPermissionHint = wanted && !enabled;
            Silently(() => IsContractsEnabled = enabled);
        });
    }

    [RelayCommand]
    private Task OpenSystemSettings() => notifications.OpenSystemSettingsAsync();

    [RelayCommand]
    private Task OpenProOverview()
        => proOverview?.ShowAsync(ProOverviewRequest.ForFeature(AppFeature.Contracts, localization)) ?? Task.CompletedTask;

    public void RefreshLocalizedStrings() => OnPropertyChanged(nameof(SummaryText));

    private bool CanApply() => _loaded && !_suppressApply && !IsBusy;

    private async Task RunAsync(Func<Task> action)
    {
        IsBusy = true;
        try
        {
            await action();
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void Silently(Action change)
    {
        _suppressApply = true;
        try
        {
            change();
        }
        finally
        {
            _suppressApply = false;
        }
    }
}
