#if !WINDOWS
using CommunityToolkit.Maui.Alerts;
#endif
using Finanzuebersicht.Presentation.Services;
using Microsoft.Extensions.Logging;

namespace Finanzuebersicht.Services;

public class MauiFeedbackService(IMainThreadDispatcher dispatcher, ILogger<MauiFeedbackService> logger) : IFeedbackService
{
    private static readonly TimeSpan SnackbarDuration = TimeSpan.FromSeconds(5);

    /// <summary>
    /// Never throws: callers confirm finished work, and an exception here would be reported as a failed save.
    /// </summary>
    public Task ShowSnackbarAsync(string message, string? actionText = null, Func<Task>? onActionAsync = null)
        => dispatcher.InvokeAsync(async () =>
        {
            try
            {
                await ShowAsync(message, actionText, onActionAsync);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Confirmation could not be shown");
            }
        });

#if WINDOWS
    private Task ShowAsync(string message, string? actionText, Func<Task>? onActionAsync)
    {
        WinUI.WindowsSnackbar.Show(
            message,
            actionText,
            onActionAsync is null ? null : async () =>
            {
                try
                {
                    await onActionAsync();
                }
                catch (Exception ex)
                {
                    logger.LogError(ex, "Snackbar action failed");
                }
            },
            SnackbarDuration);
        return Task.CompletedTask;
    }
#else
    private static Task ShowAsync(string message, string? actionText, Func<Task>? onActionAsync)
    {
        var snackbar = string.IsNullOrWhiteSpace(actionText) || onActionAsync is null
            ? Snackbar.Make(message, duration: SnackbarDuration)
            : Snackbar.Make(message, async () => await onActionAsync(), actionText, duration: SnackbarDuration);
        return snackbar.Show();
    }
#endif
}
