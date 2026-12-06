using Finanzuebersicht.Charts;
using Finanzuebersicht.Helpers;
using Finanzuebersicht.Navigation;
using Finanzuebersicht.Presentation.Services;
using Finanzuebersicht.Resources.Strings;
using Finanzuebersicht.Services;
using Finanzuebersicht.ViewModels;
using System.ComponentModel;

namespace Finanzuebersicht.Views;

public partial class DashboardPage : ContentPage
{
    private readonly DashboardViewModel _vm;
    private readonly IOnboardingCoordinator _onboardingCoordinator;
    private readonly INavigationService _navigationService;
    private readonly IAppEvents _appEvents;
    private readonly DonutChartDrawable _monthDonut = new() { ShowLegend = false };
    private readonly BarChartDrawable _yearBar = new();
    private readonly DonutChartDrawable _yearDonut = new() { ShowLegend = false };
    private bool _onboardingChecked;

    public DashboardPage(
        DashboardViewModel viewModel,
        IOnboardingCoordinator onboardingCoordinator,
        INavigationService navigationService,
        IAppEvents appEvents)
    {
        InitializeComponent();
        BindingContext = viewModel;
        _vm = viewModel;
        _onboardingCoordinator = onboardingCoordinator;
        _navigationService = navigationService;
        _appEvents = appEvents;

        AttachDesktopToolbar();

        MonthDonutChart.Drawable = _monthDonut;
        YearBarChart.Drawable = _yearBar;
        YearDonutChart.Drawable = _yearDonut;

        _monthDonut.Items = _vm.KategorieAusgaben;
        _yearBar.Months = _vm.JahrMonate;
        _yearBar.CurrentMonth = _vm.IsYearView ? 0 : _vm.AktuellerMonat.Month;
        _yearBar.MonthlyBudgetTotal = _vm.JahrBudgetTotal;
        _yearBar.ForecastMonth = _vm.ForecastBarMonth;
        _yearBar.ForecastValue = _vm.ForecastBarValue;
        _yearDonut.Items = _vm.JahrKategorien;
        UpdateDonutCenterTexts();

        _vm.PropertyChanged += OnViewModelPropertyChanged;
    }

    void AttachDesktopToolbar()
    {
        DesktopChrome.AttachPageActions(this, () =>
        {
            var loc = LocalizationResourceManager.Current;
            return (
                loc[ResourceKeys.Menu_Aktionen],
                [
                    new DesktopChrome.DesktopAction(loc[ResourceKeys.Btn_Aktualisieren], _vm.LoadDashboardCommand, "R"),
                    new DesktopChrome.DesktopAction(loc[ResourceKeys.Btn_SchnellAusgabe], _vm.QuickCaptureCommand, "N")
                ]);
        });
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        DesktopChrome.PublishPageActions(this);
        if (BindingContext is DashboardViewModel vm)
            vm.LoadDashboardCommand.Execute(null);

        if (!_onboardingChecked)
        {
            _onboardingChecked = true;
            if (await _onboardingCoordinator.ShouldShowOnboardingAsync())
                await _navigationService.GoToAsync(Routes.Onboarding);
        }

        MainThread.BeginInvokeOnMainThread(() =>
        {
            MonthDonutChart.Invalidate();
            YearDonutChart.Invalidate();
            YearBarChart.Invalidate();
            TrendView.Invalidate();
        });

        _appEvents.DataChanged += OnAppDataChanged;
        _appEvents.LanguageChanged += OnLanguageChanged;
        if (Microsoft.Maui.Controls.Application.Current is { } app)
            app.RequestedThemeChanged += OnRequestedThemeChanged;
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        _appEvents.DataChanged -= OnAppDataChanged;
        _appEvents.LanguageChanged -= OnLanguageChanged;
        if (Microsoft.Maui.Controls.Application.Current is { } app)
            app.RequestedThemeChanged -= OnRequestedThemeChanged;
    }

    /// <summary>Diagramme zeichnen bei einem Wechsel hell/dunkel nicht von selbst neu.</summary>
    private void OnRequestedThemeChanged(object? sender, AppThemeChangedEventArgs e)
        => MainThread.BeginInvokeOnMainThread(() =>
        {
            MonthDonutChart.Invalidate();
            YearDonutChart.Invalidate();
            YearBarChart.Invalidate();
        });

    /// <summary>Gesamtbetrag in der Donut-Mitte, wie im Entwurf („2.214 € ausgegeben“).</summary>
    private void UpdateDonutCenterTexts()
    {
        var spent = LocalizationResourceManager.Current[ResourceKeys.Lbl_Ausgegeben];
        var culture = Finanzuebersicht.Core.Services.CurrencyCulture.Instance;
        _monthDonut.CenterText = _vm.GesamtAusgaben.ToString("C0", culture);
        _monthDonut.CenterSubText = spent;
        _yearDonut.CenterText = _vm.JahrGesamtAusgaben.ToString("C0", culture);
        _yearDonut.CenterSubText = spent;
    }

    private void OnLanguageChanged()
    {
        UpdateDonutCenterTexts();
        _vm.LoadDashboardCommand.Execute(null);
        if (BindingContext is ILocalizableViewModel locVm)
            locVm.RefreshLocalizedStrings();
        DesktopChrome.RefreshPageActions(this);
    }

    private void OnAppDataChanged()
    {
        if (BindingContext is DashboardViewModel vm)
            _ = vm.LoadDashboardCommand.ExecuteAsync(null);
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(DashboardViewModel.GesamtAusgaben):
            case nameof(DashboardViewModel.JahrGesamtAusgaben):
                UpdateDonutCenterTexts();
                MainThread.BeginInvokeOnMainThread(() =>
                {
                    MonthDonutChart.Invalidate();
                    YearDonutChart.Invalidate();
                });
                break;
            case nameof(DashboardViewModel.KategorieAusgaben):
                UpdateDonutCenterTexts();
                _monthDonut.Items = _vm.KategorieAusgaben;
                MainThread.BeginInvokeOnMainThread(() => MonthDonutChart.Invalidate());
                break;
            case nameof(DashboardViewModel.JahrMonate):
                _yearBar.Months = _vm.JahrMonate;
                _yearBar.CurrentMonth = _vm.IsYearView ? 0 : _vm.AktuellerMonat.Month;
                MainThread.BeginInvokeOnMainThread(() => YearBarChart.Invalidate());
                break;
            case nameof(DashboardViewModel.JahrKategorien):
                UpdateDonutCenterTexts();
                _yearDonut.Items = _vm.JahrKategorien;
                MainThread.BeginInvokeOnMainThread(() => YearDonutChart.Invalidate());
                break;
            case nameof(DashboardViewModel.JahrBudgetTotal):
                _yearBar.MonthlyBudgetTotal = _vm.JahrBudgetTotal;
                MainThread.BeginInvokeOnMainThread(() => YearBarChart.Invalidate());
                break;
            case nameof(DashboardViewModel.ForecastBarMonth):
            case nameof(DashboardViewModel.ForecastBarValue):
                _yearBar.ForecastMonth = _vm.ForecastBarMonth;
                _yearBar.ForecastValue = _vm.ForecastBarValue;
                MainThread.BeginInvokeOnMainThread(() => YearBarChart.Invalidate());
                break;
        }
    }
}
