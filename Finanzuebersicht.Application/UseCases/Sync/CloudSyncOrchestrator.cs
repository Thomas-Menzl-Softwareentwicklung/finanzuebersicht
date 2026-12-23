using System.Collections.Concurrent;
using System.Text.Json;
using Finanzuebersicht.Constants;
using Finanzuebersicht.Core.Licensing;
using Finanzuebersicht.Core.Services;
using Finanzuebersicht.Core.Sync;
using Finanzuebersicht.Models;

namespace Finanzuebersicht.Application.UseCases.Sync;

public sealed partial class CloudSyncOrchestrator(
    ICloudSyncTransport transport,
    ISyncMetadataStore metadataStore,
    ISyncTombstoneStore tombstoneStore,
    IAccountRepository accountRepository,
    ICategoryRepository categoryRepository,
    ITransactionRepository transactionRepository,
    IRecurringTransactionRepository recurringTransactionRepository,
    ISparZielRepository sparZielRepository,
    ICsvImportProfileStore csvImportProfileStore,
    ILicenseService licenseService) : ICloudSyncOrchestrator
{
    private static readonly JsonSerializerOptions PayloadJsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    private static readonly TimeSpan DebounceDelay = TimeSpan.FromMilliseconds(1500);

    private readonly ConcurrentDictionary<(SyncEntityType Type, string Id), PendingUpsert> _pendingUpserts = new();
    private EventHandler<IReadOnlyList<CloudSyncRecordDto>>? _recordsChangedHandler;
    private bool _subscribed;
    private Task _lastApplyTask = Task.CompletedTask;

    public async Task StartIfEnabledAsync(CancellationToken ct = default)
    {
        if (!await IsSyncEnabledAsync())
        {
            return;
        }

        var metadata = await metadataStore.GetAsync();

        if (!_subscribed)
        {
            _recordsChangedHandler = OnRecordsChanged;
            transport.RecordsChanged += _recordsChangedHandler;
            _subscribed = true;
        }

        // Apps up to 1.28 never stored AppSchemaVersion; they ran schema 1.
        var previousAppVersion = metadata.AppSchemaVersion == 0 ? 1 : metadata.AppSchemaVersion;
        if (metadata.SchemaVersionSeen > previousAppVersion)
        {
            // An older app version paused here for this schema and skipped the batch that
            // carried the newer SyncMeta (its change token moved on). Fetch everything again;
            // last-write-wins keeps local edits that are newer.
            await transport.ResetEngineStateAsync(ct);
        }

        await transport.StartAsync(ct);

        if (metadata.SchemaVersionSeen < CloudSyncSchema.CurrentVersion)
        {
            // Installation from an older schema (e.g. sync enabled under 1.28): announce the
            // current version once so older devices pause instead of overwriting new fields.
            await transport.EnqueueUpsertAsync(SyncMetaRecordFactory.Create(), ct);
            metadata.SchemaVersionSeen = CloudSyncSchema.CurrentVersion;
        }

        if (metadata.AppSchemaVersion != CloudSyncSchema.CurrentVersion
            || metadata.LastError == CloudSyncSchema.TooNewError)
        {
            metadata.AppSchemaVersion = CloudSyncSchema.CurrentVersion;
            if (metadata.LastError == CloudSyncSchema.TooNewError)
            {
                metadata.LastError = null;
            }

            await metadataStore.SaveAsync(metadata);
        }

        await EnqueueDirtyEntitiesAsync(metadata, ct);
    }

    public async Task StopAsync(CancellationToken ct = default)
    {
        if (_subscribed && _recordsChangedHandler is not null)
        {
            transport.RecordsChanged -= _recordsChangedHandler;
            _subscribed = false;
            _recordsChangedHandler = null;
        }

        await FlushPendingUpsertsAsync();
        await TrySendChangesAsync(ct);
        await transport.StopAsync(ct);
    }

    public async Task NotifyLocalUpsertAsync(SyncEntityType type, string id, CancellationToken ct = default)
    {
        if (!await IsSyncEnabledAsync())
        {
            return;
        }

        var record = await BuildLocalUpsertRecordAsync(type, id, ct);
        if (record is null)
        {
            return;
        }

        ScheduleDebouncedUpsert((type, id), record);
    }

    public async Task NotifyLocalDeleteAsync(SyncEntityType type, string id, CancellationToken ct = default)
    {
        var enabled = await IsSyncEnabledAsync();
        if (!enabled && !await IsPausedForNewerSchemaAsync())
        {
            return;
        }

        var deletedAt = DateTime.UtcNow;
        await tombstoneStore.UpsertAsync(new SyncTombstone
        {
            EntityType = type,
            Id = id,
            DeletedAt = deletedAt
        });

        // While paused the tombstone waits for StartIfEnabledAsync of the updated app.
        if (enabled)
            await transport.EnqueueDeleteAsync(type, id, deletedAt, ct);
    }

    public async Task<bool> SyncNowAsync(CancellationToken ct = default)
    {
        if (!await IsSyncEnabledAsync())
        {
            return !await IsPausedForNewerSchemaAsync();
        }

        try
        {
            await FlushPendingUpsertsAsync();

            await transport.FetchChangesAsync(ct);

            // The fetch may have delivered a newer SyncMeta; let that apply finish and
            // respect the pause instead of sending and overwriting its error.
            await _lastApplyTask;
            if (!await IsSyncEnabledAsync())
            {
                return false;
            }

            await transport.SendChangesAsync(ct);

            var metadata = await metadataStore.GetAsync();
            metadata.LastSyncUtc = DateTime.UtcNow;
            metadata.LastError = null;
            await metadataStore.SaveAsync(metadata);
            return true;
        }
        catch (Exception ex)
        {
            await PersistLastErrorAsync(ex.Message);
            return false;
        }
    }

    internal async Task FlushPendingForTestsAsync()
    {
        await FlushPendingUpsertsAsync();
        await TrySendChangesAsync();
    }

    internal Task WaitForLastApplyForTestsAsync() => _lastApplyTask;

    private async Task<bool> IsSyncEnabledAsync()
    {
        var metadata = await metadataStore.GetAsync();
        return metadata.SyncEnabled
            && licenseService.CanUseCloudSync
            && metadata.SchemaVersionSeen <= CloudSyncSchema.CurrentVersion;
    }

    /// <summary>Sync is on, but another device runs a newer app; this one waits for its update.</summary>
    private async Task<bool> IsPausedForNewerSchemaAsync()
    {
        var metadata = await metadataStore.GetAsync();
        return metadata.SyncEnabled
            && licenseService.CanUseCloudSync
            && metadata.SchemaVersionSeen > CloudSyncSchema.CurrentVersion;
    }

    private async Task TrySendChangesAsync(CancellationToken ct = default)
    {
        try
        {
            await transport.SendChangesAsync(ct);
        }
        catch (Exception ex)
        {
            await PersistLastErrorAsync(ex.Message);
        }
    }

    private async Task PersistLastErrorAsync(string message)
    {
        var metadata = await metadataStore.GetAsync();
        metadata.LastError = message;
        await metadataStore.SaveAsync(metadata);
    }
}
