namespace Finanzuebersicht.Controls;

/// <summary>
/// Frosted overlay that blurs what lies beneath it. Apple platforms map it to a
/// <c>UIVisualEffectView</c> (see <c>BlurOverlayHandler</c>); elsewhere it stays a translucent box.
/// </summary>
public class BlurOverlay : BoxView
{
    public BlurOverlay()
    {
        InputTransparent = true;
        Color = Color.FromRgba(128, 128, 128, 0.55);
        AutomationProperties.SetIsInAccessibleTree(this, false);
    }
}
