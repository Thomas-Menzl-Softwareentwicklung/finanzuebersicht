using System.Globalization;
using Finanzuebersicht.Core.Services;

namespace Finanzuebersicht.Presentation.Services.AppReview;

/// <summary>
/// Keeps the rating request rare: only after two weeks and some real use, and at most once a year.
/// </summary>
public sealed class AppReviewCoordinator(
    IAppReviewService reviewService,
    ISettingsService settings,
    ITransactionRepository transactions,
    IClock clock)
{
    public const int MinDaysOfUse = 14;
    public const int MinTransactions = 20;
    public const int MinDaysBetweenRequests = 365;

    private const string DateFormat = "yyyy-MM-dd";

    public bool IsAvailable => reviewService.IsAvailable;

    /// <summary>Starts the waiting period on the first launch that knows about rating requests.</summary>
    public void TrackFirstUse()
    {
        if (ReadDate(SettingsKeys.AppReviewFirstUse) is null)
            WriteToday(SettingsKeys.AppReviewFirstUse);
    }

    /// <summary>Requests the system rating dialog when all conditions are met.</summary>
    public async Task<bool> TryRequestAsync()
    {
        if (!IsAvailable)
            return false;

        TrackFirstUse();
        if (DaysSince(SettingsKeys.AppReviewFirstUse) < MinDaysOfUse
            || DaysSince(SettingsKeys.AppReviewLastRequest) < MinDaysBetweenRequests)
            return false;

        var booked = await transactions.GetTransactionsAsync(DateTime.MinValue, clock.Today.AddDays(1).AddTicks(-1));
        if (booked.Count(t => !t.IsTransfer) < MinTransactions)
            return false;

        if (!reviewService.TryRequestReview())
            return false;

        WriteToday(SettingsKeys.AppReviewLastRequest);
        return true;
    }

    /// <summary>User-initiated rating. Nobody who just did that is asked again for a year.</summary>
    public async Task OpenReviewPageAsync()
    {
        await reviewService.OpenReviewPageAsync();
        WriteToday(SettingsKeys.AppReviewLastRequest);
    }

    private double? DaysSince(string key) => (clock.Today - ReadDate(key))?.TotalDays;

    private DateTime? ReadDate(string key)
        => DateTime.TryParseExact(settings.Get(key), DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
            ? date
            : null;

    private void WriteToday(string key)
        => settings.Set(key, clock.Today.ToString(DateFormat, CultureInfo.InvariantCulture));
}
