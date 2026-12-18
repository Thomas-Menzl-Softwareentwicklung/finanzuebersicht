using System.Text.Json;
using Finanzuebersicht.Core.Sync;

namespace Finanzuebersicht.Application.UseCases.Sync;

/// <summary>
/// Baut den SyncMeta-Datensatz mit der Schema-Version dieser App. Ältere Apps,
/// die eine höhere Version sehen, pausieren ihren Sync bis zum Update.
/// </summary>
internal static class SyncMetaRecordFactory
{
    private static readonly JsonSerializerOptions PayloadJsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public static CloudSyncRecordDto Create() =>
        new()
        {
            EntityType = SyncEntityType.SyncMeta,
            Id = CloudSyncSchema.RecordName,
            UpdatedAt = DateTime.UtcNow,
            PayloadJson = JsonSerializer.Serialize(
                new Dictionary<string, int> { ["schemaVersion"] = CloudSyncSchema.CurrentVersion },
                PayloadJsonOptions),
            IsTombstone = false
        };
}
