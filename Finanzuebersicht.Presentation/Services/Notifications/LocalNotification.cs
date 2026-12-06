namespace Finanzuebersicht.Presentation.Services.Notifications;

/// <summary>A local notification to schedule. <see cref="Data"/> travels with it and comes back on tap.</summary>
public sealed record LocalNotification(
    string Id,
    string Title,
    string Body,
    LocalNotificationSchedule Schedule,
    IReadOnlyDictionary<string, string> Data)
{
    /// <summary>Data key that names what the notification is about; <see cref="NotificationTapRouter"/> routes by it.</summary>
    public const string KindKey = "kind";
}

/// <summary>
/// When a notification fires, in local time. Either once at <see cref="At"/>, or every month on
/// <see cref="Day"/> at <see cref="Hour"/>:<see cref="Minute"/>.
/// </summary>
public readonly record struct LocalNotificationSchedule(DateTime? At, int? Day, int Hour, int Minute)
{
    public bool Repeats => At is null;

    public static LocalNotificationSchedule Monthly(int day, int hour, int minute)
        => new(null, day, hour, minute);

    public static LocalNotificationSchedule Once(DateTime at)
        => new(at, null, at.Hour, at.Minute);
}
