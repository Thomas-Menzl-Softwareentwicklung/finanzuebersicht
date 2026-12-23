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

        ProOverviewViewModel? viewModel = null;
        EventHandler? onCloseRequested = null;
        IDisposable? dismissRegistration = null;
        try
        {
            var page = services.GetRequiredService<ProOverviewPage>();
            viewModel = page.ViewModel;
            viewModel.Configure(request);
            var closed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

            async Task DismissAsync()
            {
                if (navigation.ModalStack.Count > 0 && navigation.ModalStack[^1] == page)
                    await navigation.PopModalAsync(animated: true);
            }

            onCloseRequested = async (_, _) => await DismissAsync();
            viewModel.CloseRequested += onCloseRequested;
            page.Disappearing += (_, _) =>
            {
                // Still in ModalStack = covered by another modal, not closed (pop removes it first).
                if (!navigation.ModalStack.Contains(page))
                    closed.TrySetResult();
            };

#if IOS || MACCATALYST
            CreateFormSheetPresentation.PreferPageSheet(page);
            CreateFormSheetPresentation.AttachFittingDetents(page, page.MeasureRoot);
#elif WINDOWS
            page.MeasureRoot.MaximumWidthRequest = CreateFormModalService.WindowsFormWidth;
#endif
            if (DesktopChrome.IsDesktop)
                dismissRegistration = DesktopMenuBridge.DismissHandlers.Push(DismissAsync);

            await MainThread.InvokeOnMainThreadAsync(() => navigation.PushModalAsync(page, animated: true));
            await closed.Task;
        }
        finally
        {
            if (viewModel is not null && onCloseRequested is not null)
                viewModel.CloseRequested -= onCloseRequested;
            dismissRegistration?.Dispose();
            Volatile.Write(ref _isShowing, 0);
        }
    }
}
