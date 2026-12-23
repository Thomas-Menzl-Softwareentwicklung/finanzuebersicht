using Finanzuebersicht.Application.UseCases.Sync;
using Finanzuebersicht.Core.Services;
using Finanzuebersicht.Core.Sync;
using Finanzuebersicht.Models;
using Microsoft.Extensions.Logging;

namespace Finanzuebersicht.Application.UseCases.RecurringTransactions;

/// <summary>
/// Schreibt aus Buchungen erkannte Preisänderungen in den Preisverlauf der Daueraufträge (1.29, auch in Free).
/// Speichert nur Daueraufträge, an denen sich etwas ändert; Fehler werden geloggt und nie weitergeworfen.
/// </summary>
public class DetectPriceChangesUseCase(
    IRecurringTransactionRepository recurringTransactionRepository,
    ITransactionRepository transactionRepository,
    IClock? clock = null,
    ICloudSyncOrchestrator? cloudSyncOrchestrator = null,
    ILogger<DetectPriceChangesUseCase>? logger = null)
{
    private readonly IClock _clock = clock ?? SystemClock.Instance;

    /// <summary>Checks all standing orders; returns how many were saved.</summary>
    public async Task<int> ExecuteAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var today = _clock.Today;
            var recurrings = await recurringTransactionRepository.GetRecurringTransactionsAsync();
            var bookings = await LoadBookingsAsync(today, recurrings.Select(PriceChangeDetector.LookbackMonthsFor).DefaultIfEmpty(PriceChangeDetector.LookbackMonths).Max());
            var saved = 0;
            foreach (var recurring in recurrings)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (await TryApplyAsync(recurring, bookings, today, cancellationToken))
                    saved++;
            }
            return saved;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger?.LogWarning(ex, "Preiserkennung fehlgeschlagen");
            return 0;
        }
    }

    /// <summary>
    /// Checks one standing order. <paramref name="editedBookingDate"/> is the earliest date of a booking that was
    /// just edited; when it lies at or before the watermark, the check restarts there.
    /// </summary>
    public async Task ExecuteForAsync(string recurringId, DateTime? editedBookingDate = null, CancellationToken cancellationToken = default)
    {
        try
        {
            var today = _clock.Today;
            var recurring = (await recurringTransactionRepository.GetRecurringTransactionsAsync())
                .FirstOrDefault(r => r.Id == recurringId);
            if (recurring is null)
                return;

            var rewound = false;
            if (editedBookingDate is { } edited && recurring.PriceCheckedUntil is { } wm && edited.Date <= wm.Date)
            {
                recurring.PriceCheckedUntil = edited.Date.AddDays(-1);
                rewound = true;
            }

            var bookings = await LoadBookingsAsync(today, PriceChangeDetector.LookbackMonthsFor(recurring));
            if (!await TryApplyAsync(recurring, bookings, today, cancellationToken) && rewound)
                await recurringTransactionRepository.SaveRecurringTransactionAsync(recurring);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger?.LogWarning(ex, "Preiserkennung für Dauerauftrag {Id} fehlgeschlagen", recurringId);
        }
    }

    private Task<List<Transaction>> LoadBookingsAsync(DateTime today, int lookbackMonths) =>
        transactionRepository.GetTransactionsAsync(
            today.AddMonths(-lookbackMonths).AddDays(-1),
            today.AddDays(1).AddTicks(-1));

    private async Task<bool> TryApplyAsync(
        RecurringTransaction recurring, List<Transaction> bookings, DateTime today, CancellationToken cancellationToken)
    {
        try
        {
            var result = PriceChangeDetector.Detect(recurring, bookings, today);
            if (!result.HasChanges)
                return false;

            if (result.NewEntries.Count > 0)
                recurring.PriceHistory = recurring.PriceHistory.Concat(result.NewEntries).OrderBy(p => p.ValidFrom).ToList();
            recurring.PriceCheckedUntil = result.CheckedUntil;
            if (result.NewEntries.Count > 0)
                await SaveAsync(recurring, cancellationToken);
            else
                // Only the watermark moved. Without a new UpdatedAt this copy never wins over an edit made on
                // another device; the other devices move their own watermark.
                await recurringTransactionRepository.SaveRecurringTransactionAsync(recurring);
            return true;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger?.LogWarning(ex, "Preiserkennung für Dauerauftrag {Id} fehlgeschlagen", recurring.Id);
            return false;
        }
    }

    private async Task SaveAsync(RecurringTransaction recurring, CancellationToken cancellationToken)
    {
        CloudSyncNotify.StampUpdatedAt(recurring);
        await recurringTransactionRepository.SaveRecurringTransactionAsync(recurring);
        await CloudSyncNotify.NotifyUpsertAsync(
            cloudSyncOrchestrator, SyncEntityType.RecurringTransaction, recurring.Id, cancellationToken);
    }
}
