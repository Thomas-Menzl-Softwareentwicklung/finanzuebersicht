#if IOS || MACCATALYST
using Finanzuebersicht.Core.Licensing;
using Finanzuebersicht.Presentation.Services;
using Finanzuebersicht.Presentation.Services.AppReview;
using StoreKit;
using UIKit;

namespace Finanzuebersicht.Services.AppReview;

/// <summary>Native App Store rating dialog (iOS, iPadOS, Mac Catalyst). Must be called on the main thread.</summary>
public sealed class AppleAppReviewService(IExternalBrowser browser) : IAppReviewService
{
    public bool IsAvailable => true;

    public bool TryRequestReview()
    {
        var scene = UIApplication.SharedApplication.ConnectedScenes
            .OfType<UIWindowScene>()
            .FirstOrDefault(s => s.ActivationState == UISceneActivationState.ForegroundActive);
        if (scene is null)
            return false;

        // Deprecated since iOS 18; the replacement (AppStore.requestReview) is Swift-only.
#pragma warning disable CA1422
        SKStoreReviewController.RequestReview(scene);
#pragma warning restore CA1422
        return true;
    }

    public Task OpenReviewPageAsync() => browser.OpenAsync(new Uri(AppStoreLinks.WriteReview));
}
#endif
