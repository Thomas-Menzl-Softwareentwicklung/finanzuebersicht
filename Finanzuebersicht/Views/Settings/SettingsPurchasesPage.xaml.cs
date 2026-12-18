using Finanzuebersicht.ViewModels;

namespace Finanzuebersicht.Views;

public partial class SettingsPurchasesPage : ContentPage
{
    public SettingsPurchasesPage(LicenseViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = viewModel;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (BindingContext is LicenseViewModel vm)
        {
            await vm.InitializeAsync();
        }
    }
}
