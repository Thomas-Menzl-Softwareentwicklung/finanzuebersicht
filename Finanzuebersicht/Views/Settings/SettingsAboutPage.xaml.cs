using Finanzuebersicht.ViewModels;

namespace Finanzuebersicht.Views;

public partial class SettingsAboutPage : ContentPage
{
    public SettingsAboutPage(AboutViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = viewModel;
    }
}
