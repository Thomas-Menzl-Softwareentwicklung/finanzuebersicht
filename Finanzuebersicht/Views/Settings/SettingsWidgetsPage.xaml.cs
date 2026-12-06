#if IOS
using ObjCRuntime;
using UIKit;
#endif
using Finanzuebersicht.ViewModels;

namespace Finanzuebersicht.Views;

public partial class SettingsWidgetsPage : ContentPage
{
    public SettingsWidgetsPage(QuickExpenseWidgetPresetsViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = viewModel;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (BindingContext is QuickExpenseWidgetPresetsViewModel vm)
        {
            await vm.LoadAsync();
        }
    }

    /// <summary>
    /// Resign first responder so Entry TwoWay bindings flush before Save snapshots slot values.
    /// </summary>
    private async void OnWidgetPresetsSaveClicked(object? sender, EventArgs e)
    {
        if (BindingContext is not QuickExpenseWidgetPresetsViewModel vm)
            return;

#if IOS
        UIApplication.SharedApplication.SendAction(
            new Selector("resignFirstResponder"),
            null,
            null,
            null);
        await Task.Delay(50);
#endif

        if (vm.SaveCommand.CanExecute(null))
            await vm.SaveCommand.ExecuteAsync(null);
    }
}
