#if IOS || MACCATALYST
using Finanzuebersicht.Controls;
using Microsoft.Maui.Handlers;
using UIKit;

namespace Finanzuebersicht.Handlers;

/// <summary>Native blur for <see cref="BlurOverlay"/>; the material follows light and dark mode.</summary>
public sealed class BlurOverlayHandler : ViewHandler<BlurOverlay, UIVisualEffectView>
{
    public BlurOverlayHandler() : base(ViewMapper)
    {
    }

    protected override UIVisualEffectView CreatePlatformView()
        => new(UIBlurEffect.FromStyle(UIBlurEffectStyle.SystemThinMaterial))
        {
            UserInteractionEnabled = false,
            ClipsToBounds = true
        };
}
#endif
