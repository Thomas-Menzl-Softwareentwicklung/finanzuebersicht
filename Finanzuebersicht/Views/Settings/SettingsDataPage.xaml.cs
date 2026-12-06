using Finanzuebersicht.ViewModels;

namespace Finanzuebersicht.Views;

public partial class SettingsDataPage : ContentPage
{
    public SettingsDataPage(SettingsDataViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = viewModel;
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        if (BindingContext is SettingsDataViewModel vm)
        {
            vm.Backup.RefreshLastBackupInfo();
        }
    }
}
