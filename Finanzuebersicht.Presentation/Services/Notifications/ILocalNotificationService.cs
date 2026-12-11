namespace Finanzuebersicht.Presentation.Services.Notifications;

/// <summary>
/// Local (on-device) notifications: permission, scheduling and cancelling.
/// Apple platforms use UNUserNotificationCenter; other platforms get <see cref="UnavailableLocalNotificationService"/>.
/// </summary>
public interface ILocalNotificationService
{
    /// <summary>Current permission without prompting the user.</summary>
    Task<LocalNotificationPermission> GetPermissionAsync();

    /// <summary>Asks the system for permission (prompts only the first time). True when notifications may be shown.</summary>
    Task<bool> RequestPermissionAsync();

    /// <summary>Schedules the notification; an existing one with the same <see cref="LocalNotification.Id"/> is replaced.</summary>
    Task ScheduleAsync(LocalNotification notification);

    /// <summary>Removes the pending (and delivered) notification with this id.</summary>
    Task CancelAsync(string id);

    /// <summary>Ids of all notifications this app has scheduled and the system has not delivered yet.</summary>
    Task<IReadOnlyList<string>> GetPendingIdsAsync();

    /// <summary>Opens the system settings for this app's notifications.</summary>
    Task OpenSystemSettingsAsync();
}

public enum LocalNotificationPermission
{
    NotDetermined,
    Denied,
    Authorized
}
