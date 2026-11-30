using Finanzuebersicht.Navigation;
using Finanzuebersicht.ViewModels;

namespace Finanzuebersicht.Views;

public partial class TransactionDetailPage : BaseContentPage, IQueryAttributable
{
    private bool _leaveConfirmed;

    public TransactionDetailPage(TransactionDetailViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = viewModel;
    }

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (BindingContext is IApplyQueryAttributes vm)
            vm.ApplyQueryAttributes(query);
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        _leaveConfirmed = false;
        if (Shell.Current is { } shell)
            shell.Navigating += OnShellNavigating;
    }

    protected override void OnDisappearing()
    {
        if (Shell.Current is { } shell)
            shell.Navigating -= OnShellNavigating;
        base.OnDisappearing();
    }

    /// <summary>
    /// Back button, swipe back or another tab while the form has unsaved edits: hold the navigation,
    /// ask to save or discard, then continue to where the user wanted to go.
    /// </summary>
    private async void OnShellNavigating(object? sender, ShellNavigatingEventArgs e)
    {
        if (_leaveConfirmed
            || !e.CanCancel
            || e.Source is ShellNavigationSource.Push or ShellNavigationSource.Insert
            || BindingContext is not TransactionDetailViewModel { HasUnsavedChanges: true } vm)
            return;

        e.Cancel();
        try
        {
            if (!await vm.ConfirmLeaveAsync())
                return;

            _leaveConfirmed = true;
            if (e.Source == ShellNavigationSource.Pop)
                await Shell.Current.GoToAsync("..");
            else
                await Shell.Current.GoToAsync(e.Target);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"TransactionDetailPage: leave failed: {ex}");
        }
    }
}
