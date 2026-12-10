using Finanzuebersicht.Presentation.Services.Widgets;
#if IOS
using Finanzuebersicht.Core.Constants;
using Finanzuebersicht.Infrastructure.Services;
#endif

namespace Finanzuebersicht.Services;

/// <summary>
/// Writes <c>widget-snapshot.json</c> into the App Group container for the WidgetKit extension.
/// iOS only (iPhone and iPad); elsewhere <see cref="IsSupported"/> is false and nothing is built.
/// </summary>
public sealed class AppGroupWidgetSnapshotWriter : IWidgetSnapshotWriter
{
#if IOS
    public bool IsSupported => !ScreenshotDemoBootstrap.IsActive();

    public void Write(string json)
    {
        var container = AppGroupQuickExpenseInboxStore.TryGetContainerPath()
            ?? throw new InvalidOperationException("App Group container unavailable");
        AtomicFile.WriteAllText(Path.Combine(container, AppGroupIds.WidgetSnapshotFileName), json);
    }
#else
    public bool IsSupported => false;

    public void Write(string json) { }
#endif
}
