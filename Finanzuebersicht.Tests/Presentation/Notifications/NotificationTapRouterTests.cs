using Finanzuebersicht.Navigation;
using Finanzuebersicht.Presentation.Services.Notifications;

namespace Finanzuebersicht.Tests.Presentation.Notifications;

public class NotificationTapRouterTests
{
    private readonly INavigationService _navigation = Substitute.For<INavigationService>();

    [Fact]
    public async Task HandleAsync_MonthReview_OpensReviewOfThePreviousMonth()
    {
        var sut = new NotificationTapRouter(_navigation, new FixedClock(new DateTime(2026, 12, 9, 18, 0, 0)));

        await sut.HandleAsync(
            new Dictionary<string, string> { [LocalNotification.KindKey] = MonthReviewNotificationScheduler.Kind },
            deliveredAt: new DateTime(2027, 1, 1, 9, 0, 0));

        await _navigation.Received(1).GoToAsync(
            Routes.MonthReview,
            Arg.Is<IDictionary<string, object>>(q => (DateTime)q[NavigationQueryKeys.Month] == new DateTime(2026, 12, 1)));
    }

    [Fact]
    public async Task HandleAsync_WithoutDeliveryDate_UsesToday()
    {
        var sut = new NotificationTapRouter(_navigation, new FixedClock(new DateTime(2026, 12, 2)));

        await sut.HandleAsync(new Dictionary<string, string> { [LocalNotification.KindKey] = MonthReviewNotificationScheduler.Kind }, null);

        await _navigation.Received(1).GoToAsync(
            Routes.MonthReview,
            Arg.Is<IDictionary<string, object>>(q => (DateTime)q[NavigationQueryKeys.Month] == new DateTime(2026, 11, 1)));
    }

    [Fact]
    public async Task HandleAsync_UnknownKind_DoesNothing()
    {
        var sut = new NotificationTapRouter(_navigation, new FixedClock(new DateTime(2026, 12, 2)));

        await sut.HandleAsync(new Dictionary<string, string> { [LocalNotification.KindKey] = "other" }, null);
        await sut.HandleAsync(new Dictionary<string, string>(), null);

        await _navigation.DidNotReceiveWithAnyArgs().GoToAsync(default!, default(IDictionary<string, object>)!);
    }
}
