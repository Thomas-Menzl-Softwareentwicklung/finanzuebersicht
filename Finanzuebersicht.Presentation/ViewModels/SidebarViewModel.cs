using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Finanzuebersicht.Application.UseCases.Accounts;
using Finanzuebersicht.Core.Services;
using Finanzuebersicht.Navigation;
using Finanzuebersicht.Presentation.Services;
using Finanzuebersicht.Resources.Strings;
using Microsoft.Extensions.Logging;

namespace Finanzuebersicht.ViewModels;

/// <summary>
/// Mac sidebar (#354): main areas, accounts with balance, management and settings.
/// Hosted as Shell flyout content on desktop; navigation uses the same Shell routes as ⌘1–⌘5.
/// </summary>
public sealed partial class SidebarViewModel : ObservableObject
{
    private readonly INavigationService _navigationService;
    private readonly GetAccountBalancesUseCase _getAccountBalancesUseCase;
    private readonly ILocalizationService _loc;
    private readonly ILogger<SidebarViewModel>? _logger;
    private readonly AccountFilterState _accountFilter;
    private string _currentLocation = string.Empty;

    public SidebarViewModel(
        INavigationService navigationService,
        GetAccountBalancesUseCase getAccountBalancesUseCase,
        ILocalizationService localizationService,
        ILogger<SidebarViewModel>? logger = null,
        AccountFilterState? accountFilter = null)
    {
        _navigationService = navigationService;
        _getAccountBalancesUseCase = getAccountBalancesUseCase;
        _loc = localizationService;
        _logger = logger;
        _accountFilter = accountFilter ?? new AccountFilterState();
        _accountFilter.Changed += SyncAccountFilter;

        Sections =
        [
            new SidebarItem(ResourceKeys.Nav_Dashboard, Routes.DashboardTab, "dashboard.png"),
            new SidebarItem(ResourceKeys.Nav_Transaktionen, Routes.TransactionsTab, "transactions.png"),
            new SidebarItem(ResourceKeys.Nav_Planung, Routes.RecurringTransactionsTab, "recurring.png"),
            new SidebarItem(ResourceKeys.Nav_SparZiele, Routes.SparZieleTab, "savings.png"),
        ];
        FooterItems =
        [
            new SidebarItem(ResourceKeys.Nav_Verwaltung, Routes.CategoriesTab, "categories.png"),
            new SidebarItem(ResourceKeys.Nav_Einstellungen, Routes.Settings, "settings.png"),
        ];
        RefreshTitles();
    }

    public ObservableCollection<SidebarItem> Sections { get; }

