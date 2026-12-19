using Finanzuebersicht.Core.Licensing;
using Finanzuebersicht.Presentation.Services;
using Finanzuebersicht.Resources.Strings;
using Finanzuebersicht.ViewModels;

namespace Finanzuebersicht.Tests.ViewModels.Pro;

public class ProOverviewViewModelTests
{
    [Fact]
    public void Features_ListProFunctions()
    {
        var sut = CreateSut(out _, out _);

        Assert.Equal(
            new[] { ResourceKeys.Pro_FeatureCashflow, ResourceKeys.Pro_FeatureCsvImport, ResourceKeys.Pro_FeatureQuickCapture, ResourceKeys.Pro_FeatureContracts, ResourceKeys.Pro_FeatureFilteredExport, ResourceKeys.Pro_FeatureNoLimits },
            sut.Features.Select(f => f.Title));
        Assert.Equal(ResourceKeys.Pro_FeatureContractsSub, sut.Features[3].Subtitle);
        Assert.Equal("pro_contracts.png", sut.Features[3].IconSource);
        Assert.Equal("pro_export.png", sut.Features[4].IconSource);
        Assert.Equal($"{ResourceKeys.Pro_FeatureNoLimitsSub} 3 8 1 3", sut.Features[5].Subtitle);
    }

    [Fact]
    public void FeatureIcons_ExistAndAreTintedForLightAndDark()
    {
        var images = Path.Combine(FindRepositoryRoot(), "Finanzuebersicht", "Resources", "Images");
        foreach (var feature in CreateSut(out _, out _).Features)
        {
            var svg = Path.Combine(images, Path.ChangeExtension(feature.IconSource, ".svg"));
            Assert.True(File.Exists(svg), svg);
            var content = File.ReadAllText(svg);
            Assert.DoesNotContain("#FFFFFF", content, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("\"#000\"", content);
            Assert.DoesNotContain("currentColor", content);
        }
    }

    private static string FindRepositoryRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Finanzuebersicht.slnx")))
            dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("Repository root not found");
    }

    [Fact]
    public async Task BuyButtonText_WithPrice_ShowsPrice()
    {
        var sut = CreateSut(out _, out _, price: "4,99 €");

        await sut.LoadCommand.ExecuteAsync(null);

        Assert.Equal($"{ResourceKeys.Pro_BuyWithPrice} 4,99 €", sut.BuyButtonText);
    }

    [Fact]
    public async Task BuyButtonText_WithoutPrice_HasNoDanglingSeparator()
    {
        var sut = CreateSut(out _, out _, price: "");

        await sut.LoadCommand.ExecuteAsync(null);

        Assert.Equal(ResourceKeys.Lic_BuyPro, sut.BuyButtonText);
    }

    [Fact]
    public void CanBuy_OnlyForStoreWithoutPro()
    {
        Assert.True(CreateSut(out _, out _).CanBuy);
        Assert.False(CreateSut(out _, out _, hasPro: true).CanBuy);
        Assert.False(CreateSut(out _, out _, channel: DistributionChannel.Direct).CanBuy);
        Assert.False(CreateSut(out _, out _, billingAvailable: false).CanBuy);
    }

    [Fact]
    public void HasPro_ReflectsLicense()
    {
        Assert.True(CreateSut(out _, out _, hasPro: true).HasPro);
        Assert.False(CreateSut(out _, out _).HasPro);
    }

    [Fact]
    public async Task Buy_Cancelled_KeepsSheetOpenWithoutAlert()
    {
        var sut = CreateSut(out var billing, out var dialog);
        billing.PurchaseAsync(LicenseProductIds.Pro, Arg.Any<CancellationToken>())
            .Returns(StorePurchaseResult.Cancelled(LicenseProductIds.Pro));
        var closed = false;
        sut.CloseRequested += (_, _) => closed = true;

        await sut.BuyCommand.ExecuteAsync(null);

        Assert.False(closed);
        await dialog.DidNotReceiveWithAnyArgs().ShowAlertAsync(default!, default!, default!);
    }

    [Fact]
    public async Task Buy_Success_RequestsClose()
    {
        var license = CreateLicense(DistributionChannel.Store, hasPro: false);
        var sut = CreateSut(out var billing, out _, license: license);
        billing.PurchaseAsync(LicenseProductIds.Pro, Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                license.HasPro.Returns(true);
                return StorePurchaseResult.Success(LicenseProductIds.Pro);
            });
        var closed = false;
        sut.CloseRequested += (_, _) => closed = true;

        await sut.BuyCommand.ExecuteAsync(null);

