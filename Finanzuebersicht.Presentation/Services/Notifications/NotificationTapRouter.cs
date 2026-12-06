using Finanzuebersicht.Core.Services;
using Finanzuebersicht.Navigation;

namespace Finanzuebersicht.Presentation.Services.Notifications;

/// <summary>Opens the screen a tapped local notification is about, by its <see cref="LocalNotification.KindKey"/>.</summary>
public sealed class NotificationTapRouter(INavigationService navigation, IClock clock)
{
    /// <param name="deliveredAt">Local time the notification fired; null falls back to now.</param>
    public Task HandleAsync(IReadOnlyDictionary<string, string> data, DateTime? deliveredAt)
    {
        if (!data.TryGetValue(LocalNotification.KindKey, out var kind))
            return Task.CompletedTask;

        if (kind == MonthReviewNotificationScheduler.Kind)
        {
            var when = deliveredAt ?? clock.Now;
            var previousMonth = new DateTime(when.Year, when.Month, 1).AddMonths(-1);
            return navigation.GoToAsync(Routes.MonthReview, new Dictionary<string, object>
            {
                [NavigationQueryKeys.Month] = previousMonth
            });
        }

        return Task.CompletedTask;
    }
}
