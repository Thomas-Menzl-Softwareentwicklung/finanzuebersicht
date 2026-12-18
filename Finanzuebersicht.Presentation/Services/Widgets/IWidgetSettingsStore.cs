namespace Finanzuebersicht.Presentation.Services.Widgets;

/// <summary>Device-local widget settings (not synced).</summary>
public interface IWidgetSettingsStore
{
    /// <summary>Hide figures in widgets while the device is locked. Default: true.</summary>
    bool HideOnLockScreen { get; set; }
}

public sealed class InMemoryWidgetSettingsStore : IWidgetSettingsStore
{
    public bool HideOnLockScreen { get; set; } = true;
}