        Assert.True(closed);
        Assert.True(sut.HasPro);
    }

    [Fact]
    public void Close_RequestsClose()
    {
        var sut = CreateSut(out _, out _);
        var closed = false;
        sut.CloseRequested += (_, _) => closed = true;

        sut.CloseCommand.Execute(null);

        Assert.True(closed);
    }

    [Fact]
    public void Configure_SetsReasonAndOnboardingMode()
    {
        var sut = CreateSut(out _, out _);

        sut.Configure(new ProOverviewRequest(ProOverviewSource.Onboarding, "Grund"));

        Assert.True(sut.IsOnboarding);
        Assert.True(sut.HasReason);
        Assert.Equal("Grund", sut.ReasonText);

        sut.Configure(new ProOverviewRequest(ProOverviewSource.Settings));
        Assert.False(sut.IsOnboarding);
        Assert.False(sut.HasReason);
    }

    [Fact]
    public void ForLimit_Accounts_FormatsReason()
    {
        var request = ProOverviewRequest.ForLimit(LimitedResource.Accounts, 3, 3, CreateLocalization());

        Assert.Equal(ProOverviewSource.Gate, request.Source);
        Assert.Equal($"{ResourceKeys.Pro_ReasonLimitAccounts} 3 3", request.Reason);
    }

    [Theory]
    [InlineData(LimitedResource.RecurringTransactions, ResourceKeys.Pro_ReasonLimitRecurringTransactions)]
    [InlineData(LimitedResource.SparZiele, ResourceKeys.Pro_ReasonLimitSparZiele)]
    [InlineData(LimitedResource.Templates, ResourceKeys.Pro_ReasonLimitTemplates)]
    public void FromGate_Limit_UsesResourceSpecificReason(LimitedResource resource, string key)
    {
        var request = ProOverviewRequest.FromGate(new FeatureGateException(resource, 8, 8, "limit"), CreateLocalization());

        Assert.Equal($"{key} 8 8", request.Reason);
    }

    [Theory]
    [InlineData(AppFeature.Cashflow, ResourceKeys.Pro_FeatureCashflow)]
    [InlineData(AppFeature.CsvImport, ResourceKeys.Pro_FeatureCsvImport)]
    [InlineData(AppFeature.QuickExpenseCapture, ResourceKeys.Pro_FeatureQuickCapture)]
    [InlineData(AppFeature.Contracts, ResourceKeys.Pro_FeatureContracts)]
    [InlineData(AppFeature.FilteredExport, ResourceKeys.Pro_FeatureFilteredExport)]
    public void FromGate_Feature_NamesTheFeature(AppFeature feature, string titleKey)
    {
        var request = ProOverviewRequest.FromGate(new FeatureGateException(feature, "gated"), CreateLocalization());

        Assert.Equal($"{ResourceKeys.Pro_ReasonFeature} {titleKey}", request.Reason);
    }

    [Fact]
    public void ShowSyncNote_OnlyWhenStoreAndSyncImplemented()
    {
        Assert.True(CreateSut(out _, out _).ShowSyncNote);
        Assert.False(CreateSut(out _, out _, syncImplemented: false).ShowSyncNote);
        Assert.False(CreateSut(out _, out _, channel: DistributionChannel.Direct).ShowSyncNote);
    }

    private static ProOverviewViewModel CreateSut(
        out IStoreBillingService billing,
        out IDialogService dialog,
        DistributionChannel channel = DistributionChannel.Store,
        bool hasPro = false,
        bool billingAvailable = true,
        bool syncImplemented = true,
        string price = "4,99 €",
        ILicenseService? license = null)
    {
        license ??= CreateLicense(channel, hasPro, syncImplemented);
        billing = Substitute.For<IStoreBillingService>();
        billing.IsAvailable.Returns(billingAvailable);
        billing.InitializeAsync(Arg.Any<CancellationToken>()).Returns(true);
        billing.GetProductsAsync(Arg.Any<CancellationToken>()).Returns(new List<StoreProductInfo>
        {
            new() { Id = LicenseProductIds.Pro, LocalizedPrice = price }
        });
        billing.GetOwnedProductIdsAsync(Arg.Any<CancellationToken>()).Returns(new List<string>());
        dialog = Substitute.For<IDialogService>();
        var loc = CreateLocalization();
        var coordinator = new LicenseBillingCoordinator(
            billing,
            Substitute.For<ILicenseEntitlementStore>(),
            license,
            dialog,
            Substitute.For<IFeedbackService>(),
            loc);
        return new ProOverviewViewModel(license, billing, coordinator, loc);
    }

    private static ILicenseService CreateLicense(DistributionChannel channel, bool hasPro, bool syncImplemented = true)
    {
        var license = Substitute.For<ILicenseService>();
        license.Channel.Returns(channel);
        license.HasPro.Returns(hasPro);
        license.IsCloudSyncImplemented.Returns(syncImplemented);
        return license;
    }

    private static ILocalizationService CreateLocalization()
    {
        var loc = Substitute.For<ILocalizationService>();
        loc.GetString(Arg.Any<string>()).Returns(call => call.ArgAt<string>(0));
        loc.GetString(Arg.Any<string>(), Arg.Any<object[]>()).Returns(call =>
            call.ArgAt<string>(0) + " " + string.Join(" ", call.ArgAt<object[]>(1)));
        return loc;
    }
}
