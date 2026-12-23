using Finanzuebersicht.Core.Services;
using Finanzuebersicht.Resources.Strings;

namespace Finanzuebersicht.Presentation.Services.Notifications;

/// <summary>
/// The optional "your monthly review is ready" notification on the 1st of each month.
/// Off by default; the user turns it on in onboarding or in Settings › Notifications.
/// </summary>
public sealed class MonthReviewNotificationScheduler(
    ILocalNotificationService notifications,
    ISettingsService settings,
    ILocalizationService localization)
{
    public const string NotificationId = "month-review";
    public const string Kind = "month-review";

    private static readonly LocalNotificationSchedule Schedule = LocalNotificationSchedule.Monthly(1, 9, 0);

    /// <inheritdoc cref="ILocalNotificationService.IsAvailable"/>
    public bool IsAvailable => notifications.IsAvailable;

    public bool IsEnabled => settings.Get(SettingsKeys.MonthReviewNotificationEnabled, "false") == "true";

    /// <summary>Asks for permission and schedules. False (and stays off) when the user declines.</summary>
    public async Task<bool> EnableAsync()
    {
        if (!await notifications.RequestPermissionAsync())
        {
            settings.Set(SettingsKeys.MonthReviewNotificationEnabled, "false");
            return false;
        }

        settings.Set(SettingsKeys.MonthReviewNotificationEnabled, "true");
        await notifications.ScheduleAsync(Build());
        return true;
    }

    public async Task DisableAsync()
    {
        settings.Set(SettingsKeys.MonthReviewNotificationEnabled, "false");
        await notifications.CancelAsync(NotificationId);
    }

    public Task OpenSystemSettingsAsync() => notifications.OpenSystemSettingsAsync();

    /// <summary>At app start: re-schedules with the current language, or cancels when off. Never prompts.</summary>
    public async Task SyncAsync()
    {
        if (!IsEnabled)
        {
            await notifications.CancelAsync(NotificationId);
            return;
        }

        if (await notifications.GetPermissionAsync() == LocalNotificationPermission.Authorized)
            await notifications.ScheduleAsync(Build());
    }

    private LocalNotification Build() => new(
        NotificationId,
        localization.GetString(ResourceKeys.Notif_MonthReview_Title),
        localization.GetString(ResourceKeys.Notif_MonthReview_Body),
        Schedule,
        new Dictionary<string, string> { [LocalNotification.KindKey] = Kind });
}
