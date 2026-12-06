using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Finanzuebersicht.Navigation;
using Finanzuebersicht.Presentation.Services;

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
    NotificationSettingsViewModel? notifications = null) : ObservableObject
{
    public AppearanceViewModel Appearance { get; } = appearance;
    public StorageViewModel Storage { get; } = storage;
    public BackupViewModel Backup { get; } = backup;
    public AboutViewModel About { get; } = about;
    public LicenseViewModel License { get; } = license;
    public QuickExpenseWidgetPresetsViewModel WidgetPresets { get; } = widgetPresets;
    public AppLockViewModel AppLock { get; } = appLock;
    public NotificationSettingsViewModel? Notifications { get; } = notifications;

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
