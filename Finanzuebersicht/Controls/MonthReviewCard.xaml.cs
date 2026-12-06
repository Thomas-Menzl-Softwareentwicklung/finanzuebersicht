using Finanzuebersicht.Presentation.Services;
using Finanzuebersicht.ViewModels;
using Microsoft.Extensions.DependencyInjection;

namespace Finanzuebersicht.Controls;

/// <summary>
/// Monthly review entry on the dashboard. Bind <see cref="Month"/> to the dashboard's selected month;
/// the card resolves its own view model and refreshes whenever the hosting page appears or data changes.
/// </summary>
public partial class MonthReviewCard : ContentView
{
    public static readonly BindableProperty MonthProperty =
        BindableProperty.Create(nameof(Month), typeof(DateTime), typeof(MonthReviewCard), default(DateTime),
            propertyChanged: (b, _, n) => ((MonthReviewCard)b).OnMonthChanged((DateTime)n));

    private MonthReviewCardViewModel? _viewModel;
    private Page? _page;
    private IAppEvents? _appEvents;

    public MonthReviewCard()
    {
        InitializeComponent();
    }

    public DateTime Month
    {
        get => (DateTime)GetValue(MonthProperty);
        set => SetValue(MonthProperty, value);
    }

    protected override void OnHandlerChanged()
    {
        base.OnHandlerChanged();
        if (Handler?.MauiContext?.Services is not { } services || _viewModel is not null)
            return;

        _viewModel = services.GetRequiredService<MonthReviewCardViewModel>();
        _viewModel.Month = Month;
        // The card's own context; Month keeps coming from the dashboard binding on this control.
        Root.BindingContext = _viewModel;

        _appEvents = services.GetService<IAppEvents>();
        if (_appEvents is not null)
        {
            _appEvents.DataChanged += OnDataChanged;
            _appEvents.LanguageChanged += OnLanguageChanged;
        }

        _page = FindPage();
        if (_page is not null)
            _page.Appearing += OnPageAppearing;

        _ = RefreshAsync();
    }

    private void OnMonthChanged(DateTime month)
    {
        if (_viewModel is not null)
            _viewModel.Month = month;
    }

    private void OnPageAppearing(object? sender, EventArgs e) => _ = RefreshAsync();

    private void OnDataChanged() => MainThread.BeginInvokeOnMainThread(() => _ = RefreshAsync());

    private void OnLanguageChanged() => MainThread.BeginInvokeOnMainThread(() => _viewModel?.RefreshLocalizedStrings());

    private async Task RefreshAsync()
    {
        try
        {
            if (_viewModel is not null)
                await _viewModel.RefreshAsync();
        }
        catch (Exception ex)
        {
            Finanzuebersicht.Services.CrashLog.Write("MonthReviewCard refresh failed", ex);
        }
    }

    private Page? FindPage()
    {
        Element? element = this;
        while (element is not null and not Page)
            element = element.Parent;
        return element as Page;
    }
}
