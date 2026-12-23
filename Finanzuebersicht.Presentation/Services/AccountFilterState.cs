namespace Finanzuebersicht.Presentation.Services;

/// <summary>
/// Account filter shared by the Mac sidebar, the dashboard account list and the transactions month view.
/// Each account click adds or removes that account; no account selected means all accounts.
/// Clicking the total balance or the ✕ on the chip clears the filter.
/// </summary>
public sealed class AccountFilterState
{
    private readonly HashSet<string> _accountIds = new(StringComparer.Ordinal);

    public IReadOnlyCollection<string> AccountIds => _accountIds;

    public bool IsActive => _accountIds.Count > 0;

    public bool Contains(string accountId) => _accountIds.Contains(accountId);

    public event Action? Changed;

    /// <summary>Adds the account to the filter, or removes it when it is already part of it.</summary>
    public void Toggle(string accountId)
    {
        if (string.IsNullOrWhiteSpace(accountId))
            return;
        if (!_accountIds.Remove(accountId))
            _accountIds.Add(accountId);
        Changed?.Invoke();
    }

    /// <summary>Only this account (tap on an account in the dashboard).</summary>
    public void ShowOnly(string accountId)
    {
        if (string.IsNullOrWhiteSpace(accountId))
            return;
        if (_accountIds.Count == 1 && _accountIds.Contains(accountId))
            return;
        _accountIds.Clear();
        _accountIds.Add(accountId);
        Changed?.Invoke();
    }

    /// <summary>Back to all accounts.</summary>
    public void Clear()
    {
        if (_accountIds.Count == 0)
            return;
        _accountIds.Clear();
        Changed?.Invoke();
    }
}
