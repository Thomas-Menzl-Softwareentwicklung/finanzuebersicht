using System.Collections;
using System.Collections.Specialized;
using Finanzuebersicht.ViewModels;

namespace Finanzuebersicht.Controls;

/// <summary>Horizontal bar split by <see cref="FixedCostSegment.Share"/>, one colored part per segment.</summary>
public class ShareBar : ContentView
{
    public static readonly BindableProperty SegmentsProperty =
        BindableProperty.Create(nameof(Segments), typeof(IEnumerable), typeof(ShareBar),
            propertyChanged: (bindable, oldValue, newValue) => ((ShareBar)bindable).OnSegmentsChanged(oldValue, newValue));

    private readonly Grid _grid = new() { ColumnSpacing = 2 };

    public ShareBar()
    {
        HeightRequest = 10;
        Content = new Border
        {
            StrokeThickness = 0,
            StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 5 },
            Content = _grid
        };
        AutomationProperties.SetIsInAccessibleTree(this, false);
    }

    public IEnumerable? Segments
    {
        get => (IEnumerable?)GetValue(SegmentsProperty);
        set => SetValue(SegmentsProperty, value);
    }

    private void OnSegmentsChanged(object? oldValue, object? newValue)
    {
        if (oldValue is INotifyCollectionChanged oldCollection)
            oldCollection.CollectionChanged -= OnCollectionChanged;
        if (newValue is INotifyCollectionChanged newCollection)
            newCollection.CollectionChanged += OnCollectionChanged;
        Rebuild();
    }

    private void OnCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e) => Rebuild();

    private void Rebuild()
    {
        _grid.Children.Clear();
        _grid.ColumnDefinitions.Clear();
        var column = 0;
        foreach (var segment in Segments?.OfType<FixedCostSegment>() ?? [])
        {
            if (segment.Share <= 0) continue;
            _grid.ColumnDefinitions.Add(new ColumnDefinition(new GridLength((double)segment.Share, GridUnitType.Star)));
            var part = new BoxView { Color = Color.TryParse(segment.Color, out var c) ? c : Colors.Gray };
            _grid.Add(part, column++);
        }
    }
}
