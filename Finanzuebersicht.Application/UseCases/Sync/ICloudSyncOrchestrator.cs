using Finanzuebersicht.Core.Sync;

namespace Finanzuebersicht.Application.UseCases.Sync;

public interface ICloudSyncOrchestrator
{
    Task StartIfEnabledAsync(CancellationToken ct = default);
    Task StopAsync(CancellationToken ct = default);
    Task NotifyLocalUpsertAsync(SyncEntityType type, string id, CancellationToken ct = default);
    Task NotifyLocalDeleteAsync(SyncEntityType type, string id, CancellationToken ct = default);
    /// <summary>
    /// Fetches and sends changes. False when local data may be behind the other devices: the pass failed
    /// (e.g. offline) or sync is paused for a newer schema. True when it succeeded or sync is off.
    /// </summary>
    Task<bool> SyncNowAsync(CancellationToken ct = default);
}
