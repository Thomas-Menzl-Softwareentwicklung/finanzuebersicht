namespace Finanzuebersicht.ViewModels;

/// <summary>Binding context for the "Daten und Backup" settings page.</summary>
public sealed class SettingsDataViewModel(BackupViewModel backup, StorageViewModel storage)
{
    public BackupViewModel Backup { get; } = backup;
    public StorageViewModel Storage { get; } = storage;
}
