using System.ComponentModel;
using Finanzuebersicht.Charts;
using Finanzuebersicht.ViewModels;

namespace Finanzuebersicht.Controls;

public partial class DashboardTrendView : ContentView
{
    private readonly IncomeExpenseBarChartDrawable _chart = new();
    private DashboardTrendViewModel? _vm;

    public DashboardTrendView()
    {
        InitializeComponent();
        TrendChart.Drawable = _chart;
    }

    protected override void OnBindingContextChanged()
    {
        base.OnBindingContextChanged();

        if (_vm != null)
            _vm.PropertyChanged -= OnViewModelPropertyChanged;

        _vm = BindingContext as DashboardTrendViewModel;
        if (_vm != null)
            _vm.PropertyChanged += OnViewModelPropertyChanged;

        UpdateChart();
    }

    /// <summary>Neu zeichnen, z. B. nach Theme-Wechsel oder wenn die Seite wieder erscheint.</summary>
    public void Invalidate() => MainThread.BeginInvokeOnMainThread(() => TrendChart.Invalidate());

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(DashboardTrendViewModel.Bars))
            UpdateChart();
    }

    private void UpdateChart()
    {
        _chart.Months = _vm?.Bars ?? [];
        Invalidate();
    }
}
