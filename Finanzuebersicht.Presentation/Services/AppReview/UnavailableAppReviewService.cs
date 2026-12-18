namespace Finanzuebersicht.Presentation.Services.AppReview;

public sealed class UnavailableAppReviewService : IAppReviewService
{
    public bool IsAvailable => false;

    public bool TryRequestReview() => false;

    public Task OpenReviewPageAsync() => Task.CompletedTask;
}
