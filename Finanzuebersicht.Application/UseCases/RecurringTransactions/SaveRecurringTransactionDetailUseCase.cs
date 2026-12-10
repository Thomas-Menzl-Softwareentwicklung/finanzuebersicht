using Finanzuebersicht.Application.Results;
using Finanzuebersicht.Application.UseCases.Sync;
using Finanzuebersicht.Core.Licensing;
using Finanzuebersicht.Core.Services;
using Finanzuebersicht.Core.Sync;
using Finanzuebersicht.Models;

namespace Finanzuebersicht.Application.UseCases.RecurringTransactions;

public class SaveRecurringTransactionDetailUseCase(
    IRecurringTransactionRepository recurringTransactionRepository,
    IRecurringGenerationService recurringGenerationService,
    IAccountRepository accountRepository,
    ILicenseService? licenseService = null,
    ICloudSyncOrchestrator? cloudSyncOrchestrator = null,
    IClock? clock = null)
{
    private readonly IClock _clock = clock ?? SystemClock.Instance;
    private readonly IRecurringTransactionRepository _recurringTransactionRepository = recurringTransactionRepository;
    private readonly IRecurringGenerationService _recurringGenerationService = recurringGenerationService;
    private readonly IAccountRepository _accountRepository = accountRepository;
    private readonly ILicenseService _licenseService = licenseService ?? UnrestrictedLicenseService.Instance;
    private readonly ICloudSyncOrchestrator? _cloudSyncOrchestrator = cloudSyncOrchestrator;

    public async Task<UseCaseResult> ExecuteAsync(
        RecurringTransaction? existing,
        decimal betrag,
        string titel,
        string kategorieId,
        string? accountId,
        TransactionType typ,
        DateTime startdatum,
        DateTime? enddatum,
        bool aktiv,
        RecurrenceInterval interval = RecurrenceInterval.Monthly,
        int intervalFactor = 1,
        int reminderDaysBefore = 0,
        List<RecurringException>? exceptions = null,
        bool isVariableAmount = false,
        ContractTerms? contract = null,
        bool contractProvided = false,
        List<PriceChange>? priceHistory = null,
        CancellationToken cancellationToken = default)
    {
        // Contracts are Pro. Unchanged data (e.g. after a refund or synced from another device) always passes,
        // so saving without Pro never drops or blocks existing contract details.
        if (contractProvided && contract != null && !SameTerms(contract, existing?.Contract))
            _licenseService.EnsureFeature(AppFeature.Contracts);

        if (existing == null)
        {
            var recurringItems = await _recurringTransactionRepository.GetRecurringTransactionsAsync() ?? [];
            _licenseService.EnsureCanCreate(LimitedResource.RecurringTransactions, recurringItems.Count);
        }

        if (!string.IsNullOrWhiteSpace(accountId))
        {
            var accounts = await _accountRepository.GetAccountsAsync();
            var account = accounts.FirstOrDefault(a => a.Id == accountId);
            if (account is null)
                return UseCaseResult.Fail(UseCaseErrorCode.AccountNotFound);
            if (account.IsArchived && (existing == null || existing.AccountId != accountId))
                return UseCaseResult.Fail(UseCaseErrorCode.AccountArchived);
        }

        var recurring = existing ?? new RecurringTransaction();
        var previousAmount = recurring.Betrag;
        var previousStart = recurring.Startdatum;
        // Editing the history (deleting entries) is Pro; Free keeps the stored history untouched.
        if (existing != null && priceHistory != null && _licenseService.HasPro)
            recurring.PriceHistory = priceHistory.Select(p => new PriceChange { ValidFrom = p.ValidFrom, Amount = p.Amount }).ToList();
        // Before the first booking (start today or later) a new amount is a correction, not a price change.
        if (existing != null && !isVariableAmount && !existing.IsVariableAmount && previousAmount != betrag
            && previousStart.Date < _clock.Today.Date)
            RecordAmountChange(recurring, previousAmount, previousStart, betrag, _clock.Today);
        recurring.Betrag = betrag;
        recurring.Titel = titel;
        recurring.KategorieId = kategorieId;
        recurring.AccountId = accountId;
        recurring.Typ = typ;
        recurring.Startdatum = startdatum;
        recurring.Enddatum = enddatum;
        recurring.Aktiv = aktiv;
        recurring.Interval = interval;
        recurring.IntervalFactor = intervalFactor;
        recurring.ReminderDaysBefore = reminderDaysBefore;
        recurring.IsVariableAmount = isVariableAmount;
        if (exceptions != null)
            recurring.Exceptions = exceptions;
        if (contractProvided)
            recurring.Contract = contract is null ? null : Copy(contract);
        CloudSyncNotify.StampUpdatedAt(recurring);

        await _recurringTransactionRepository.SaveRecurringTransactionAsync(recurring);
        await CloudSyncNotify.NotifyUpsertAsync(
            _cloudSyncOrchestrator,
            SyncEntityType.RecurringTransaction,
            recurring.Id,
            cancellationToken);
        await _recurringGenerationService.GeneratePendingRecurringTransactionsAsync(cancellationToken);

        return UseCaseResult.Ok();
    }

    /// <summary>Form change of a fixed amount (1.29): baseline with the old amount first, then the new one from today.</summary>
    private static void RecordAmountChange(RecurringTransaction recurring, decimal oldAmount, DateTime start, decimal newAmount, DateTime today)
    {
        var history = recurring.PriceHistory.OrderBy(p => p.ValidFrom).ToList();
        if (history.Count > 0 && history[^1].Amount == newAmount)
            return;
        if (history.Count == 0)
            history.Add(new PriceChange { ValidFrom = start.Date, Amount = oldAmount });
        history.RemoveAll(p => p.ValidFrom.Date == today.Date && history.Count > 1);
        history.Add(new PriceChange { ValidFrom = today.Date, Amount = newAmount });
        recurring.PriceHistory = history;
    }

    private static bool SameTerms(ContractTerms a, ContractTerms? b) =>
        b != null
        && a.MinimumTermEnd.Date == b.MinimumTermEnd.Date
        && a.NoticePeriod == b.NoticePeriod
        && a.NoticePeriodUnit == b.NoticePeriodUnit
        && a.RenewalMonths == b.RenewalMonths
        && a.CancellationReminderDays == b.CancellationReminderDays;

    private static ContractTerms Copy(ContractTerms c) => new()
    {
        MinimumTermEnd = c.MinimumTermEnd,
        NoticePeriod = c.NoticePeriod,
        NoticePeriodUnit = c.NoticePeriodUnit,
        RenewalMonths = c.RenewalMonths,
        CancellationReminderDays = c.CancellationReminderDays
    };
}
