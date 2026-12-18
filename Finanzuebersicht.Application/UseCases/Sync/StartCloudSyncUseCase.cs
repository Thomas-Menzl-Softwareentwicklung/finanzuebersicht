namespace Finanzuebersicht.Application.UseCases.Sync;

/// <summary>
/// Starts the orchestrator when sync is enabled and runs one sync pass. Returns false when local data may be
/// behind the other devices (see <see cref="ICloudSyncOrchestrator.SyncNowAsync"/>).
/// </summary>
public sealed class StartCloudSyncUseCase(ICloudSyncOrchestrator orchestrator)
{
    public async Task<bool> ExecuteAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await orchestrator.StartIfEnabledAsync(cancellationToken).ConfigureAwait(false);
        return await orchestrator.SyncNowAsync(cancellationToken).ConfigureAwait(false);
    }
}
