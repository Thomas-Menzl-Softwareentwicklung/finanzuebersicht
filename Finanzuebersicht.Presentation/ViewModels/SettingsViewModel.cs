using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Finanzuebersicht.Navigation;
using Finanzuebersicht.Presentation.Services;
using Finanzuebersicht.Presentation.Services.AppReview;
using Microsoft.Extensions.Logging;

namespace Finanzuebersicht.ViewModels;

public partial class SettingsViewModel(
    AppearanceViewModel appearance,
    StorageViewModel storage,
    BackupViewModel backup,
    AboutViewModel about,
    LicenseViewModel license,
    QuickExpenseWidgetPresetsViewModel widgetPresets,
    AppLockViewModel appLock,
    INavigationService navigationService,
    NotificationSettingsViewModel? notifications = null,
    AppReviewCoordinator? appReview = null,
    ILogger<SettingsViewModel>? logger = null) : ObservableObject
{
    public AppearanceViewModel Appearance { get; } = appearance;
    public StorageViewModel Storage { get; } = storage;
    public BackupViewModel Backup { get; } = backup;
    public AboutViewModel About { get; } = about;
    public LicenseViewModel License { get; } = license;
    public QuickExpenseWidgetPresetsViewModel WidgetPresets { get; } = widgetPresets;
    public AppLockViewModel AppLock { get; } = appLock;
    public NotificationSettingsViewModel? Notifications { get; } = notifications;

    /// <summary>App Store builds only.</summary>
    public bool CanRateApp => appReview?.IsAvailable == true;

    [RelayCommand]
    private async Task RateApp()
    {
        if (appReview is null)
            return;

        try
        {
            await appReview.OpenReviewPageAsync();
        }
        catch (Exception ex)
        {
            logger?.LogWarning(ex, "Opening the App Store review page failed");
        }
    }

    [RelayCommand]
    private Task ShowOnboardingAgain()
        => navigationService.GoToAsync(Routes.Onboarding);

    [RelayCommand]
    private Task OpenAppLock() => navigationService.GoToAsync(Routes.SettingsAppLock);

    [RelayCommand]
    private Task OpenData() => navigationService.GoToAsync(Routes.SettingsData);

    [RelayCommand]
    private Task OpenPurchases() => navigationService.GoToAsync(Routes.SettingsPurchases);

    [RelayCommand]
    private Task OpenWidgets() => navigationService.GoToAsync(Routes.SettingsWidgets);

    [RelayCommand]
    private Task OpenAbout() => navigationService.GoToAsync(Routes.SettingsAbout);

    [RelayCommand]
    private Task OpenNotifications() => navigationService.GoToAsync(Routes.SettingsNotifications);
}
