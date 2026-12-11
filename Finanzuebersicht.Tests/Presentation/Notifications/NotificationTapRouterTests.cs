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

    private NotificationTapRouter CreateWithRecurring(params Finanzuebersicht.Models.RecurringTransaction[] orders)
    {
        var repository = Substitute.For<Finanzuebersicht.Core.Services.IRecurringTransactionRepository>();
        repository.GetRecurringTransactionsAsync().Returns(Task.FromResult(orders.ToList()));
        return new NotificationTapRouter(_navigation, new FixedClock(new DateTime(2026, 12, 10)), repository);
    }

    private static Dictionary<string, string> Kind(string kind, string? recurringId = null)
    {
        var data = new Dictionary<string, string> { [LocalNotification.KindKey] = kind };
        if (recurringId is not null)
            data[RecurringNotificationPlanner.DataRecurringId] = recurringId;
        return data;
    }

    [Fact]
    public async Task DueTap_OpensDashboard()
    {
        await CreateWithRecurring().HandleAsync(Kind(RecurringNotificationPlanner.KindDue), null);

        await _navigation.Received(1).GoToAsync(Routes.DashboardTab);
    }

    [Fact]
    public async Task SoonTap_OpensRecurringList()
    {
        await CreateWithRecurring().HandleAsync(Kind(RecurringNotificationPlanner.KindSoon), null);

        await _navigation.Received(1).GoToAsync(Routes.RecurringTransactionsTab);
    }

    [Fact]
    public async Task ContractTap_OpensDetailWithRecurring()
    {
        var gym = new Finanzuebersicht.Models.RecurringTransaction { Id = "gym", Titel = "Fitness" };

        await CreateWithRecurring(gym).HandleAsync(Kind(RecurringNotificationPlanner.KindContract, "gym"), null);

        await _navigation.Received(1).GoToAsync(Routes.RecurringTransactionsTab);
        await _navigation.Received(1).GoToAsync(
            Routes.RecurringTransactionDetail,
            Arg.Is<IDictionary<string, object>>(q => ReferenceEquals(q[NavigationQueryKeys.RecurringTransaction], gym)));
    }

    [Fact]
    public async Task ContractTap_Unknown_OpensList()
    {
        await CreateWithRecurring().HandleAsync(Kind(RecurringNotificationPlanner.KindContract, "weg"), null);

        await _navigation.Received(1).GoToAsync(Routes.RecurringTransactionsTab);
        await _navigation.DidNotReceive().GoToAsync(Routes.RecurringTransactionDetail, Arg.Any<IDictionary<string, object>>());
    }
}
