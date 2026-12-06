namespace Finanzuebersicht.Navigation;

/// <summary>Where the "Settings" toolbar/menu command should go from the current Shell location.</summary>
public static class SettingsNavigation
{
    /// <returns>
    /// <c>null</c> when the overview is already shown; a relative "../.." route back to it when a
    /// settings subpage is open; otherwise <see cref="Routes.Settings"/> to push it.
    /// </returns>
    public static string? RouteToOpenSettings(string location)
    {
        var segments = location.Split('/', StringSplitOptions.RemoveEmptyEntries);
        var index = Array.LastIndexOf(segments, Routes.Settings);
        if (index < 0)
            return Routes.Settings;
        var depth = segments.Length - 1 - index;
        return depth == 0 ? null : string.Join('/', Enumerable.Repeat("..", depth));
    }
}
