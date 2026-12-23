using Finanzuebersicht.Core.Licensing;
using Finanzuebersicht.Presentation.Services;
using Finanzuebersicht.Presentation.Services.Notifications;
using Finanzuebersicht.Presentation.Services.Widgets;
using Finanzuebersicht.ViewModels;

namespace Finanzuebersicht.Tests.ViewModels.Settings;

/// <summary>After a purchase or restore the widgets must drop their Free sample numbers right away.</summary>
public class LicenseBillingCoordinatorWidgetTests
{
    private readonly IStoreBillingService _billing = Substitute.For<IStoreBillingService>();
    private readonly IWidgetSnapshotRefresher _refresher = Substitute.For<IWidgetSnapshotRefresher>();
    private readonly IRecurringNotificationRescheduler _notifications = Substitute.For<IRecurringNotificationRescheduler>();

    private LicenseBillingCoordinator Create()
    {
        _billing.IsAvailable.Returns(true);
        _billing.GetOwnedProductIdsAsync(Arg.Any<CancellationToken>()).Returns((IReadOnlyList<string>)new List<string> { LicenseProductIds.Pro });
        var loc = Substitute.For<ILocalizationService>();
        loc.GetString(Arg.Any<string>()).Returns(c => c.ArgAt<string>(0));
        return new LicenseBillingCoordinator(
            _billing,
            Substitute.For<ILicenseEntitlementStore>(),
            Substitute.For<ILicenseService>(),
            Substitute.For<IDialogService>(),
            Substitute.For<IFeedbackService>(),
            loc,
            _refresher,
            _notifications);
    }

    [Fact]
    public async Task PurchaseProductAsync_Success_RequestsWidgetRefresh()
    {
        _billing.PurchaseAsync(LicenseProductIds.Pro, Arg.Any<CancellationToken>()).Returns(StorePurchaseResult.Success(LicenseProductIds.Pro));
        var busy = false;

        await Create().PurchaseProductAsync(LicenseProductIds.Pro, "ok", () => busy, b => busy = b, () => Task.CompletedTask);

        _refresher.Received(1).RequestRefresh();
        _notifications.Received(1).RequestReschedule();
    }

    [Fact]
    public async Task RestorePurchasesAsync_RequestsWidgetRefresh()
    {
        _billing.RestorePurchasesAsync(Arg.Any<CancellationToken>()).Returns(true);
        var busy = false;

        await Create().RestorePurchasesAsync(() => busy, b => busy = b, () => Task.CompletedTask);

        _refresher.Received(1).RequestRefresh();
        _notifications.Received(1).RequestReschedule();
    }
}
