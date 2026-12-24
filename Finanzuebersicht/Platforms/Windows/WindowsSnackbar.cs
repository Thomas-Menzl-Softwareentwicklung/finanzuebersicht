namespace Finanzuebersicht.WinUI;

// Inside the namespace so these win over the MAUI types from the implicit usings.
using Microsoft.UI;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;

/// <summary>
/// Short confirmation at the bottom of the window. The toolkit snackbar is a system notification
/// on Windows and throws in this app, because it needs a packaged (MSIX) app.
/// </summary>
internal static class WindowsSnackbar
{
    private const double BottomMargin = 24;

    private static Action? _closeCurrent;

    /// <summary>Call on the UI thread. Returns once the message is shown; a newer message replaces it.</summary>
    public static void Show(string message, string? actionText, Action? onAction, TimeSpan duration)
    {
        _closeCurrent?.Invoke();

        var window = Microsoft.Maui.Controls.Application.Current?.Windows.FirstOrDefault()?.Handler?.PlatformView as Window;
        if (window?.Content?.XamlRoot is not { } root)
            return;

        var text = new TextBlock
        {
            Text = message,
            TextWrapping = TextWrapping.Wrap,
            VerticalAlignment = VerticalAlignment.Center,
            Foreground = new SolidColorBrush(Colors.White)
        };
        AutomationProperties.SetLiveSetting(text, AutomationLiveSetting.Polite);

        var content = new Grid { ColumnSpacing = 16 };
        content.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        content.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        content.Children.Add(text);

        var toast = new Border
        {
            Child = content,
            MinHeight = 48,
            MaxWidth = 480,
            Padding = new Thickness(16, 8, 16, 8),
            CornerRadius = new CornerRadius(8),
            // Dark in both themes, so it stands out from the page.
            RequestedTheme = ElementTheme.Dark,
            Background = new SolidColorBrush(ColorHelper.FromArgb(0xFF, 0x3A, 0x3A, 0x3C)),
            // Hidden until its size is known and it can be placed.
            Opacity = 0
        };
        var popup = new Popup { XamlRoot = root, Child = toast };
        var timer = new DispatcherTimer { Interval = duration };

        void Place()
        {
            popup.HorizontalOffset = (root.Size.Width - toast.ActualWidth) / 2;
            popup.VerticalOffset = root.Size.Height - toast.ActualHeight - BottomMargin;
            toast.Opacity = 1;
        }

        void OnRootChanged(XamlRoot sender, XamlRootChangedEventArgs args) => Place();

        void Close()
        {
            timer.Stop();
            root.Changed -= OnRootChanged;
            popup.IsOpen = false;
            _closeCurrent = null;
        }

        if (!string.IsNullOrWhiteSpace(actionText) && onAction is not null)
        {
            var button = new Button
            {
                Content = actionText,
                Background = new SolidColorBrush(Colors.Transparent),
                BorderThickness = new Thickness(0),
                FontWeight = FontWeights.SemiBold
            };
            button.Click += (_, _) =>
            {
                Close();
                onAction();
            };
            Grid.SetColumn(button, 1);
            content.Children.Add(button);
        }

        toast.SizeChanged += (_, _) => Place();
        root.Changed += OnRootChanged;
        timer.Tick += (_, _) => Close();

        _closeCurrent = Close;
        popup.IsOpen = true;
        timer.Start();
        FrameworkElementAutomationPeer.CreatePeerForElement(text)?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
    }
}