    public ObservableCollection<SidebarItem> FooterItems { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasAccounts))]
    [NotifyPropertyChangedFor(nameof(ShowAccounts))]
    private ObservableCollection<SidebarAccount> accounts = [];

    /// <summary>Collapsed sidebar: icons only, no titles and no account list (⌃⌘S or the chevron).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsExpanded))]
    [NotifyPropertyChangedFor(nameof(ShowAccounts))]
    [NotifyPropertyChangedFor(nameof(ToggleGlyph))]
    [NotifyPropertyChangedFor(nameof(ToggleDescription))]
    private bool isCompact;

    public bool IsExpanded => !IsCompact;

    public bool ShowAccounts => HasAccounts && !IsCompact;

    public string ToggleGlyph => IsCompact ? "›" : "‹";

    public string ToggleDescription => _loc.GetString(IsCompact ? ResourceKeys.A11y_SeitenleisteAusklappen : ResourceKeys.A11y_SeitenleisteEinklappen);

    [RelayCommand]
    private void ToggleCompact() => IsCompact = !IsCompact;

    [ObservableProperty]
    private string gesamtSaldoText = string.Empty;

    public bool HasAccounts => Accounts.Count > 0;

    public string AccountsHeader => _loc.GetString(ResourceKeys.Lbl_Konten);

    public string GesamtSaldoLabel => _loc.GetString(ResourceKeys.Lbl_Gesamtsaldo);

    /// <summary>Loads active accounts with their balance. Archived accounts are left out.</summary>
    [RelayCommand]
    public async Task LoadAsync()
    {
        try
        {
            var balances = await _getAccountBalancesUseCase.ExecuteAsync();
            var culture = CurrencyCulture.Instance;
            var active = balances.Where(b => !b.IsArchived).ToList();

            Accounts = new ObservableCollection<SidebarAccount>(active.Select(b =>
                new SidebarAccount(b.AccountId, b.AccountName, b.Saldo, b.Saldo.ToString("C", culture))));
            SyncAccountFilter();
            GesamtSaldoText = active.Sum(b => b.Saldo).ToString("C", culture);
        }
        catch (Exception ex)
        {
            // Sidebar is secondary chrome: log, keep the last good state, never block the window.
            _logger?.LogError(ex, "SidebarViewModel: LoadAsync");
        }
    }

    [RelayCommand]
    private Task Navigate(SidebarItem? item)
    {
        if (item is null)
            return Task.CompletedTask;
        // Settings: like the toolbar gear, pop back from a subpage instead of doing nothing.
        if (item.Route == Routes.Settings)
        {
            var route = SettingsNavigation.RouteToOpenSettings(_currentLocation);
            return route is null ? Task.CompletedTask : _navigationService.GoToAsync(route);
        }
        // Pushed routes must not stack twice; tab routes ("//…") are idempotent.
        if (!item.Route.StartsWith("//", StringComparison.Ordinal) && item.IsSelected)
            return Task.CompletedTask;
        return _navigationService.GoToAsync(item.Route);
    }

    /// <summary>
    /// Account click: adds the account to the transactions filter (month view) or removes it again.
    /// Several accounts can be combined; none selected means all accounts.
    /// </summary>
    [RelayCommand]
    private Task FilterByAccount(SidebarAccount? account)
    {
        if (account is null)
            return Task.CompletedTask;
        _accountFilter.Toggle(account.Id);
        return _navigationService.GoToAsync(Routes.TransactionsTab);
    }

    /// <summary>Total balance click: all accounts again.</summary>
    [RelayCommand]
    private Task ShowAllAccounts()
    {
        _accountFilter.Clear();
        return _navigationService.GoToAsync(Routes.TransactionsTab);
    }

    private void SyncAccountFilter()
    {
        foreach (var account in Accounts)
            account.IsFiltered = _accountFilter.Contains(account.Id);
    }

    /// <summary>Context menu: opens the account for editing.</summary>
    [RelayCommand]
    private Task OpenAccount(SidebarAccount? account)
    {
        if (account is null)
            return Task.CompletedTask;
        return _navigationService.GoToAsync(Routes.AccountDetail, new Dictionary<string, object>
        {
            [NavigationQueryKeys.AccountId] = account.Id
        });
    }

    /// <summary>Highlights the area that matches the Shell location (e.g. "//TransactionsPage/TransactionDetailPage").</summary>
    public void UpdateCurrentLocation(string? location)
    {
        _currentLocation = location ?? string.Empty;
        var items = Sections.Concat(FooterItems).ToList();
        // Deepest known segment wins: "//DashboardPage/SettingsPage" highlights Settings only.
        var match = _currentLocation
            .Split('/', StringSplitOptions.RemoveEmptyEntries)
            .Reverse()
            .Select(segment => items.FirstOrDefault(i => string.Equals(i.PageName, segment, StringComparison.Ordinal)))
            .FirstOrDefault(i => i is not null);
        foreach (var item in items)
            item.IsSelected = ReferenceEquals(item, match);
    }

    /// <summary>Re-reads localized titles after a language change.</summary>
    public void RefreshTitles()
    {
        foreach (var item in Sections.Concat(FooterItems))
            item.Title = _loc.GetString(item.TitleKey);
        OnPropertyChanged(nameof(AccountsHeader));
        OnPropertyChanged(nameof(GesamtSaldoLabel));
        OnPropertyChanged(nameof(ToggleDescription));
    }
}

public sealed partial class SidebarItem(string titleKey, string route, string icon) : ObservableObject
{
    public string TitleKey { get; } = titleKey;
    public string Route { get; } = route;
    public string Icon { get; } = icon;

    /// <summary>Last route segment without the Shell "//" prefix, e.g. "TransactionsPage".</summary>
    public string PageName { get; } = route.TrimStart('/');

    [ObservableProperty]
    private string title = string.Empty;

    [ObservableProperty]
    private bool isSelected;
}

public sealed partial class SidebarAccount(string id, string name, decimal saldo, string saldoText) : ObservableObject
{
    public string Id { get; } = id;
    public string Name { get; } = name;
    public decimal Saldo { get; } = saldo;
    public string SaldoText { get; } = saldoText;
    public bool IsNegative => Saldo < 0;

    /// <summary>Transactions are currently filtered to this account.</summary>
    [ObservableProperty]
    private bool isFiltered;
}
