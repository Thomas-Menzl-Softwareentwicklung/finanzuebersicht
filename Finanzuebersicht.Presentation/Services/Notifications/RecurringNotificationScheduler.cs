using Finanzuebersicht.Core.Licensing;
using Finanzuebersicht.Core.Services;
using Microsoft.Extensions.Logging;

namespace Finanzuebersicht.Presentation.Services.Notifications;

/// <summary>Asks for a debounced re-plan of the standing-order notifications (e.g. after a Pro purchase).</summary>
public interface IRecurringNotificationRescheduler
{
    void RequestReschedule();
}

/// <summary>
/// Switches and re-planning for the standing-order notifications (1.29): "enter the amount" / "due soon" (Free)
/// and cancellation reminders (Pro). Both off by default. Re-planning replaces every notification with one of
/// <see cref="RecurringNotificationPlanner.OwnPrefixes"/> and never prompts; the month review stays untouched.
/// </summary>
public sealed class RecurringNotificationScheduler(
    ILocalNotificationService notifications,
    ISettingsService settings,
    IRecurringTransactionRepository recurring,
    ILicenseService license,
    RecurringNotificationPlanner planner,
    IClock clock,
    ILogger<RecurringNotificationScheduler>? logger = null,
    TimeSpan? debounce = null) : IRecurringNotificationRescheduler
{
    /// <summary>iOS keeps at most 64 pending notifications per app; stay below and leave one for the month review.</summary>
    public const int MaxTotal = 60;

    private readonly TimeSpan _debounce = debounce ?? TimeSpan.FromSeconds(1.5);
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly object _pendingLock = new();
    private CancellationTokenSource? _pending;

    /// <inheritdoc cref="ILocalNotificationService.IsAvailable"/>
    public bool IsAvailable => notifications.IsAvailable;

    public bool IsDueEnabled => settings.Get(SettingsKeys.RecurringDueNotificationEnabled, "false") == "true";

    /// <summary>The stored switch; it stays on when Pro lapses, but nothing is planned without <see cref="HasContractsAccess"/>.</summary>
    public bool IsContractsEnabled => settings.Get(SettingsKeys.ContractNotificationEnabled, "false") == "true";

    public bool HasContractsAccess => license.HasFeature(AppFeature.Contracts);

    /// <summary>True when a cancellation reminder would really arrive: switched on, Pro, and allowed by the system.</summary>
    public async Task<bool> AreContractRemindersActiveAsync()
        => IsContractsEnabled
           && HasContractsAccess
           && await notifications.GetPermissionAsync().ConfigureAwait(false) == LocalNotificationPermission.Authorized;

    /// <summary>Turning on asks for permission; denied keeps it off. Returns the resulting state.</summary>
    public Task<bool> SetDueEnabledAsync(bool enabled) => SetAsync(SettingsKeys.RecurringDueNotificationEnabled, enabled);

    /// <inheritdoc cref="SetDueEnabledAsync"/>
    public Task<bool> SetContractsEnabledAsync(bool enabled) => SetAsync(SettingsKeys.ContractNotificationEnabled, enabled);

    public Task OpenSystemSettingsAsync() => notifications.OpenSystemSettingsAsync();

    /// <summary>Coalesces bursts of changes (an import fires many) into one re-plan.</summary>
    public void RequestReschedule()
    {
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

    /// <summary>Removes this scheduler's notifications and plans them anew. Never prompts, never throws.</summary>
    public async Task RescheduleNowAsync()
    {
        await _gate.WaitAsync().ConfigureAwait(false);
        try
        {
            var pending = await notifications.GetPendingIdsAsync().ConfigureAwait(false);
            foreach (var id in pending.Where(IsOwn))
                await notifications.CancelAsync(id).ConfigureAwait(false);

            var due = IsDueEnabled;
            var contracts = IsContractsEnabled && HasContractsAccess;
            if (!due && !contracts)
                return;
            if (await notifications.GetPermissionAsync().ConfigureAwait(false) != LocalNotificationPermission.Authorized)
                return;

            var orders = await recurring.GetRecurringTransactionsAsync().ConfigureAwait(false);
            var others = pending.Count(id => !IsOwn(id));
            var options = new RecurringNotificationOptions(due, contracts, Math.Max(0, MaxTotal - Math.Max(1, others)));
            foreach (var notification in planner.Build(orders, clock.Now, options))
                await notifications.ScheduleAsync(notification).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            logger?.LogWarning(ex, "Re-planning standing-order notifications failed");
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task<bool> SetAsync(string key, bool enabled)
    {
        if (enabled && !await notifications.RequestPermissionAsync().ConfigureAwait(false))
            enabled = false;

        settings.Set(key, enabled ? "true" : "false");
        await RescheduleNowAsync().ConfigureAwait(false);
        return enabled;
    }

    private static bool IsOwn(string id)
        => RecurringNotificationPlanner.OwnPrefixes.Any(p => id.StartsWith(p, StringComparison.Ordinal));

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

        await RescheduleNowAsync().ConfigureAwait(false);
    }
}
