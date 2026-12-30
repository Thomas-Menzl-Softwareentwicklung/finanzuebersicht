namespace Finanzuebersicht.Core.Platform;

/// <summary>
/// Desktop chrome switches for Mac Catalyst (#350–#353) and Windows (#392): sidebar, table with
/// inspector, toolbar actions and row icons instead of tabs, day cards, FAB and swipe.
/// </summary>
public static class DesktopChrome
{
    /// <summary>
    /// Soft upper bound for optional future two-column / card layouts.
    /// Tab pages use full width + side padding via <c>DesktopContentHost</c> (no 720px phone column).
    /// </summary>
    public const double ContentMaxWidth = 1200;

    public static bool IsDesktop =>
        OperatingSystem.IsMacCatalyst() || OperatingSystem.IsWindows();

    public static bool IsPhone => !IsDesktop;

    /// <summary>
    /// iCloud, App Store purchases and the app lock exist on Apple devices only; Windows and Android hide them.
    /// </summary>
    public static bool HasAppleServices => !IsWindows && !OperatingSystem.IsAndroid();

    /// <summary>Windows is hardly tested on real devices: Settings say so and ask for feedback.</summary>
    public static bool IsWindows => OperatingSystem.IsWindows();

    /// <summary>List rows open detail on double-click on desktop; single tap on phone.</summary>
    public static int DetailOpenTapCount => IsDesktop ? 2 : 1;
}
