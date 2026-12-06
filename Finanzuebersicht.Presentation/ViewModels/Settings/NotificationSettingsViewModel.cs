using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Finanzuebersicht.Presentation.Services;
using Finanzuebersicht.Presentation.Services.Notifications;
using Finanzuebersicht.Resources.Strings;

namespace Finanzuebersicht.ViewModels;

/// <summary>Settings › Notifications. 1.28: the monthly review; 1.29 adds more switches here.</summary>
public partial class NotificationSettingsViewModel(
    MonthReviewNotificationScheduler monthReview,
    ILocalNotificationService notifications,
    ILocalizationService localization) : ObservableObject, ILocalizableViewModel
{
    private bool _loaded;
    private bool _suppressApply;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SummaryText))]
    private bool isMonthReviewEnabled;

    [ObservableProperty]
    private bool showPermissionHint;

    [ObservableProperty]
    private bool isBusy;

    /// <summary>Value for the row on the Settings overview.</summary>
    public string SummaryText => localization.GetString(IsMonthReviewEnabled ? ResourceKeys.Sync_RowOn : ResourceKeys.Sync_RowOff);

    partial void OnIsMonthReviewEnabledChanged(bool value)
    {
        if (!_loaded || _suppressApply || IsBusy)
            return;
        _ = ApplyCommand.ExecuteAsync(null);
    }

    [RelayCommand]
    private async Task Load()
    {
        SetSilently(monthReview.IsEnabled);
        ShowPermissionHint = monthReview.IsEnabled
            && await notifications.GetPermissionAsync() == LocalNotificationPermission.Denied;
        _loaded = true;
    }

    [RelayCommand]
    private async Task Apply()
    {
        IsBusy = true;
        try
        {
            if (IsMonthReviewEnabled)
            {
                var enabled = await monthReview.EnableAsync();
                ShowPermissionHint = !enabled;
                SetSilently(enabled);
            }
            else
            {
                await monthReview.DisableAsync();
                ShowPermissionHint = false;
            }
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private Task OpenSystemSettings() => notifications.OpenSystemSettingsAsync();

    public void RefreshLocalizedStrings() => OnPropertyChanged(nameof(SummaryText));

    private void SetSilently(bool enabled)
    {
        _suppressApply = true;
        try
        {
            IsMonthReviewEnabled = enabled;
        }
        finally
        {
            _suppressApply = false;
        }
    }
}
