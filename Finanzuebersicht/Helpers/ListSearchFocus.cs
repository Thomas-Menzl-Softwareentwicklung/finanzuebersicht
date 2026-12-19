#if IOS || MACCATALYST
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
    /// <summary>
    /// iPhone: the keyboard closes on „Suchen“ and as soon as the list scrolls, so the tab bar is
    /// reachable again (it otherwise stayed covered until another page took the focus).
    /// </summary>
    public static void AttachKeyboardDismiss(SearchBar searchBar, params ItemsView[] lists)
    {
        searchBar.SearchButtonPressed += (_, _) => Dismiss(searchBar);
#if IOS || MACCATALYST
        // „Suchen“ is greyed out by iOS while the field is empty; keep it usable so it always closes the keyboard.
        searchBar.HandlerChanged += (_, _) => KeepSearchKeyEnabled(searchBar);
        KeepSearchKeyEnabled(searchBar);
        // Like in iOS's own lists: dragging the list closes the keyboard (no-op on Mac). Only on a user drag,
        // so typing (which refilters the list) keeps the keyboard open.
        foreach (var list in lists)
        {
            list.HandlerChanged += (_, _) => SetDismissOnDrag(list);
            list.Loaded += (_, _) => SetDismissOnDrag(list);
            SetDismissOnDrag(list);
        }
#endif
    }

#if IOS || MACCATALYST
    static void KeepSearchKeyEnabled(SearchBar searchBar)
    {
        if (searchBar.Handler?.PlatformView is UIKit.UISearchBar native)
            native.SearchTextField.EnablesReturnKeyAutomatically = false;
    }

    static void SetDismissOnDrag(ItemsView list)
    {
        if (list.Handler?.PlatformView is not UIKit.UIView platform)
            return;
        if (FindScrollView(platform) is { } scrollView)
            scrollView.KeyboardDismissMode = UIKit.UIScrollViewKeyboardDismissMode.OnDrag;
    }

    static UIKit.UIScrollView? FindScrollView(UIKit.UIView root)
    {
        if (root is UIKit.UIScrollView scrollView)
            return scrollView;
        foreach (var child in root.Subviews)
        {
            if (FindScrollView(child) is { } found)
                return found;
        }
        return null;
    }
#endif

    /// <summary>Closes the keyboard of the search bar; the search text stays.</summary>
    public static void Dismiss(SearchBar searchBar)
    {
#if IOS || MACCATALYST
        // Native first: on iPhone IsFocused can already be false here (test 1.30.14), so Unfocus alone left
        // the keyboard open after „Suchen“.
        if (searchBar.Handler?.PlatformView is UIKit.UIView native)
            native.EndEditing(true);
#endif
        if (!searchBar.IsFocused)
            return;
        searchBar.Unfocus();
        _ = searchBar.HideSoftInputAsync(CancellationToken.None);
    }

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
