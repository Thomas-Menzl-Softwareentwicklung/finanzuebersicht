using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Finanzuebersicht.Core.Licensing;
using Finanzuebersicht.Presentation.Services;
using Finanzuebersicht.Resources.Strings;

namespace Finanzuebersicht.ViewModels;

/// <summary>One line in the Pro overview. <see cref="IconSource"/> is an image file name.</summary>
public sealed record ProFeatureItem(string Title, string Subtitle, string IconSource);

/// <summary>
/// Sheet listing every Pro feature with the StoreKit price and a purchase button (1.28: replaces "requires Pro" alerts).
/// </summary>
public sealed partial class ProOverviewViewModel : ObservableObject
{
    private readonly ILicenseService _licenseService;
    private readonly IStoreBillingService _billingService;
    private readonly LicenseBillingCoordinator _billingCoordinator;
    private readonly ILocalizationService _loc;
    private string _price = string.Empty;

    public ProOverviewViewModel(
        ILicenseService licenseService,
        IStoreBillingService billingService,
        LicenseBillingCoordinator billingCoordinator,
        ILocalizationService localizationService)
    {
        _licenseService = licenseService;
        _billingService = billingService;
        _billingCoordinator = billingCoordinator;
        _loc = localizationService;
        Features = BuildFeatures();
        RefreshLicenseState();
    }

    public event EventHandler? CloseRequested;

    public IReadOnlyList<ProFeatureItem> Features { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasReason))]
    private string? reasonText;

    public bool HasReason => !string.IsNullOrWhiteSpace(ReasonText);

    [ObservableProperty]
    private bool isOnboarding;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanBuy))]
    private bool hasPro;

    [ObservableProperty]
    private bool isBusy;

    public bool CanBuy => _licenseService.Channel == DistributionChannel.Store
        && _billingService.IsAvailable
        && !HasPro;

    public bool ShowSyncNote => _licenseService.Channel == DistributionChannel.Store
        && _licenseService.IsCloudSyncImplemented;

    public string BuyButtonText => string.IsNullOrWhiteSpace(_price)
        ? _loc.GetString(ResourceKeys.Lic_BuyPro)
        : _loc.GetString(ResourceKeys.Pro_BuyWithPrice, _price);

    public void Configure(ProOverviewRequest request)
    {
        ReasonText = request.Reason;
        IsOnboarding = request.Source == ProOverviewSource.Onboarding;
        RefreshLicenseState();
    }

    [RelayCommand]
    private async Task Load()
    {
        if (!CanBuy)
            return;
        var prices = await _billingCoordinator.LoadProductPricesAsync();
        _price = prices.ProPriceLabel;
        OnPropertyChanged(nameof(BuyButtonText));
    }

    [RelayCommand]
    private Task Buy() =>
        _billingCoordinator.PurchaseProductAsync(
            LicenseProductIds.Pro,
            ResourceKeys.Lic_PurchaseSuccess,
            () => IsBusy,
            value => IsBusy = value,
            OnEntitlementsRefreshedAsync);

    [RelayCommand]
    private Task Restore() =>
        _billingCoordinator.RestorePurchasesAsync(
            () => IsBusy,
            value => IsBusy = value,
            OnEntitlementsRefreshedAsync);

    [RelayCommand]
    private void Close() => CloseRequested?.Invoke(this, EventArgs.Empty);

    private Task OnEntitlementsRefreshedAsync()
    {
        RefreshLicenseState();
        if (HasPro)
            Close();
        return Task.CompletedTask;
    }

    private void RefreshLicenseState()
    {
        HasPro = _licenseService.HasPro;
        OnPropertyChanged(nameof(CanBuy));
        OnPropertyChanged(nameof(ShowSyncNote));
    }

    private IReadOnlyList<ProFeatureItem> BuildFeatures() =>
    [
        new(_loc.GetString(ResourceKeys.Pro_FeatureCashflow), _loc.GetString(ResourceKeys.Pro_FeatureCashflowSub), "pro_cashflow.png"),
        new(_loc.GetString(ResourceKeys.Pro_FeatureCsvImport), _loc.GetString(ResourceKeys.Pro_FeatureCsvImportSub), "pro_import.png"),
        new(_loc.GetString(ResourceKeys.Pro_FeatureQuickCapture), _loc.GetString(ResourceKeys.Pro_FeatureQuickCaptureSub), "pro_quick.png"),
        new(_loc.GetString(ResourceKeys.Pro_FeatureContracts), _loc.GetString(ResourceKeys.Pro_FeatureContractsSub), "pro_contracts.png"),
        new(_loc.GetString(ResourceKeys.Pro_FeatureFilteredExport), _loc.GetString(ResourceKeys.Pro_FeatureFilteredExportSub), "pro_export.png"),
        new(
            _loc.GetString(ResourceKeys.Pro_FeatureNoLimits),
            _loc.GetString(
                ResourceKeys.Pro_FeatureNoLimitsSub,
                FreeTierLimits.MaxAccounts,
                FreeTierLimits.MaxRecurringTransactions,
                FreeTierLimits.MaxSparZiele,
                FreeTierLimits.MaxTemplates),
            "pro_limits.png")
    ];
}
