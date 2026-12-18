using System.Globalization;

namespace Finanzuebersicht.Core.Sync;

/// <summary>
/// Deterministic transaction ids for auto-generated recurring instances (cross-device dedup).
/// </summary>
public static class RecurringInstanceIds
{
    public const string DateFormat = "yyyy-MM-dd";

    public static string For(string recurringId, DateTime instanceDate)
        => PrefixFor(recurringId) + instanceDate.Date.ToString(DateFormat, CultureInfo.InvariantCulture);

    /// <summary>Everything before the instance date.</summary>
    public static string PrefixFor(string recurringId) => $"rec:{recurringId}:";
}
