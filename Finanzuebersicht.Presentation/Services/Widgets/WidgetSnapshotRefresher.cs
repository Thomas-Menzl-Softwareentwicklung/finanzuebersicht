using System.Globalization;
using Finanzuebersicht.Application.UseCases.Widgets;
using Finanzuebersicht.Core.Licensing;
using Finanzuebersicht.Core.Services;
using Microsoft.Extensions.Logging;

namespace Finanzuebersicht.Presentation.Services.Widgets;

/// <summary>
/// Rebuilds the widget snapshot, writes it and asks WidgetKit to reload. <see cref="RequestRefresh"/> coalesces
/// bursts of changes (an import fires many) into one write; failures are logged, never thrown.
/// </summary>
public sealed class WidgetSnapshotRefresher(
    BuildWidgetSnapshotUseCase build,
    IWidgetSnapshotWriter writer,
    IWidgetTimelineReloader reloader,
    IWidgetSettingsStore settings,
    ILicenseService license,
    IDisplayCurrencyService currency,
    ILogger<WidgetSnapshotRefresher>? logger = null,
    TimeSpan? debounce = null) : IWidgetSnapshotRefresher
{
    private readonly TimeSpan _debounce = debounce ?? TimeSpan.FromSeconds(1.5);
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly object _pendingLock = new();
    private CancellationTokenSource? _pending;

    public void RequestRefresh()
    {
        if (!writer.IsSupported)
            return;

        CancellationToken token;
        lock (_pendingLock)
        {
            _pending?.Cancel();
            _pending?.Dispose();
            _pending = new CancellationTokenSource();
            // Read inside the lock: another caller may dispose this source right after we leave it.
            token = _pending.Token;
        }

        _ = RunAfterDelayAsync(token);
    }

    public async Task RefreshNowAsync(CancellationToken cancellationToken = default)
    {
        if (!writer.IsSupported)
            return;

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var options = new WidgetSnapshotOptions(
                currency.CurrencyCode,
                CultureInfo.CurrentUICulture.TwoLetterISOLanguageName,
                license.HasPro,
                settings.HideOnLockScreen);
            var snapshot = await build.ExecuteAsync(options, cancellationToken).ConfigureAwait(false);
            writer.Write(WidgetSnapshotSerializer.Serialize(snapshot));
            reloader.ReloadAll();
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
        catch (Exception ex)
        {
            logger?.LogWarning(ex, "Widget snapshot refresh failed");
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task RunAfterDelayAsync(CancellationToken token)
    {
        try
        {
            await Task.Delay(_debounce, token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        await RefreshNowAsync().ConfigureAwait(false);
    }
}
