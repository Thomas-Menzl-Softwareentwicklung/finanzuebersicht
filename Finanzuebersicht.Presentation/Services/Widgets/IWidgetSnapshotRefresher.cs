namespace Finanzuebersicht.Presentation.Services.Widgets;

/// <summary>Keeps the widget snapshot current; implemented by <see cref="WidgetSnapshotRefresher"/>.</summary>
public interface IWidgetSnapshotRefresher
{
    /// <summary>Refresh soon; calls in quick succession are coalesced into one write.</summary>
    void RequestRefresh();

    /// <summary>Refresh immediately (start/resume).</summary>
    Task RefreshNowAsync(CancellationToken cancellationToken = default);
}
