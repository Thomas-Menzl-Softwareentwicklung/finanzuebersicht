namespace Finanzuebersicht.Presentation.Services.Notifications;

/// <summary>Platforms without local notifications: permission is never granted and scheduling is a no-op.</summary>
public sealed class UnavailableLocalNotificationService : ILocalNotificationService
{
    public bool IsAvailable => false;
    public Task<LocalNotificationPermission> GetPermissionAsync() => Task.FromResult(LocalNotificationPermission.Denied);
    public Task<bool> RequestPermissionAsync() => Task.FromResult(false);
    public Task ScheduleAsync(LocalNotification notification) => Task.CompletedTask;
    public Task CancelAsync(string id) => Task.CompletedTask;
    public Task<IReadOnlyList<string>> GetPendingIdsAsync() => Task.FromResult<IReadOnlyList<string>>([]);

    public Task OpenSystemSettingsAsync() => Task.CompletedTask;
}
