namespace Finanzuebersicht.Presentation.Services;

/// <summary>
/// Account filter shared by the Mac sidebar and the transactions month view:
/// clicking an account in the sidebar sets it, the chip above the list clears it.
/// </summary>
public sealed class AccountFilterState
{
    public string? AccountId { get; private set; }

    public event Action? Changed;

    public void Set(string? accountId)
    {
        if (string.IsNullOrWhiteSpace(accountId))
            accountId = null;
        if (accountId == AccountId)
            return;
        AccountId = accountId;
        Changed?.Invoke();
    }

    /// <summary>Same account again clears the filter, another account replaces it.</summary>
    public void Toggle(string accountId) => Set(accountId == AccountId ? null : accountId);
}
