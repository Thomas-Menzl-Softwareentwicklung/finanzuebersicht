using Finanzuebersicht.Application.UseCases.Dashboard;

namespace Finanzuebersicht.Application.UseCases.Widgets;

/// <summary>What the app passes into the widget snapshot besides the data.</summary>
public sealed record WidgetSnapshotOptions(string CurrencyCode, string LanguageCode, bool HasPro, bool HideOnLockScreen);

/// <summary>
/// Everything the home- and lock-screen widgets show, precomputed by the app: one <see cref="WidgetDay"/>
/// per remaining day of the month so the widget only picks today's entry and never calculates.
/// </summary>
public sealed record WidgetSnapshot
{
    /// <summary>Bump when the JSON shape changes incompatibly; the widget shows "open the app" for unknown versions.</summary>
    public const int CurrentSchemaVersion = 1;

    public int SchemaVersion { get; init; } = CurrentSchemaVersion;
    public DateTime GeneratedAt { get; init; }

    /// <summary>Last day covered by <see cref="Days"/> (month end).</summary>
    public DateTime ValidUntil { get; init; }

    public string CurrencyCode { get; init; } = string.Empty;
    public string LanguageCode { get; init; } = string.Empty;
    public bool HasPro { get; init; }
    public bool HideOnLockScreen { get; init; }
    public IReadOnlyList<WidgetDay> Days { get; init; } = [];
    public IReadOnlyList<WidgetGoal> Goals { get; init; } = [];

    /// <summary>Budgeted categories of the month, by name, for the widget's category picker.</summary>
    public IReadOnlyList<WidgetCategoryOption> Categories { get; init; } = [];
}

/// <summary>"Frei verfügbar" and pace as they will stand on <see cref="Date"/> if nothing else is booked.</summary>
public sealed record WidgetDay(
    DateTime Date,
    bool HasBudget,
    decimal FreeToSpend,
    decimal DailyAllowance,
    int RemainingDays,
    decimal SpentRatio,
    decimal ExpectedRatio,
    decimal PaceDifference,
    FreeToSpendPace Pace,
    IReadOnlyList<WidgetCategoryDay> Categories,
    WidgetFixedCost? NextFixedCost);

/// <summary>One budgeted category on a day; <see cref="SpentRatio"/> is the variable ratio of "Frei verfügbar".</summary>
public sealed record WidgetCategoryDay(string Id, string Name, decimal SpentRatio, FreeToSpendPace Pace);

/// <summary>Next unbooked recurring expense on or after the day; <see cref="Amount"/> is positive.</summary>
public sealed record WidgetFixedCost(string Title, DateTime Date, decimal Amount, int DaysUntil);

/// <summary>A savings goal with its progress as the app shows it (stored amount plus linked bookings).</summary>
public sealed record WidgetGoal(string Id, string Title, string Icon, decimal Target, decimal Current);

public sealed record WidgetCategoryOption(string Id, string Name);
