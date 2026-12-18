using Finanzuebersicht.Helpers;
using Finanzuebersicht.Presentation.Services;
using Finanzuebersicht.ViewModels;
using Microsoft.Extensions.DependencyInjection;

namespace Finanzuebersicht.Views;

public partial class SettingsPage : ContentPage
{
    private IAppEvents? _appEvents;

    public SettingsPage(SettingsViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = viewModel;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        _appEvents ??= Handler?.MauiContext?.Services.GetService<IAppEvents>()
            ?? Microsoft.Maui.Controls.Application.Current?.Handler?.MauiContext?.Services.GetService<IAppEvents>();
        if (_appEvents is not null)
            _appEvents.LanguageChanged += OnLanguageChanged;
        // Clear stale tab Aktionen (Settings has none); Shell.Navigated may not always cover this path.
        DesktopChrome.PublishPageActions(this);
        if (BindingContext is SettingsViewModel vm)
        {
            // Subpages own separate view model instances: re-read their summaries on return.
            vm.AppLock.RefreshLocalizedStrings();
            vm.Backup.RefreshLastBackupInfo();
            await vm.AppLock.LoadCommand.ExecuteAsync(null);
            if (vm.Notifications is not null)
                await vm.Notifications.LoadCommand.ExecuteAsync(null);
            await vm.License.InitializeAsync();
            await vm.WidgetPresets.LoadAsync();
        }
    }

    protected override void OnDisappearing()
    {
        if (_appEvents is not null)
            _appEvents.LanguageChanged -= OnLanguageChanged;
        base.OnDisappearing();
    }

    private void OnLanguageChanged()
    {
        if (BindingContext is not SettingsViewModel vm)
            return;
        vm.Appearance.RefreshLabels();
        vm.AppLock.RefreshLocalizedStrings();
        vm.Notifications?.RefreshLocalizedStrings();
        vm.Backup.RefreshLastBackupInfo();
        vm.License.RefreshLocalizedStrings();
    }
}
