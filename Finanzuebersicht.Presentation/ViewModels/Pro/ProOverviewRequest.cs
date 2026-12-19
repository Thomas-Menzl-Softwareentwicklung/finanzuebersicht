using Finanzuebersicht.Core.Licensing;
using Finanzuebersicht.Presentation.Services;
using Finanzuebersicht.Resources.Strings;

namespace Finanzuebersicht.ViewModels;

/// <summary>Where the Pro overview sheet was opened from.</summary>
public enum ProOverviewSource
{
    Settings,
    Gate,
    Onboarding,
    /// <summary>Tap on a home- or lock-screen widget without Pro (<c>finanzuebersicht://pro</c>).</summary>
    Widget
}

/// <summary>Opens the Pro overview; <see cref="Reason"/> is an optional line naming what triggered it.</summary>
public sealed record ProOverviewRequest(ProOverviewSource Source, string? Reason = null)
{
    public static ProOverviewRequest ForFeature(AppFeature feature, ILocalizationService loc)
        => new(ProOverviewSource.Gate, loc.GetString(ResourceKeys.Pro_ReasonFeature, loc.GetString(FeatureTitleKey(feature))));

    public static ProOverviewRequest ForLimit(LimitedResource resource, int currentCount, int limit, ILocalizationService loc)
        => new(ProOverviewSource.Gate, loc.GetString(LimitReasonKey(resource), currentCount, limit));

    public static ProOverviewRequest FromGate(FeatureGateException exception, ILocalizationService loc)
    {
        if (exception.LimitedResource is { } resource)
            return ForLimit(resource, exception.CurrentCount ?? 0, exception.Limit ?? FreeTierLimits.GetMax(resource), loc);
        if (exception.Feature is { } feature)
            return ForFeature(feature, loc);
        return new ProOverviewRequest(ProOverviewSource.Gate);
    }

    internal static string FeatureTitleKey(AppFeature feature) => feature switch
    {
        AppFeature.Cashflow => ResourceKeys.Pro_FeatureCashflow,
        AppFeature.CsvImport => ResourceKeys.Pro_FeatureCsvImport,
        AppFeature.QuickExpenseCapture => ResourceKeys.Pro_FeatureQuickCapture,
        AppFeature.Contracts => ResourceKeys.Pro_FeatureContracts,
        AppFeature.FilteredExport => ResourceKeys.Pro_FeatureFilteredExport,
        _ => ResourceKeys.Pro_Title
    };

    private static string LimitReasonKey(LimitedResource resource) => resource switch
    {
        LimitedResource.Accounts => ResourceKeys.Pro_ReasonLimitAccounts,
        LimitedResource.RecurringTransactions => ResourceKeys.Pro_ReasonLimitRecurringTransactions,
        LimitedResource.SparZiele => ResourceKeys.Pro_ReasonLimitSparZiele,
        LimitedResource.Templates => ResourceKeys.Pro_ReasonLimitTemplates,
        _ => ResourceKeys.Pro_ReasonLimitAccounts
    };
}
