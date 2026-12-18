using Finanzuebersicht.Core.Services;
using Finanzuebersicht.Navigation;

namespace Finanzuebersicht.Presentation.Services.Notifications;

/// <summary>Opens the screen a tapped local notification is about, by its <see cref="LocalNotification.KindKey"/>.</summary>
public sealed class NotificationTapRouter(INavigationService navigation, IClock clock, IRecurringTransactionRepository? recurring = null)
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

        return kind switch
        {
            RecurringNotificationPlanner.KindDue => navigation.GoToAsync(Routes.DashboardTab),
            RecurringNotificationPlanner.KindSoon => navigation.GoToAsync(Routes.RecurringTransactionsTab),
            RecurringNotificationPlanner.KindContract => OpenContractAsync(data),
            _ => Task.CompletedTask
        };
    }

    /// <summary>The standing order's detail on top of the list; the list alone when it no longer exists.</summary>
    private async Task OpenContractAsync(IReadOnlyDictionary<string, string> data)
    {
        await navigation.GoToAsync(Routes.RecurringTransactionsTab);
        if (recurring is null || !data.TryGetValue(RecurringNotificationPlanner.DataRecurringId, out var id))
            return;

        var order = (await recurring.GetRecurringTransactionsAsync()).FirstOrDefault(r => r.Id == id);
        if (order is null)
            return;

        await navigation.GoToAsync(Routes.RecurringTransactionDetail, new Dictionary<string, object>
        {
            [NavigationQueryKeys.RecurringTransaction] = order
        });
    }
}
