namespace Finanzuebersicht.Core.Services.Migrations;

/// <summary>
/// Migriert v3-Backups auf v4. Inhaltlich nichts zu tun: Vertragsangaben und
/// Preisverlauf der Daueraufträge (1.29) sind optional. Die neue Version sorgt
/// dafür, dass ältere App-Versionen ein v4-Backup ablehnen, statt die neuen
/// Felder beim Wiederherstellen still zu verlieren.
/// </summary>
public class V3ToV4Migrator : IDataMigrator
{
    public int FromVersion => 3;
    public int ToVersion => 4;

    public Task<BackupArchiveData> MigrateAsync(BackupArchiveData data) => Task.FromResult(data);
}
