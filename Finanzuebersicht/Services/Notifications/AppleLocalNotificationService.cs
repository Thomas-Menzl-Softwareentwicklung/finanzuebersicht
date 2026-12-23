#if IOS || MACCATALYST
using System.Globalization;
using Finanzuebersicht.Presentation.Services.Notifications;
using Foundation;
using UIKit;
using UserNotifications;

namespace Finanzuebersicht.Services.Notifications;

/// <summary>Local notifications via UNUserNotificationCenter (iOS, iPadOS and Mac Catalyst).</summary>
public sealed class AppleLocalNotificationService : ILocalNotificationService
{
    private static UNUserNotificationCenter Center => UNUserNotificationCenter.Current;

    public bool IsAvailable => true;

    public async Task<LocalNotificationPermission> GetPermissionAsync()
    {
        var settings = await Center.GetNotificationSettingsAsync();
        return settings.AuthorizationStatus switch
        {
            UNAuthorizationStatus.NotDetermined => LocalNotificationPermission.NotDetermined,
            UNAuthorizationStatus.Denied => LocalNotificationPermission.Denied,
            _ => LocalNotificationPermission.Authorized
        };
    }

    public async Task<bool> RequestPermissionAsync()
    {
        var current = await GetPermissionAsync();
        if (current != LocalNotificationPermission.NotDetermined)
            return current == LocalNotificationPermission.Authorized;

        var (granted, _) = await Center.RequestAuthorizationAsync(
            UNAuthorizationOptions.Alert | UNAuthorizationOptions.Sound | UNAuthorizationOptions.Badge);
        return granted;
    }

    public async Task ScheduleAsync(LocalNotification notification)
    {
        var content = new UNMutableNotificationContent
        {
            Title = notification.Title,
            Body = notification.Body,
            Sound = UNNotificationSound.Default,
            UserInfo = NSDictionary.FromObjectsAndKeys(
                notification.Data.Values.Select(v => (NSObject)new NSString(v)).ToArray(),
                notification.Data.Keys.Select(k => (NSObject)new NSString(k)).ToArray())
        };

        var request = UNNotificationRequest.FromIdentifier(notification.Id, content, CreateTrigger(notification.Schedule));
        // Same identifier replaces the pending request.
        await Center.AddNotificationRequestAsync(request);
    }

    public Task CancelAsync(string id)
    {
        Center.RemovePendingNotificationRequests([id]);
        Center.RemoveDeliveredNotifications([id]);
        return Task.CompletedTask;
    }

    public async Task<IReadOnlyList<string>> GetPendingIdsAsync()
    {
        var requests = await Center.GetPendingNotificationRequestsAsync();
        return requests.Select(r => r.Identifier).ToList();
    }

    public Task OpenSystemSettingsAsync()
    {
        var target = OperatingSystem.IsIOSVersionAtLeast(16) || OperatingSystem.IsMacCatalystVersionAtLeast(16)
            ? UIApplication.OpenNotificationSettingsUrl
            : UIApplication.OpenSettingsUrlString;
        var url = NSUrl.FromString(target);
        if (url is not null)
            UIApplication.SharedApplication.OpenUrl(url, new UIApplicationOpenUrlOptions(), null);
        return Task.CompletedTask;
    }

    private static UNCalendarNotificationTrigger CreateTrigger(LocalNotificationSchedule schedule)
    {
        // Year, month and day are Gregorian. Without a calendar iOS reads them in the device's calendar,
        // where e.g. the Buddhist year 2026 is long past and the notification never fires.
        var components = new NSDateComponents
        {
            Calendar = new NSCalendar(NSCalendarType.Gregorian),
            Hour = schedule.Hour,
            Minute = schedule.Minute
        };
        if (schedule.At is { } at)
        {
            components.Year = at.Year;
            components.Month = at.Month;
            components.Day = at.Day;
        }
        else if (schedule.Day is { } day)
        {
            components.Day = day;
        }

        return UNCalendarNotificationTrigger.CreateTrigger(components, schedule.Repeats);
    }
}

/// <summary>
/// Shows notifications while the app is in front and turns a tap into an app link
/// (<c>finanzuebersicht://notification?…</c>), which waits for startup and the app lock.
/// </summary>
public sealed class AppleNotificationCenterDelegate : UNUserNotificationCenterDelegate
{
    public const string Host = "notification";
    public const string DeliveredKey = "delivered";

    private static AppleNotificationCenterDelegate? _instance;

    /// <summary>Call from FinishedLaunching so cold-start taps are delivered too.</summary>
    public static void Install()
    {
        _instance ??= new AppleNotificationCenterDelegate();
        UNUserNotificationCenter.Current.Delegate = _instance;
    }

    public override void WillPresentNotification(
        UNUserNotificationCenter center,
        UNNotification notification,
        Action<UNNotificationPresentationOptions> completionHandler)
        => completionHandler(UNNotificationPresentationOptions.Banner | UNNotificationPresentationOptions.List | UNNotificationPresentationOptions.Sound);

    public override void DidReceiveNotificationResponse(
        UNUserNotificationCenter center,
        UNNotificationResponse response,
        Action completionHandler)
    {
        try
        {
            if (response.IsDefaultAction)
            {
                var notification = response.Notification;
                var query = new List<string>();
                foreach (var (key, value) in notification.Request.Content.UserInfo)
                    query.Add($"{Uri.EscapeDataString(key.ToString() ?? string.Empty)}={Uri.EscapeDataString(value?.ToString() ?? string.Empty)}");
                var delivered = ((DateTime)notification.Date).ToLocalTime();
                query.Add($"{DeliveredKey}={Uri.EscapeDataString(delivered.ToString("o", CultureInfo.InvariantCulture))}");
                App.EnqueueAppLink(new Uri($"finanzuebersicht://{Host}?{string.Join('&', query)}"));
            }
        }
        catch (Exception ex)
        {
            CrashLog.Write("Notification tap failed", ex);
        }
        finally
        {
            completionHandler();
        }
    }
}
#endif
