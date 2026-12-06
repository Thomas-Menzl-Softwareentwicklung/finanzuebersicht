using Finanzuebersicht.ViewModels;

namespace Finanzuebersicht.Views;

public partial class SettingsAppLockPage : ContentPage
{
    public SettingsAppLockPage(AppLockViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = viewModel;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (BindingContext is AppLockViewModel vm)
        {
            vm.RefreshLocalizedStrings();
            await vm.LoadCommand.ExecuteAsync(null);
        }
    }
}
