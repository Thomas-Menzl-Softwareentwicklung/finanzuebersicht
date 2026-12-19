using System.Collections.ObjectModel;
using System.Globalization;

namespace Finanzuebersicht.Presentation;

/// <summary>
/// Name filter for the list pages (categories, accounts, standing orders, savings goals; #395).
/// Ignores case and accents, so "cafe" finds "Café".
/// </summary>
public static class ListSearch
{
    private const CompareOptions Options = CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace;

    public static bool IsActive(string? query) => !string.IsNullOrWhiteSpace(query);

    public static bool Matches(string? query, params string?[] fields)
    {
        if (!IsActive(query))
            return true;

        var needle = query!.Trim();
        var compare = CultureInfo.CurrentCulture.CompareInfo;
        return fields.Any(f => !string.IsNullOrEmpty(f) && compare.IndexOf(f, needle, Options) >= 0);
    }

    /// <summary>The full list when no query is set, else the items whose fields match.</summary>
    public static ObservableCollection<T> Filter<T>(IEnumerable<T> items, string? query, Func<T, string?[]> fields)
        => IsActive(query)
            ? new ObservableCollection<T>(items.Where(item => Matches(query, fields(item))))
            : new ObservableCollection<T>(items);
}
