using Finanzuebersicht.Presentation.Services.Widgets;

namespace Finanzuebersicht.Services;

/// <summary>Device-local widget settings in MAUI Preferences (not part of backup or sync).</summary>
public sealed class PreferencesWidgetSettingsStore : IWidgetSettingsStore
{
    private const string HideOnLockScreenKey = "widget.hideOnLockScreen";

    public bool HideOnLockScreen
    {
        get => Preferences.Default.Get(HideOnLockScreenKey, true);
        set => Preferences.Default.Set(HideOnLockScreenKey, value);
    }
}
