using System.Collections.ObjectModel;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Finanzuebersicht.Application.UseCases.Dashboard;
using Finanzuebersicht.Application.UseCases.RecurringTransactions;
using Finanzuebersicht.Application.UseCases.Transactions;
using Finanzuebersicht.Core.Constants;
using Finanzuebersicht.Core.Services;
using Finanzuebersicht.Models;
using Finanzuebersicht.Navigation;
using Finanzuebersicht.Presentation.Accessibility;
using Finanzuebersicht.Presentation;
using Finanzuebersicht.Presentation.Services;
using Finanzuebersicht.Resources.Strings;
using Microsoft.Extensions.Logging;

namespace Finanzuebersicht.ViewModels;
public partial class DashboardViewModel : MonthNavigationViewModel, ILocalizableViewModel, ICurrencyRefreshViewModel
{
    private readonly LoadDashboardMonthUseCase _loadDashboardMonthUseCase;
    private readonly LoadDashboardYearUseCase _loadDashboardYearUseCase;
    private readonly LoadForecastUseCase _loadForecastUseCase;
    private readonly DashboardDueRecurringCoordinator _dueRecurringCoordinator;
    private readonly DashboardCashflowPreviewCoordinator _cashflowCoordinator;
    private readonly DashboardAccountsCoordinator _accountsCoordinator;
    private readonly DashboardInsightsCoordinator _insightsCoordinator;
    private readonly DashboardExpandSettingsHelper _expandSettings;
    private readonly GetDefaultBudgetTotalUseCase _getDefaultBudgetTotalUseCase;
    private readonly GetEarliestTransactionYearUseCase _getEarliestTransactionYearUseCase;
    private readonly ISettingsService _settingsService;
    private readonly ILocalizationService _loc;
    private readonly INavigationService _navigationService;
    private readonly IDialogService _dialogService;
    private readonly QuickExpenseCaptureViewModel _quickExpenseCaptureViewModel;
    private readonly IQuickExpenseCaptureSheetService _quickExpenseCaptureSheetService;
    private readonly IClock _clock;
    private readonly ILogger<DashboardViewModel>? _logger;

    // --- Monatsansicht ---

    [ObservableProperty]
    private decimal gesamtEinnahmen;

    [ObservableProperty]
    private decimal gesamtAusgaben;

