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
    private string _currentLocation = string.Empty;

    public SidebarViewModel(
        INavigationService navigationService,
        GetAccountBalancesUseCase getAccountBalancesUseCase,
        ILocalizationService localizationService,
        ILogger<SidebarViewModel>? logger = null)
    {
        _navigationService = navigationService;
        _getAccountBalancesUseCase = getAccountBalancesUseCase;
        _loc = localizationService;
        _logger = logger;

        Sections =
        [
            new SidebarItem(ResourceKeys.Nav_Dashboard, Routes.DashboardTab, "dashboard.png"),
            new SidebarItem(ResourceKeys.Nav_Transaktionen, Routes.TransactionsTab, "transactions.png"),
            new SidebarItem(ResourceKeys.Nav_Dauerauftraege, Routes.RecurringTransactionsTab, "recurring.png"),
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
    private ObservableCollection<SidebarAccount> accounts = [];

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
        // Pushed routes (Settings) must not stack twice; tab routes ("//…") are idempotent.
        if (!item.Route.StartsWith("//", StringComparison.Ordinal) && item.IsSelected)
            return Task.CompletedTask;
        return _navigationService.GoToAsync(item.Route);
    }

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

public sealed record SidebarAccount(string Id, string Name, decimal Saldo, string SaldoText)
{
    public bool IsNegative => Saldo < 0;
}
