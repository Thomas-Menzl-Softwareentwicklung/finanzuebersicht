#if MACCATALYST
using UIKit;
#endif

namespace Finanzuebersicht.Helpers;

/// <summary>A list page with its own search bar; ⌘F / „Suchen“ focuses it instead of the transaction search (#395).</summary>
public interface ISearchablePage
{
    /// <summary>Focuses the page's search bar. False when the page shows no search right now.</summary>
    bool FocusListSearch();
}

public static class ListSearchFocus
{
    public static void Focus(SearchBar searchBar)
    {
        searchBar.Focus();

#if MACCATALYST
        // MAUI SearchBar.Focus() often no-ops on Catalyst — activate the native field.
        if (searchBar.Handler?.PlatformView is UIView platform)
            FindFirstResponderTarget(platform)?.BecomeFirstResponder();
#endif
    }

#if MACCATALYST
    static UIView? FindFirstResponderTarget(UIView root)
    {
        if (root is UITextField or UISearchBar or UITextView)
            return root;

        foreach (var child in root.Subviews)
        {
            var found = FindFirstResponderTarget(child);
            if (found is not null)
                return found;
        }

        return null;
    }
#endif
}