    [ObservableProperty]
    private decimal bilanz;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasMonthData))]
    private ObservableCollection<CategorySummary> kategorieAusgaben = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasMonthData))]
    private ObservableCollection<CategorySummary> kategorieEinnahmen = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasMonthData))]
    [NotifyPropertyChangedFor(nameof(HasBudgetHinweise))]
    private ObservableCollection<BudgetHintSummary> budgetHinweise = [];

    [ObservableProperty]
    private decimal budgetGesamt;

    [ObservableProperty]
    private decimal budgetVerbraucht;

    [ObservableProperty]
    private decimal budgetRest;

    [ObservableProperty]
    private decimal budgetTagesbudget;

    [ObservableProperty]
    private bool showBudgetTagesbudget;

    public bool HasBudgetHinweise => BudgetHinweise.Count > 0;

    [ObservableProperty]
    private bool istPrognose;

    [ObservableProperty]
    private decimal forecastTotal;

    [ObservableProperty]
    private bool hasForecast;

    // Trend Vormonatsvergleich
    [ObservableProperty]
    private decimal? trendProzent;

    [ObservableProperty]
    private string trendText = string.Empty;

    [ObservableProperty]
    private bool trendPositiv;

    // Für BarChart: Forecast-Balken und Budget-Linie
    [ObservableProperty]
    private int forecastBarMonth;

    [ObservableProperty]
    private decimal forecastBarValue;

    [ObservableProperty]
    private decimal jahrBudgetTotal;

    // --- Jahresansicht ---

    [ObservableProperty]
    private string jahrAnzeige = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasYearData))]
    private decimal jahrGesamtAusgaben;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasYearData))]
    private ObservableCollection<CategorySummary> jahrKategorien = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasYearData))]
    private List<MonthSummary> jahrMonate = [];

    [ObservableProperty]
    private string monthDonutAccessibilitySummary = string.Empty;

    [ObservableProperty]
    private string yearBarAccessibilitySummary = string.Empty;

    [ObservableProperty]
    private string yearDonutAccessibilitySummary = string.Empty;

    // --- Allgemein ---

    [ObservableProperty]
    private bool isLoading;

    [ObservableProperty]
    private ObservableCollection<KategorieFilterItem> availableKonten = [];

    [ObservableProperty]
    private KategorieFilterItem? selectedKontoFilterItem;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSelectedAccountSaldo))]
    private string? selectedAccountId;

    [ObservableProperty]
    private decimal selectedAccountSaldo;

    public bool HasSelectedAccountSaldo => !string.IsNullOrWhiteSpace(SelectedAccountId);

    [ObservableProperty]
    private decimal gesamtSaldo;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasKontenUebersicht))]
    private ObservableCollection<AccountOverviewItem> kontenUebersicht = [];

    public bool HasKontenUebersicht => KontenUebersicht.Count > 0;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsYearView))]
    [NotifyPropertyChangedFor(nameof(SelectedPeriodIndex))]
    [NotifyPropertyChangedFor(nameof(ShowMonthView))]
    [NotifyPropertyChangedFor(nameof(ShowYearView))]
    [NotifyPropertyChangedFor(nameof(ShowHeroSaldo))]
    [NotifyPropertyChangedFor(nameof(ShowSummaryBilanz))]
    private bool isMonthView = true;

    public bool IsYearView => !IsMonthView;

    /// <summary>Selected segment of the period switch: 0 = month, 1 = year.</summary>
    public int SelectedPeriodIndex
    {
        get => IsMonthView ? 0 : 1;
        set
        {
            if (value == 0)
                ZeigeMonateCommand.Execute(null);
            else if (value == 1)
                ZeigeJahrCommand.Execute(null);
        }
    }

    public bool HasMonthData => KategorieAusgaben.Count > 0 || KategorieEinnahmen.Count > 0 || BudgetHinweise.Count > 0;

    public bool HasYearData => JahrMonate.Count > 0 || JahrKategorien.Count > 0;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasAnyData))]
    [NotifyPropertyChangedFor(nameof(ShowMonthView))]
    [NotifyPropertyChangedFor(nameof(ShowYearView))]
    private bool hasAnyDataLoaded;

    public bool HasAnyData => HasAnyDataLoaded;
    public bool ShowMonthView => HasAnyDataLoaded && IsMonthView;
    public bool ShowYearView => HasAnyDataLoaded && IsYearView;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasDueItems))]
    [NotifyPropertyChangedFor(nameof(DueRecurringText))]
    private int dueRecurringCount;

    [ObservableProperty]
    private ObservableCollection<DueRecurringItem> dueRecurringItems = [];

    public bool HasDueItems => DueRecurringCount > 0;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasCashflowPreview))]
    private decimal cashflowNetAmount;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasCashflowPreview))]
    private decimal cashflowProjectedIncome;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasCashflowPreview))]
    private decimal cashflowProjectedExpenses;

    [ObservableProperty]
    private string cashflowSummaryText = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasCashflowPreview))]
    private int cashflowNotableDays;

    public bool HasCashflowPreview => CashflowProjectedIncome > 0 || CashflowProjectedExpenses > 0 || CashflowNotableDays > 0;

    public bool ShowCashflowCompact => HasCashflowPreview && !IsCashflowSectionExpanded;

    public bool ShowCashflowExpanded => IsCashflowSectionExpanded && HasCashflowPreview;

    public bool ShowCashflowEmptyLink => IsCashflowSectionExpanded && !HasCashflowPreview;

    public bool ShowSecondarySections => HasAnyDataLoaded || HasKontenUebersicht;

    public bool ShowDueDetailsList => HasDueItems && IsDueDetailsExpanded;

    [ObservableProperty]
    private bool isBudgetSectionExpanded;

    [ObservableProperty]
    private bool isYearMonthTrendExpanded;

    [ObservableProperty]
    private bool isYearCategoriesExpanded;

    [ObservableProperty]
    private bool isMonthExpensesSectionExpanded;

    [ObservableProperty]
    private bool isMonthIncomeSectionExpanded;

    [ObservableProperty]
    private bool isDueDetailsExpanded;

    [ObservableProperty]
    private bool isAccountsSectionExpanded;

    [ObservableProperty]
    private bool isCashflowSectionExpanded;

    [ObservableProperty]
    private bool isFilterSectionExpanded;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowKontenInsightRow))]
    [NotifyPropertyChangedFor(nameof(ShowBudgetInsightRow))]
    [NotifyPropertyChangedFor(nameof(ShowCashflowInsightRow))]
    private bool showInsightRows;

    [ObservableProperty]
    private string kontenCompactSummary = string.Empty;

    [ObservableProperty]
    private string budgetInsightDetail = string.Empty;

    [ObservableProperty]
    private string dueRecurringCompactDetail = string.Empty;

    public bool ShowHeroSaldo => HasKontenUebersicht || HasSelectedAccountSaldo;

    /// <summary>Accounts row on the dashboard from two accounts on, independent of the optional insight rows.</summary>
    public bool ShowKontenInsightRow => KontenUebersicht.Count >= 2;

    public bool ShowBudgetInsightRow => _insightsCoordinator.ShowBudgetInsightRow(ShowInsightRows, BudgetHinweise);

    public bool ShowCashflowInsightRow => ShowInsightRows && HasCashflowPreview;

    public string CashflowInsightDetail => HasCashflowPreview
        ? CashflowNetAmount.ToString("C", CurrencyCulture.Instance)
        : string.Empty;

    public decimal SummarySaldo => HasSelectedAccountSaldo ? SelectedAccountSaldo : GesamtSaldo;

    public string SummarySaldoLabel => HasSelectedAccountSaldo
        ? _loc.GetString(ResourceKeys.Lbl_Kontosaldo)
        : _loc.GetString(ResourceKeys.Lbl_Gesamtsaldo);

    public bool ShowSummaryBilanz => IsMonthView && HasMonthData;

    public bool ShowMonthKpis => IsMonthView && HasMonthData;

    public string BudgetSectionChevron => IsBudgetSectionExpanded ? "▼" : "▶";
    public string YearMonthTrendChevron => IsYearMonthTrendExpanded ? "▼" : "▶";
    public string YearCategoriesChevron => IsYearCategoriesExpanded ? "▼" : "▶";
    public string MonthExpensesSectionChevron => IsMonthExpensesSectionExpanded ? "▼" : "▶";
    public string MonthIncomeSectionChevron => IsMonthIncomeSectionExpanded ? "▼" : "▶";
    public string DueDetailsChevron => IsDueDetailsExpanded ? "▼" : "▶";
    public string AccountsSectionChevron => IsAccountsSectionExpanded ? "▼" : "▶";
    public string CashflowSectionChevron => IsCashflowSectionExpanded ? "▼" : "▶";
    public string FilterSectionChevron => IsFilterSectionExpanded ? "▼" : "▶";

    public string DueRecurringText => DueRecurringCount == 1
        ? _loc.GetString(ResourceKeys.Lbl_DauerauftraegeFaellig_Singular, DueRecurringCount)
        : _loc.GetString(ResourceKeys.Lbl_DauerauftraegeFaellig, DueRecurringCount);

    private int _aktuellesJahr;
    private int _minJahr;
    private bool _minJahrLoaded;
    private bool _foundTransactions;
    private bool _reloadQueued;

    partial void OnSelectedKontoFilterItemChanged(KategorieFilterItem? value)
    {
        SelectedAccountId = value?.Id;
    }

    partial void OnSelectedAccountIdChanged(string? value)
    {
        _ = UpdateSelectedAccountSaldoAsync();
        _ = LoadDashboard();
    }

    partial void OnIsBudgetSectionExpandedChanged(bool value) => OnPropertyChanged(nameof(BudgetSectionChevron));

    partial void OnIsYearMonthTrendExpandedChanged(bool value) => OnPropertyChanged(nameof(YearMonthTrendChevron));

    partial void OnIsYearCategoriesExpandedChanged(bool value) => OnPropertyChanged(nameof(YearCategoriesChevron));

    partial void OnIsMonthExpensesSectionExpandedChanged(bool value) => OnPropertyChanged(nameof(MonthExpensesSectionChevron));

    partial void OnIsMonthIncomeSectionExpandedChanged(bool value) => OnPropertyChanged(nameof(MonthIncomeSectionChevron));

    partial void OnIsDueDetailsExpandedChanged(bool value)
    {
        OnPropertyChanged(nameof(DueDetailsChevron));
        OnPropertyChanged(nameof(ShowDueDetailsList));
    }

    partial void OnIsAccountsSectionExpandedChanged(bool value) => OnPropertyChanged(nameof(AccountsSectionChevron));

    partial void OnIsCashflowSectionExpandedChanged(bool value)
    {
        OnPropertyChanged(nameof(CashflowSectionChevron));
        OnPropertyChanged(nameof(ShowCashflowCompact));
        OnPropertyChanged(nameof(ShowCashflowExpanded));
        OnPropertyChanged(nameof(ShowCashflowEmptyLink));
    }

    partial void OnIsFilterSectionExpandedChanged(bool value) => OnPropertyChanged(nameof(FilterSectionChevron));

    partial void OnShowInsightRowsChanged(bool value)
    {
        _settingsService.Set(SettingsKeys.DashboardInsightRowsEnabled, value.ToString().ToLowerInvariant());
    }

    partial void OnGesamtSaldoChanged(decimal value)
    {
        OnPropertyChanged(nameof(SummarySaldo));
        OnPropertyChanged(nameof(ShowHeroSaldo));
    }

    partial void OnSelectedAccountSaldoChanged(decimal value)
    {
        OnPropertyChanged(nameof(SummarySaldo));
        OnPropertyChanged(nameof(ShowHeroSaldo));
    }

    partial void OnBilanzChanged(decimal value)
    {
        OnPropertyChanged(nameof(ShowSummaryBilanz));
        OnPropertyChanged(nameof(ShowMonthKpis));
    }

    private readonly IAppEvents? _appEvents;

    public DashboardViewModel(
        LoadDashboardMonthUseCase loadDashboardMonthUseCase,
        LoadDashboardYearUseCase loadDashboardYearUseCase,
        LoadForecastUseCase loadForecastUseCase,
        DashboardCashflowPreviewCoordinator cashflowCoordinator,
        DashboardDueRecurringCoordinator dueRecurringCoordinator,
        DashboardAccountsCoordinator accountsCoordinator,
        DashboardExpandSettingsHelper expandSettings,
        GetDefaultBudgetTotalUseCase getDefaultBudgetTotalUseCase,
        GetEarliestTransactionYearUseCase getEarliestTransactionYearUseCase,
        ILocalizationService localizationService,
        INavigationService navigationService,
        ISettingsService settingsService,
        IDialogService dialogService,
        QuickExpenseCaptureViewModel quickExpenseCaptureViewModel,
        IQuickExpenseCaptureSheetService quickExpenseCaptureSheetService,
        IClock? clock = null,
        ILogger<DashboardViewModel>? logger = null,
        AccountFilterState? accountFilter = null,
        DashboardTrendViewModel? trend = null,
        FreeToSpendCardViewModel? freeToSpendCard = null,
        IAppEvents? appEvents = null) : base(clock)
    {
        _accountFilter = accountFilter;
        _appEvents = appEvents;
        Trend = trend;
        FreeToSpendCard = freeToSpendCard;
        _clock = clock ?? SystemClock.Instance;
        _aktuellesJahr = _clock.Today.Year;
        _minJahr = _clock.Today.Year - 10;
        _loadDashboardMonthUseCase = loadDashboardMonthUseCase;
        _loadDashboardYearUseCase = loadDashboardYearUseCase;
        _loadForecastUseCase = loadForecastUseCase;
        _cashflowCoordinator = cashflowCoordinator;
        _dueRecurringCoordinator = dueRecurringCoordinator;
        _accountsCoordinator = accountsCoordinator;
        _insightsCoordinator = new DashboardInsightsCoordinator(localizationService);
        _expandSettings = expandSettings;
        _getDefaultBudgetTotalUseCase = getDefaultBudgetTotalUseCase;
        _getEarliestTransactionYearUseCase = getEarliestTransactionYearUseCase;
        _loc = localizationService;
        _navigationService = navigationService;
        _settingsService = settingsService;
        _dialogService = dialogService;
        _quickExpenseCaptureViewModel = quickExpenseCaptureViewModel;
        _quickExpenseCaptureSheetService = quickExpenseCaptureSheetService;
        _logger = logger;
        IsBudgetSectionExpanded = _expandSettings.Read(DashboardExpandSettingsHelper.Keys.Budget);
        IsYearMonthTrendExpanded = _expandSettings.Read(DashboardExpandSettingsHelper.Keys.YearMonthTrend);
        IsYearCategoriesExpanded = _expandSettings.Read(DashboardExpandSettingsHelper.Keys.YearCategories, defaultValue: true);
        IsMonthExpensesSectionExpanded = _expandSettings.Read(DashboardExpandSettingsHelper.Keys.MonthExpenses, defaultValue: true);
        IsMonthIncomeSectionExpanded = _expandSettings.Read(DashboardExpandSettingsHelper.Keys.MonthIncome);
        IsDueDetailsExpanded = _expandSettings.Read(DashboardExpandSettingsHelper.Keys.DueDetails);
        IsAccountsSectionExpanded = _expandSettings.Read(DashboardExpandSettingsHelper.Keys.Accounts);
        IsCashflowSectionExpanded = _expandSettings.Read(DashboardExpandSettingsHelper.Keys.Cashflow);
        IsFilterSectionExpanded = _expandSettings.Read(DashboardExpandSettingsHelper.Keys.Filter);
        ShowInsightRows = _expandSettings.Read(SettingsKeys.DashboardInsightRowsEnabled);
        UpdateJahrAnzeige();
    }

    protected override async Task OnMonthChangedAsync() => await LoadDashboard();

    [RelayCommand]
    private async Task LoadDashboard()
    {
        CurrencyRefreshRegistry.Register(this);
        if (IsLoading)
        {
            _reloadQueued = true;
            return;
        }

        IsLoading = true;
        try
        {
            do
            {
                _reloadQueued = false;
                await EnsureMinJahrLoadedAsync();
                await EnsureAccountFilterLoadedAsync();
                await UpdateKontenUebersichtAsync();
                await UpdateSelectedAccountSaldoAsync();
                if (IsMonthView)
                {
                    await LadeMonatAsync();
                }
                else
                {
                    await LadeJahrAsync();
                }
                await LadeFaelligeDauerauftraegeAsync();
                await LoadCashflowPreviewAsync();
                await LoadFreeToSpendAsync();
                HasAnyDataLoaded = _foundTransactions || HasKontenUebersicht || HasMonthData || HasYearData;
                OnPropertyChanged(nameof(ShowSecondarySections));
            } while (_reloadQueued);
        }
        finally
        {
            IsLoading = false;
            UpdateInsightSummaries();
            OnPropertyChanged(nameof(ShowSummaryBilanz));
            OnPropertyChanged(nameof(ShowMonthKpis));
            OnPropertyChanged(nameof(SummarySaldoLabel));
        }
    }

    private async Task EnsureMinJahrLoadedAsync()
    {
        if (_minJahrLoaded && _foundTransactions) return;
        _minJahrLoaded = true;
        try
        {
            var earliestYear = await _getEarliestTransactionYearUseCase.ExecuteAsync();
            if (earliestYear.HasValue)
            {
                _minJahr = earliestYear.Value;
                _foundTransactions = true;
            }
            else
            {
                _foundTransactions = false;
            }
        }
        catch (Exception ex)
        {
            _logger?.LogError(ex, "DashboardViewModel: EnsureMinJahrLoadedAsync failed");
        }
        PreviousYearCommand.NotifyCanExecuteChanged();
    }

    private async Task UpdateSelectedAccountSaldoAsync()
    {
        SelectedAccountSaldo = await _accountsCoordinator.GetSelectedSaldoAsync(SelectedAccountId);
    }

    private async Task UpdateKontenUebersichtAsync()
    {
        var snapshot = await _accountsCoordinator.LoadOverviewAsync();
        GesamtSaldo = snapshot.GesamtSaldo;
        KontenUebersicht = snapshot.Overview;
    }

    private void UpdateInsightSummaries()
    {
        var texts = _insightsCoordinator.BuildInsightTexts(
            KontenUebersicht,
            BudgetHinweise,
            DueRecurringItems.FirstOrDefault()?.Recurring.Titel);
        KontenCompactSummary = texts.KontenCompactSummary;
        BudgetInsightDetail = texts.BudgetInsightDetail;
        DueRecurringCompactDetail = texts.DueRecurringCompactDetail;

        OnPropertyChanged(nameof(ShowHeroSaldo));
        OnPropertyChanged(nameof(ShowKontenInsightRow));
        OnPropertyChanged(nameof(ShowBudgetInsightRow));
        OnPropertyChanged(nameof(ShowCashflowInsightRow));
        OnPropertyChanged(nameof(CashflowInsightDetail));
    }

    private readonly AccountFilterState? _accountFilter;

    /// <summary>Verlauf der letzten sechs Monate mit Kennzahlen (Paket 3, eigene ContentView).</summary>
    public DashboardTrendViewModel? Trend { get; }

    /// <summary>"Frei verfügbar" card; shown in the month view of the current month only.</summary>
    public FreeToSpendCardViewModel? FreeToSpendCard { get; }

    private Task LoadFreeToSpendAsync()
    {
        if (FreeToSpendCard is null)
            return Task.CompletedTask;

        var today = _clock.Today;
        var isCurrentMonth = AktuellerMonat.Year == today.Year && AktuellerMonat.Month == today.Month;
        return FreeToSpendCard.LoadAsync(IsMonthView && isCurrentMonth);
    }

    /// <summary>
    /// Tap on an account in the overview: opens the transactions of that account (chip ✕ clears it),
    /// like a click on an account in the Mac sidebar. The dashboard keeps its own filter in the picker.
    /// </summary>
    [RelayCommand]
    private Task SelectKontoFromOverview(AccountOverviewItem item)
    {
        if (_accountFilter != null && !string.IsNullOrWhiteSpace(item.AccountId))
        {
            _accountFilter.ShowOnly(item.AccountId);
            return _navigationService.GoToAsync(Routes.TransactionsTab);
        }

        SelectedKontoFilterItem = AvailableKonten.FirstOrDefault(k => k.Id == item.AccountId)
            ?? AvailableKonten.FirstOrDefault();
        return Task.CompletedTask;
    }

    private Task EnsureAccountFilterLoadedAsync()
        => _accountsCoordinator.EnsureFilterLoadedAsync(
            AvailableKonten,
            items => AvailableKonten = items,
            item => SelectedKontoFilterItem = item,
            SelectedAccountId);

    private async Task LadeMonatAsync()
    {
        var data = await _loadDashboardMonthUseCase.ExecuteAsync(AktuellerMonat, _clock.Today, SelectedAccountId);

        IstPrognose = data.IstPrognose;
        GesamtEinnahmen = data.GesamtEinnahmen;
        GesamtAusgaben = data.GesamtAusgaben;
        Bilanz = data.Bilanz;
        KategorieAusgaben = new ObservableCollection<CategorySummary>(data.KategorieAusgaben);
        KategorieEinnahmen = new ObservableCollection<CategorySummary>(data.KategorieEinnahmen);
        BudgetHinweise = new ObservableCollection<BudgetHintSummary>(data.BudgetHinweise);
        var budgetTotals = _insightsCoordinator.ComputeMonthBudgetTotals(data.BudgetHinweise);
        BudgetGesamt = budgetTotals.BudgetGesamt;
        BudgetVerbraucht = budgetTotals.BudgetVerbraucht;
        BudgetRest = budgetTotals.BudgetRest;
        ShowBudgetTagesbudget = budgetTotals.ShowBudgetTagesbudget;
        BudgetTagesbudget = budgetTotals.BudgetTagesbudget;

        // Vormonatsvergleich: nur Gesamt-Ausgaben via ReportingService (keine Kategorien nötig)
        var prevMonth = AktuellerMonat.AddMonths(-1);
        var prevData = await _loadDashboardMonthUseCase.ExecuteAsync(prevMonth, _clock.Today, SelectedAccountId);
        if (prevData.GesamtAusgaben > 0)
        {
            var pct = (GesamtAusgaben - prevData.GesamtAusgaben) / prevData.GesamtAusgaben * 100;
            TrendProzent = pct;
            TrendPositiv = pct < 0; // weniger Ausgaben = positiv (grün)
            TrendText = pct >= 0
                ? $"↑ +{pct:F0} %"
                : $"↓ {pct:F0} %";
        }
        else
        {
            TrendProzent = null;
            TrendPositiv = false;
            TrendText = string.Empty;
        }

        // Load forecast for current month only (not for past/future navigation)
        var today = _clock.Today;
        var isCurrentMonth = AktuellerMonat.Year == today.Year && AktuellerMonat.Month == today.Month;
        if (isCurrentMonth)
        {
            var nextMonth = AktuellerMonat.AddMonths(1);
            var forecast = await _loadForecastUseCase.ExecuteAsync(nextMonth.Year, nextMonth.Month, accountId: SelectedAccountId);
            ForecastTotal = forecast.ForecastedTotal;
            HasForecast = forecast.ForecastedTotal > 0;
        }
        else
        {
            HasForecast = false;
        }

        if (Trend != null)
            await Trend.LoadAsync(AktuellerMonat, SelectedAccountId, IstPrognose);

        UpdateChartAccessibilitySummaries();
        OnPropertyChanged(nameof(ShowMonthKpis));
        OnPropertyChanged(nameof(ShowSummaryBilanz));
        OnPropertyChanged(nameof(ShowBudgetInsightRow));
    }

    private async Task LadeJahrAsync()
    {
        var data = await _loadDashboardYearUseCase.ExecuteAsync(_aktuellesJahr, SelectedAccountId);
        JahrGesamtAusgaben = data.GesamtAusgaben;
        JahrMonate = data.Monate;
        JahrKategorien = new ObservableCollection<CategorySummary>(data.Kategorien);

        // Summe der Default-Kategorie-Budgets (monat=null, jahr=null) als Referenzlinie
        // Hinweis: Monat- oder jahresspezifische Budget-Overrides werden bewusst nicht einberechnet,
        // da die Linie einen stabilen Jahres-Richtwert darstellen soll.
        JahrBudgetTotal = await _getDefaultBudgetTotalUseCase.ExecuteAsync();

        // Forecast-Balken für nächsten Monat (nur im aktuellen Jahr)
        var today = _clock.Today;
        if (_aktuellesJahr == today.Year)
        {
            var nextMonth = new DateTime(today.Year, today.Month, 1).AddMonths(1);
            if (nextMonth.Year == _aktuellesJahr)
            {
                var forecast = await _loadForecastUseCase.ExecuteAsync(nextMonth.Year, nextMonth.Month, accountId: SelectedAccountId);
                ForecastBarMonth = nextMonth.Month;
                ForecastBarValue = forecast.ForecastedTotal;
            }
            else
            {
                ForecastBarMonth = 0;
                ForecastBarValue = 0;
            }
        }
        else
        {
            ForecastBarMonth = 0;
            ForecastBarValue = 0;
        }

        UpdateChartAccessibilitySummaries();
    }

    [RelayCommand]
    private async Task ZeigeMonate()
    {
        if (IsMonthView) return;
        IsMonthView = true;
        await LoadDashboard();
    }

    [RelayCommand]
    private async Task ZeigeJahr()
    {
        if (IsYearView) return;
        IsMonthView = false;
        await LoadDashboard();
    }

    [RelayCommand(CanExecute = nameof(CanGoNextYear))]
    private async Task NextYear()
    {
        _aktuellesJahr++;
        UpdateJahrAnzeige();
        await LoadDashboard();
    }

    [RelayCommand(CanExecute = nameof(CanGoPreviousYear))]
    private async Task PreviousYear()
    {
        _aktuellesJahr--;
        UpdateJahrAnzeige();
        await LoadDashboard();
    }

    private bool CanGoNextYear() => _aktuellesJahr < _clock.Today.Year + 1;

    private bool CanGoPreviousYear() => _aktuellesJahr > _minJahr;

    private void UpdateJahrAnzeige()
    {
        JahrAnzeige = _aktuellesJahr.ToString();
        NextYearCommand.NotifyCanExecuteChanged();
        PreviousYearCommand.NotifyCanExecuteChanged();
    }

    private async Task LoadCashflowPreviewAsync()
    {
        var snapshot = await _cashflowCoordinator.LoadAsync(SelectedAccountId);
        CashflowNetAmount = snapshot.NetAmount;
        CashflowProjectedIncome = snapshot.ProjectedIncome;
        CashflowProjectedExpenses = snapshot.ProjectedExpenses;
        CashflowNotableDays = snapshot.NotableDays;
        CashflowSummaryText = snapshot.SummaryText;

        OnPropertyChanged(nameof(ShowCashflowCompact));
        OnPropertyChanged(nameof(ShowCashflowExpanded));
        OnPropertyChanged(nameof(ShowCashflowEmptyLink));
        OnPropertyChanged(nameof(ShowCashflowInsightRow));
        OnPropertyChanged(nameof(CashflowInsightDetail));
    }

    [RelayCommand]
    private void ToggleBudgetSection()
        => IsBudgetSectionExpanded = _expandSettings.Toggle(DashboardExpandSettingsHelper.Keys.Budget, IsBudgetSectionExpanded);

    [RelayCommand]
    private void ToggleYearMonthTrend()
        => IsYearMonthTrendExpanded = _expandSettings.Toggle(DashboardExpandSettingsHelper.Keys.YearMonthTrend, IsYearMonthTrendExpanded);

    [RelayCommand]
    private void ToggleYearCategories()
        => IsYearCategoriesExpanded = _expandSettings.Toggle(DashboardExpandSettingsHelper.Keys.YearCategories, IsYearCategoriesExpanded);

    [RelayCommand]
    private void ToggleMonthExpensesSection()
        => IsMonthExpensesSectionExpanded = _expandSettings.Toggle(DashboardExpandSettingsHelper.Keys.MonthExpenses, IsMonthExpensesSectionExpanded);

    [RelayCommand]
    private void ToggleMonthIncomeSection()
        => IsMonthIncomeSectionExpanded = _expandSettings.Toggle(DashboardExpandSettingsHelper.Keys.MonthIncome, IsMonthIncomeSectionExpanded);

    [RelayCommand]
    private void ToggleDueDetails()
        => IsDueDetailsExpanded = _expandSettings.Toggle(DashboardExpandSettingsHelper.Keys.DueDetails, IsDueDetailsExpanded);

    [RelayCommand]
    private void ToggleAccountsSection()
        => IsAccountsSectionExpanded = _expandSettings.Toggle(DashboardExpandSettingsHelper.Keys.Accounts, IsAccountsSectionExpanded);

    [RelayCommand]
    private void ToggleCashflowSection()
        => IsCashflowSectionExpanded = _expandSettings.Toggle(DashboardExpandSettingsHelper.Keys.Cashflow, IsCashflowSectionExpanded);

    [RelayCommand]
    private void ToggleFilterSection()
        => IsFilterSectionExpanded = _expandSettings.Toggle(DashboardExpandSettingsHelper.Keys.Filter, IsFilterSectionExpanded);

    private async Task LadeFaelligeDauerauftraegeAsync()
    {
        DueRecurringItems = await _dueRecurringCoordinator.LoadAsync();
        DueRecurringCount = DueRecurringItems.Count;
        OnPropertyChanged(nameof(DueRecurringText));
        OnPropertyChanged(nameof(ShowDueDetailsList));
    }

    [RelayCommand]
    private async Task BookDueRecurring(DueRecurringItem? item)
    {
        if (!await _dueRecurringCoordinator.TryBookAsync(item))
            return;

        await LoadDashboard();
        _appEvents?.NotifyDataChanged();
    }

    [RelayCommand]
    private async Task SkipDueRecurring(DueRecurringItem? item)
    {
        if (!await _dueRecurringCoordinator.TrySkipAsync(item))
            return;

        await LoadDashboard();
        _appEvents?.NotifyDataChanged();
    }

    [RelayCommand]
    private Task ShiftDueRecurring(DueRecurringItem? item)
        => _dueRecurringCoordinator.ShiftAsync(item);

    [RelayCommand]
    private Task NavigateToDauerauftraege()
        => _dueRecurringCoordinator.NavigateToListAsync();

    [RelayCommand]
    private async Task NavigateToTransaktionen()
    {
        await _navigationService.GoToAsync(Routes.TransactionsTab);
    }

    [RelayCommand]
    private async Task NavigateToCashflow()
    {
        await _navigationService.GoToAsync(Routes.Cashflow);
    }

    [RelayCommand]
    private async Task QuickCapture()
    {
        try
        {
            _quickExpenseCaptureViewModel.Reset();
            if (await _quickExpenseCaptureSheetService.ShowAsync(_quickExpenseCaptureViewModel))
                await LoadDashboardCommand.ExecuteAsync(null);
        }
        catch (Exception ex)
        {
            _logger?.LogError(ex, "DashboardViewModel: {Context}", nameof(QuickCapture));
            await _dialogService.ShowAlertAsync(
                _loc.GetString(ResourceKeys.Err_Titel),
                _loc.GetString(ResourceKeys.Err_SpeichernFehlgeschlagen, ex.Message),
                _loc.GetString(ResourceKeys.Btn_OK));
        }
    }

    public void RefreshLocalizedStrings()
    {
        OnPropertyChanged(nameof(SummarySaldoLabel));
        OnPropertyChanged(nameof(DueRecurringText));
        FreeToSpendCard?.RefreshTexts();
        UpdateInsightSummaries();
        UpdateChartAccessibilitySummaries();
        Trend?.Refresh();
    }

    public void RefreshCurrencyDisplay()
    {
        OnPropertyChanged(nameof(GesamtEinnahmen));
        OnPropertyChanged(nameof(GesamtAusgaben));
        OnPropertyChanged(nameof(Bilanz));
        OnPropertyChanged(nameof(BudgetGesamt));
        OnPropertyChanged(nameof(BudgetVerbraucht));
        OnPropertyChanged(nameof(BudgetRest));
        OnPropertyChanged(nameof(BudgetTagesbudget));
        OnPropertyChanged(nameof(ForecastTotal));
        OnPropertyChanged(nameof(ForecastBarValue));
        OnPropertyChanged(nameof(JahrBudgetTotal));
        OnPropertyChanged(nameof(JahrGesamtAusgaben));
        OnPropertyChanged(nameof(SelectedAccountSaldo));
        OnPropertyChanged(nameof(GesamtSaldo));
        OnPropertyChanged(nameof(SummarySaldo));
        OnPropertyChanged(nameof(CashflowNetAmount));
        OnPropertyChanged(nameof(CashflowProjectedIncome));
        OnPropertyChanged(nameof(CashflowProjectedExpenses));
        UpdateCashflowSummaryText();
        FreeToSpendCard?.RefreshTexts();
        OnPropertyChanged(nameof(TrendProzent));

        if (KategorieAusgaben.Count > 0)
            KategorieAusgaben = new ObservableCollection<CategorySummary>(KategorieAusgaben);
        if (KategorieEinnahmen.Count > 0)
            KategorieEinnahmen = new ObservableCollection<CategorySummary>(KategorieEinnahmen);
        CurrencyDisplayRefresh.Rebind(BudgetHinweise);
        if (JahrKategorien.Count > 0)
            JahrKategorien = CurrencyDisplayRefresh.Clone(JahrKategorien);
        if (KontenUebersicht.Count > 0)
            KontenUebersicht = CurrencyDisplayRefresh.Clone(KontenUebersicht);
        if (DueRecurringItems.Count > 0)
            DueRecurringItems = CurrencyDisplayRefresh.Clone(DueRecurringItems);

        if (JahrMonate.Count > 0)
            JahrMonate = [.. JahrMonate];

        UpdateInsightSummaries();
        UpdateChartAccessibilitySummaries();
        Trend?.Refresh();
    }

    private void UpdateCashflowSummaryText()
    {
        CashflowSummaryText = HasCashflowPreview
            ? string.Format(
                System.Globalization.CultureInfo.CurrentCulture,
                _loc.GetString(ResourceKeys.Fmt_CashflowSummary),
                CashflowProjectedIncome.ToString("C", CurrencyCulture.Instance),
                CashflowProjectedExpenses.ToString("C", CurrencyCulture.Instance))
            : string.Empty;
    }

    private void UpdateChartAccessibilitySummaries()
    {
        var culture = CurrencyCulture.Instance;
        MonthDonutAccessibilitySummary = ChartAccessibilitySummaryBuilder.BuildCategoryDonutSummary(KategorieAusgaben, _loc, culture);
        YearDonutAccessibilitySummary = ChartAccessibilitySummaryBuilder.BuildCategoryDonutSummary(JahrKategorien, _loc, culture);
        YearBarAccessibilitySummary = ChartAccessibilitySummaryBuilder.BuildMonthBarSummary(
            JahrMonate, _loc, culture, ForecastBarMonth, ForecastBarValue);
    }
}
