namespace Finanzuebersicht.Application.UseCases.Dashboard;

/// <summary>
/// How the variable spending of the current month compares with the share of the month that has passed.
/// </summary>
public enum FreeToSpendPace
{
    /// <summary>Spent noticeably less than the elapsed share of the variable budget.</summary>
    UnderPlan,

    /// <summary>Within one currency unit of the elapsed share.</summary>
    OnPlan,

    /// <summary>Spent more than the elapsed share, but money is still left.</summary>
    OverPlan,

    /// <summary>Nothing left: fixed costs and spending exceed the month's budgets.</summary>
    OverBudget
}

/// <summary>
/// Plan and spend of one budgeted category in the current month.
/// </summary>
public sealed record FreeToSpendCategory(
    string CategoryId,
    decimal Budget,
    decimal FixedCosts,
    decimal Spent,
    decimal FreeToSpend,
    decimal SpentRatio);

/// <summary>
/// "Frei verfügbar" and the budget pace for the month containing <see cref="Today"/>.
/// UI-free so the dashboard and the home-screen widget share it. All amounts are in the
/// app's single display currency; expenses are positive numbers.
/// </summary>
public sealed record FreeToSpendResult
{
    /// <summary>False when no category has a positive budget for this month; all amounts are then zero.</summary>
    public bool HasBudget { get; init; }

    public DateTime Today { get; init; }
    public DateTime MonthStart { get; init; }
    public DateTime MonthEnd { get; init; }

    /// <summary>1-based day of <see cref="Today"/> in its month.</summary>
    public int DayOfMonth { get; init; }
    public int DaysInMonth { get; init; }

    /// <summary>Days left in the month, today included (1 on the last day).</summary>
    public int RemainingDays { get; init; }

    /// <summary>Sum of this month's effective category budgets.</summary>
    public decimal BudgetTotal { get; init; }

    /// <summary>Recurring expenses in budgeted categories this month, booked or still open.</summary>
    public decimal FixedCosts { get; init; }

    /// <summary>Part of <see cref="FixedCosts"/> not booked yet.</summary>
    public decimal OpenFixedCosts { get; init; }

    /// <summary><see cref="BudgetTotal"/> minus <see cref="FixedCosts"/>; negative when fixed costs exceed the budgets.</summary>
    public decimal VariableBudget { get; init; }

    /// <summary>Booked expenses in budgeted categories that do not come from a recurring transaction.</summary>
    public decimal VariableSpent { get; init; }

    /// <summary><see cref="VariableBudget"/> minus <see cref="VariableSpent"/>; negative when overspent.</summary>
    public decimal FreeToSpend { get; init; }

    /// <summary>Positive part of <see cref="FreeToSpend"/> per remaining day (rounded to cents).</summary>
    public decimal DailyAllowance { get; init; }

    /// <summary>Share of the month that has passed, today included (0..1).</summary>
    public decimal ExpectedRatio { get; init; }

    /// <summary>What may have been spent by today if spending were even over the month (rounded to cents).</summary>
    public decimal ExpectedSpent { get; init; }

    /// <summary><see cref="VariableSpent"/> minus <see cref="ExpectedSpent"/>; positive = ahead of plan.</summary>
    public decimal PaceDifference { get; init; }

    /// <summary>Spent share of the variable budget (can exceed 1); 1 when the variable budget is zero or negative.</summary>
    public decimal SpentRatio { get; init; }

    public FreeToSpendPace Pace { get; init; }

    public IReadOnlyList<FreeToSpendCategory> Categories { get; init; } = [];
}
