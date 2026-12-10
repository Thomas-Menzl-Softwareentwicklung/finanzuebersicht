namespace Finanzuebersicht.Core.Sync;

public sealed class SyncMetadata
{
    public bool SyncEnabled { get; set; }
    public DateTime? LastSyncUtc { get; set; }
    public int SchemaVersionSeen { get; set; }
    public string? LastError { get; set; }

    /// <summary>
    /// Schema version of the app that last started sync on this device. Older apps (≤ 1.28)
    /// never wrote it (0). Lower than <see cref="SchemaVersionSeen"/> at start means an older
    /// app paused here for a newer schema and skipped a fetch batch.
    /// </summary>
    public int AppSchemaVersion { get; set; }
}
