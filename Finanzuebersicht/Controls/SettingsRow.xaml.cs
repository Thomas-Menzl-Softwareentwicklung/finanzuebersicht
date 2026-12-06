using System.Windows.Input;

namespace Finanzuebersicht.Controls;

/// <summary>One tappable row of the settings overview: title, optional badge, current value, chevron.</summary>
public partial class SettingsRow : ContentView
{
    public static readonly BindableProperty TitleProperty =
        BindableProperty.Create(nameof(Title), typeof(string), typeof(SettingsRow), string.Empty, propertyChanged: OnTextChanged);

    public static readonly BindableProperty ValueProperty =
        BindableProperty.Create(nameof(Value), typeof(string), typeof(SettingsRow), string.Empty, propertyChanged: OnTextChanged);

    public static readonly BindableProperty BadgeProperty =
        BindableProperty.Create(nameof(Badge), typeof(string), typeof(SettingsRow), string.Empty, propertyChanged: OnTextChanged);

    public static readonly BindableProperty CommandProperty =
        BindableProperty.Create(nameof(Command), typeof(ICommand), typeof(SettingsRow));

    public static readonly BindableProperty ShowChevronProperty =
        BindableProperty.Create(nameof(ShowChevron), typeof(bool), typeof(SettingsRow), true);

    public string Title { get => (string)GetValue(TitleProperty); set => SetValue(TitleProperty, value); }
    public string Value { get => (string)GetValue(ValueProperty); set => SetValue(ValueProperty, value); }
    public string Badge { get => (string)GetValue(BadgeProperty); set => SetValue(BadgeProperty, value); }
    public ICommand? Command { get => (ICommand?)GetValue(CommandProperty); set => SetValue(CommandProperty, value); }
    public bool ShowChevron { get => (bool)GetValue(ShowChevronProperty); set => SetValue(ShowChevronProperty, value); }

    public bool HasBadge => !string.IsNullOrWhiteSpace(Badge);

    public string AccessibilityText => string.Join(", ",
        new[] { Title, Badge, Value }.Where(part => !string.IsNullOrWhiteSpace(part)));

    public SettingsRow()
    {
        InitializeComponent();
    }

    private static void OnTextChanged(BindableObject bindable, object oldValue, object newValue)
    {
        var row = (SettingsRow)bindable;
        row.OnPropertyChanged(nameof(HasBadge));
        row.OnPropertyChanged(nameof(AccessibilityText));
    }
}
