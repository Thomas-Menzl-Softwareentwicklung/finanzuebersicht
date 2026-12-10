namespace Finanzuebersicht.Presentation.Services.Widgets;

/// <summary>Stores the widget snapshot where the WidgetKit extension can read it (App Group on iOS).</summary>
public interface IWidgetSnapshotWriter
{
    /// <summary>False on platforms without home-screen widgets; nothing is built or written then.</summary>
    bool IsSupported { get; }

    void Write(string json);
}

/// <summary>For platforms without widgets (Mac Catalyst, Windows) and tests.</summary>
public sealed class NullWidgetSnapshotWriter : IWidgetSnapshotWriter
{
    public static NullWidgetSnapshotWriter Instance { get; } = new();

    public bool IsSupported => false;

    public void Write(string json) { }
}
