using Finanzuebersicht.ViewModels;

namespace Finanzuebersicht.Views;

public partial class ProOverviewPage : ContentPage
{
    public ProOverviewPage(ProOverviewViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = viewModel;
    }

    public ProOverviewViewModel ViewModel => (ProOverviewViewModel)BindingContext;

    /// <summary>Root measured for the sheet height (iOS detent, Mac dialog size).</summary>
    public View MeasureRoot => SheetBody;

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await ViewModel.LoadCommand.ExecuteAsync(null);
    }
}
