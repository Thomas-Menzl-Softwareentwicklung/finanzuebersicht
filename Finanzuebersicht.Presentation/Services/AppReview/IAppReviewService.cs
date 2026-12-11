namespace Finanzuebersicht.Presentation.Services.AppReview;

/// <summary>Store rating access. Only App Store builds on Apple platforms support it.</summary>
public interface IAppReviewService
{
    bool IsAvailable { get; }

    /// <summary>
    /// Asks the system for its rating dialog. The system decides whether it appears.
    /// Returns false when no active window could take the request.
    /// </summary>
    bool TryRequestReview();

    /// <summary>Opens the "write a review" page in the App Store.</summary>
    Task OpenReviewPageAsync();
}
