using Finanzuebersicht.ViewModels;

namespace Finanzuebersicht.Views;

public partial class SettingsNotificationsPage : ContentPage
{
    public SettingsNotificationsPage(NotificationSettingsViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = viewModel;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (BindingContext is NotificationSettingsViewModel vm)
        {
            vm.RefreshLocalizedStrings();
            await vm.LoadCommand.ExecuteAsync(null);
        }
    }
}
