using Finanzuebersicht.Helpers;
using Finanzuebersicht.Presentation.Services;
using Finanzuebersicht.ViewModels;
using Finanzuebersicht.Views;
using Microsoft.Extensions.DependencyInjection;

namespace Finanzuebersicht.Services;

/// <summary>
/// Presents <see cref="ProOverviewPage"/> as an iOS page sheet or a Mac Catalyst form dialog,
/// like the create forms (#353). Only one sheet at a time.
/// </summary>
public sealed class ProOverviewSheetService(IServiceProvider services) : IProOverviewService
{
    private int _isShowing;

    public async Task ShowAsync(ProOverviewRequest request)
    {
        var navigation = Shell.Current?.Navigation;
        if (navigation is null || Interlocked.Exchange(ref _isShowing, 1) == 1)
            return;

        var page = services.GetRequiredService<ProOverviewPage>();
        var viewModel = page.ViewModel;
        viewModel.Configure(request);
        var closed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        async Task DismissAsync()
        {
            if (navigation.ModalStack.Count > 0 && navigation.ModalStack[^1] == page)
                await navigation.PopModalAsync(animated: true);
        }

        async void OnCloseRequested(object? sender, EventArgs e) => await DismissAsync();

        viewModel.CloseRequested += OnCloseRequested;
        page.Disappearing += (_, _) => closed.TrySetResult();

#if IOS || MACCATALYST
        CreateFormSheetPresentation.PreferPageSheet(page);
        CreateFormSheetPresentation.AttachFittingDetents(page, page.MeasureRoot);
#endif
        if (DesktopChrome.IsDesktop)
            DesktopMenuBridge.DismissModalAsync = DismissAsync;

        try
        {
            await MainThread.InvokeOnMainThreadAsync(() => navigation.PushModalAsync(page, animated: true));
            await closed.Task;
        }
        finally
        {
            viewModel.CloseRequested -= OnCloseRequested;
            if (DesktopChrome.IsDesktop)
                DesktopMenuBridge.DismissModalAsync = null;
            Volatile.Write(ref _isShowing, 0);
        }
    }
}
