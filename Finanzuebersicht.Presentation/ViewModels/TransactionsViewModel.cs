using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Finanzuebersicht.Application.UseCases.Transactions;
using Finanzuebersicht.Core.Services;
using Finanzuebersicht.Models;
using Finanzuebersicht.Navigation;
using Finanzuebersicht.Presentation;
using Finanzuebersicht.Presentation.Services;
using Finanzuebersicht.Resources.Strings;
using System.Linq;
using Microsoft.Extensions.Logging;

namespace Finanzuebersicht.ViewModels;

public partial class TransactionsViewModel(
    DeleteTransactionUseCase deleteTransactionUseCase,
    RestoreTransactionUseCase restoreTransactionUseCase,
    LoadTransactionsMonthUseCase loadTransactionsMonthUseCase,
    INavigationService navigationService,
    TransactionImportCoordinator importCoordinator,
    TransactionTemplatesCoordinator templatesCoordinator,
    TransactionSearchCoordinator searchCoordinator,
    TransactionDetailViewModel createTransactionViewModel,
    TransferDetailViewModel createTransferViewModel,
    QuickExpenseCaptureViewModel quickExpenseCaptureViewModel,
    ITransactionCreateSheetService transactionCreateSheetService,
    ITransferCreateSheetService transferCreateSheetService,
    IQuickExpenseCaptureSheetService quickExpenseCaptureSheetService,
    IDialogService dialogService,
    IFeedbackService feedbackService,
    ILocalizationService localizationService,
    IAppEvents appEvents,
    ILogger<TransactionsViewModel> logger,
    CountUncategorizedTransactionsUseCase? countUncategorizedTransactionsUseCase = null,
    IUncategorizedCategoryService? uncategorizedCategoryService = null,
    TransactionDetailViewModel? inspectorViewModel = null,
    AccountFilterState? accountFilter = null) : MonthNavigationViewModel, IAutoLoadViewModel, ICurrencyRefreshViewModel
{
    private readonly DeleteTransactionUseCase _deleteTransactionUseCase = deleteTransactionUseCase;
    private readonly RestoreTransactionUseCase _restoreTransactionUseCase = restoreTransactionUseCase;
    private readonly LoadTransactionsMonthUseCase _loadTransactionsMonthUseCase = loadTransactionsMonthUseCase;

    public System.Windows.Input.ICommand AutoLoadCommand => LoadTransaktionenCommand;
    private readonly INavigationService _navigationService = navigationService;
    private readonly TransactionImportCoordinator _importCoordinator = importCoordinator;
    private readonly TransactionTemplatesCoordinator _templatesCoordinator = templatesCoordinator;
    private readonly TransactionSearchCoordinator _searchCoordinator = searchCoordinator;
    private readonly TransactionDetailViewModel _createTransactionViewModel = createTransactionViewModel;
    private readonly TransferDetailViewModel _createTransferViewModel = createTransferViewModel;
    private readonly QuickExpenseCaptureViewModel _quickExpenseCaptureViewModel = quickExpenseCaptureViewModel;
    private readonly ITransactionCreateSheetService _transactionCreateSheetService = transactionCreateSheetService;
    private readonly ITransferCreateSheetService _transferCreateSheetService = transferCreateSheetService;
    private readonly IQuickExpenseCaptureSheetService _quickExpenseCaptureSheetService = quickExpenseCaptureSheetService;
    private readonly IDialogService _dialogService = dialogService;
    private readonly IFeedbackService _feedbackService = feedbackService;
    private readonly ILocalizationService _loc = localizationService;
    private readonly IAppEvents _appEvents = appEvents;
    private readonly ILogger<TransactionsViewModel> _logger = logger;
    private readonly CountUncategorizedTransactionsUseCase? _countUncategorizedTransactionsUseCase = countUncategorizedTransactionsUseCase;
    private readonly IUncategorizedCategoryService? _uncategorizedCategoryService = uncategorizedCategoryService;

    /// <summary>Mac inspector: edits the selected table row in place. Null where no inspector is offered.</summary>
    public TransactionDetailViewModel? Inspector { get; } = inspectorViewModel;

    private readonly AccountFilterState? _accountFilter = accountFilter;
    private bool _accountFilterHooked;

    // --- Kontofilter aus der Mac-Sidebar (Monatsansicht) ---

    public bool HasAccountFilter => _accountFilter?.IsActive == true;

    /// <summary>"Konto: Girokonto" or "Konten: Girokonto, Kreditkarte" (names in sidebar order of the account map).</summary>
    public string AccountFilterText
    {
        get
        {
            if (_accountFilter is not { IsActive: true } filter)
                return string.Empty;
            var names = AccountMap
                .Where(a => filter.Contains(a.Key))
                .Select(a => a.Value)
                .ToList();
            return _loc.GetString(
                names.Count == 1 ? ResourceKeys.Lbl_KontoFilter : ResourceKeys.Lbl_KontenFilter,
                string.Join(", ", names));
        }
    }

    [RelayCommand]
    private void ClearAccountFilter() => _accountFilter?.Clear();

    private void HookAccountFilter()
    {
        if (_accountFilterHooked || _accountFilter == null)
            return;
        _accountFilterHooked = true;
        _accountFilter.Changed += OnAccountFilterChanged;
    }

    private void OnAccountFilterChanged()
    {
        OnPropertyChanged(nameof(HasAccountFilter));
        OnPropertyChanged(nameof(AccountFilterText));
        _ = IsSearchActive ? ExitToMonthModeAsync() : LoadTransaktionen();
    }

    private bool _reloadQueued;

    private void LogError(string context, Exception? ex = null)
    {
        if (ex != null)
            _logger?.LogError(ex, "TransactionsViewModel: {Context}", context);
        else
            _logger?.LogError("TransactionsViewModel: {Context}", context);
    }

    // --- Monatsansicht ---

    [ObservableProperty]
    private ObservableCollection<TransactionGroup> transaktionsGruppen = [];

    [ObservableProperty]
    private Dictionary<string, string> iconMap = [];

    [ObservableProperty]
    private Dictionary<string, string> accountMap = [];

    [ObservableProperty]
    private Dictionary<string, string> categoryNameMap = [];

    [ObservableProperty]
    private Dictionary<string, string> colorMap = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasTransactionTemplates))]
    [NotifyPropertyChangedFor(nameof(ShowTransactionTemplates))]
    private ObservableCollection<TransactionTemplate> transactionTemplates = [];

    public bool HasTransactionTemplates => TransactionTemplates.Count > 0;
    public bool ShowTransactionTemplates => HasTransactionTemplates && IsMonthMode;

    [ObservableProperty]
    private bool isLoading;

    // --- Monatsvergleich (Ausgaben ggü. Vormonat) ---

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowMonatsVergleich))]
    [NotifyPropertyChangedFor(nameof(AusgabenMonatText))]
    [NotifyPropertyChangedFor(nameof(VergleichText))]
    [NotifyPropertyChangedFor(nameof(IsAusgabenNiedriger))]
    [NotifyPropertyChangedFor(nameof(AktuellBarHeight))]
    [NotifyPropertyChangedFor(nameof(VormonatBarHeight))]
    [NotifyPropertyChangedFor(nameof(MonatsVergleichBeschreibung))]
    private MonthExpenseComparison monatsVergleich = new(0m, 0m);

    private const double MiniBarMaxHeight = 28;
    private const double MiniBarMinHeight = 3;

    public bool ShowMonatsVergleich => MonatsVergleich.HasData;

    public string AusgabenMonatText =>
        MonatsVergleich.Aktuell.ToString("C", Finanzuebersicht.Core.Services.CurrencyCulture.Instance);

    public string AktuellerMonatName =>
        AktuellerMonat.ToString("MMMM", System.Globalization.CultureInfo.CurrentCulture);

    /// <summary>"−46 % ggü. September" or "September: keine Ausgaben".</summary>
    public string VergleichText => MonatsVergleich.HasVormonat
        ? $"{MonatsVergleich.FormatChange(System.Globalization.CultureInfo.CurrentCulture)} {_loc.GetString(ResourceKeys.Lbl_VergleichVormonat, VormonatChipLabel)}"
        : _loc.GetString(ResourceKeys.Lbl_VormonatKeineAusgaben, VormonatChipLabel);

    public bool IsAusgabenNiedriger => MonatsVergleich.IsLower;

    public double AktuellBarHeight => MiniBarMinHeight + (MiniBarMaxHeight - MiniBarMinHeight) * MonatsVergleich.AktuellRatio;

    public double VormonatBarHeight => MiniBarMinHeight + (MiniBarMaxHeight - MiniBarMinHeight) * MonatsVergleich.VormonatRatio;

    public string MonatsVergleichBeschreibung =>
        _loc.GetString(ResourceKeys.A11y_AusgabenVergleich, AktuellerMonatName, AusgabenMonatText, VergleichText);

    // --- Desktop-Tabelle (Mac): sortierbare Spalten, Zeilenauswahl ---

    [ObservableProperty]
    private ObservableCollection<TransactionTableRow> desktopRows = [];

    /// <summary>Rows as shown: one block per day when sorted by date, otherwise one block.</summary>
    [ObservableProperty]
    private ObservableCollection<TransactionTableGroup> desktopGroups = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DatumSortIndicator))]
    [NotifyPropertyChangedFor(nameof(TitelSortIndicator))]
    [NotifyPropertyChangedFor(nameof(KategorieSortIndicator))]
    [NotifyPropertyChangedFor(nameof(KontoSortIndicator))]
    [NotifyPropertyChangedFor(nameof(BetragSortIndicator))]
    private TransactionSortColumn sortColumn = TransactionSortColumn.Datum;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DatumSortIndicator))]
    [NotifyPropertyChangedFor(nameof(TitelSortIndicator))]
    [NotifyPropertyChangedFor(nameof(KategorieSortIndicator))]
    [NotifyPropertyChangedFor(nameof(KontoSortIndicator))]
    [NotifyPropertyChangedFor(nameof(BetragSortIndicator))]
    private bool sortAscending;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsInspectorEditing))]
    [NotifyPropertyChangedFor(nameof(IsInspectorTransfer))]
    [NotifyPropertyChangedFor(nameof(IsInspectorEmpty))]
    [NotifyCanExecuteChangedFor(nameof(SaveInspectorCommand))]
    [NotifyCanExecuteChangedFor(nameof(RevertInspectorCommand))]
    [NotifyCanExecuteChangedFor(nameof(DeleteSelectedCommand))]
    private TransactionTableRow? selectedRow;

    /// <summary>A normal transaction is selected and shown in the inspector form.</summary>
    public bool IsInspectorEditing => Inspector != null && SelectedRow is { Transaction.IsTransfer: false };

    /// <summary>A transfer is selected: transfers cannot be edited as a single booking.</summary>
    public bool IsInspectorTransfer => SelectedRow is { Transaction.IsTransfer: true };

    public bool IsInspectorEmpty => SelectedRow == null;

    public string InspectorLeerText => _loc.GetString(ResourceKeys.Lbl_InspectorLeer);

    public string InspectorTransferText => _loc.GetString(ResourceKeys.Err_UmbuchungNichtBearbeitbar);

    public string DatumSortIndicator => TransactionTable.Indicator(TransactionSortColumn.Datum, SortColumn, SortAscending);
    public string TitelSortIndicator => TransactionTable.Indicator(TransactionSortColumn.Titel, SortColumn, SortAscending);
    public string KategorieSortIndicator => TransactionTable.Indicator(TransactionSortColumn.Kategorie, SortColumn, SortAscending);
    public string KontoSortIndicator => TransactionTable.Indicator(TransactionSortColumn.Konto, SortColumn, SortAscending);
    public string BetragSortIndicator => TransactionTable.Indicator(TransactionSortColumn.Betrag, SortColumn, SortAscending);

    /// <summary>Header click: same column flips the direction, a new column starts with its default direction.</summary>
    [RelayCommand]
    private void SortBy(string? column)
    {
        if (!Enum.TryParse<TransactionSortColumn>(column, ignoreCase: true, out var parsed))
            return;

        if (parsed == SortColumn)
        {
            SortAscending = !SortAscending;
        }
        else
        {
            SortColumn = parsed;
            SortAscending = TransactionTable.DefaultAscending(parsed);
        }

        SetDesktopRows(TransactionTable.Sort(DesktopRows, SortColumn, SortAscending, System.Globalization.CultureInfo.CurrentCulture));
    }

    private void SetDesktopRows(List<TransactionTableRow> sorted)
    {
        DesktopRows = new ObservableCollection<TransactionTableRow>(sorted);
        DesktopGroups = new ObservableCollection<TransactionTableGroup>(TransactionTableGrouping.Group(
            sorted,
            SortColumn,
            System.Globalization.CultureInfo.CurrentCulture,
            Finanzuebersicht.Core.Services.CurrencyCulture.Instance,
            DateTime.Today));
    }

    [RelayCommand]
    private async Task SelectRow(TransactionTableRow? row)
    {
        if (ReferenceEquals(row, SelectedRow))
            return;

        var targetId = row?.Transaction.Id;
        switch (await ConfirmLeaveInspectorAsync())
        {
            case LeaveInspector.Stay:
                return;
            case LeaveInspector.Saved:
                // The save reloaded the month: pick the clicked row from the new rows.
                row = targetId == null ? null : DesktopRows.FirstOrDefault(r => r.Transaction.Id == targetId);
                break;
        }

        if (SelectedRow != null)
            SelectedRow.IsSelected = false;
        if (row != null)
            row.IsSelected = true;
        SelectedRow = row;
        await LoadInspectorAsync();
    }

    private enum LeaveInspector { Continue, Saved, Stay }

    /// <summary>
    /// Before another row replaces the inspector content: unsaved edits are saved or discarded
    /// on request. A failed save keeps the current row so nothing is lost.
    /// </summary>
    private async Task<LeaveInspector> ConfirmLeaveInspectorAsync()
    {
        if (Inspector == null || !IsInspectorEditing || !Inspector.HasUnsavedChanges)
            return LeaveInspector.Continue;

        var save = await _dialogService.ShowConfirmationAsync(
            _loc.GetString(ResourceKeys.Dlg_UngespeicherteAenderungen),
            _loc.GetString(ResourceKeys.Dlg_UngespeicherteAenderungenFrage, SelectedRow!.Titel),
            _loc.GetString(ResourceKeys.Btn_Speichern),
            _loc.GetString(ResourceKeys.Btn_Verwerfen));
        if (!save)
            return LeaveInspector.Continue;

        if (!await Inspector.TrySaveAsync())
            return LeaveInspector.Stay;

        await ReloadCurrentAsync();
        return LeaveInspector.Saved;
    }

    /// <summary>Fills the inspector form from the selected row. Unsaved edits of the previous row are dropped.</summary>
    private async Task LoadInspectorAsync()
    {
        if (Inspector == null || SelectedRow is not { Transaction.IsTransfer: false } row)
            return;

        try
        {
            await Inspector.LoadForEditAsync(row.Transaction);
        }
        catch (Exception ex)
        {
            LogError(nameof(LoadInspectorAsync), ex);
        }
    }

    private bool CanEditSelected() => IsInspectorEditing;

    private bool CanDeleteSelected() => SelectedRow != null;

    /// <summary>Saves the inspector form (⌘S or button) and reloads the month; the row stays selected.</summary>
    [RelayCommand(CanExecute = nameof(CanEditSelected))]
    private async Task SaveInspector()
    {
        if (Inspector == null || !IsInspectorEditing)
            return;

        if (await Inspector.TrySaveAsync())
            await ReloadCurrentAsync();
    }

    /// <summary>Reloads what is on screen: search results in search/Gesamt mode, otherwise the month.</summary>
    private Task ReloadCurrentAsync() => IsSearchActive ? ExecuteSearchAsync() : LoadTransaktionen();

    /// <summary>Discards unsaved inspector edits and shows the stored values again.</summary>
    [RelayCommand(CanExecute = nameof(CanEditSelected))]
    private async Task RevertInspector() => await LoadInspectorAsync();

    [RelayCommand(CanExecute = nameof(CanDeleteSelected))]
    private async Task DeleteSelected()
    {
        if (SelectedRow != null)
            await DeleteTransaktion(SelectedRow.Transaction);
    }

    /// <summary>Rebuilds the table rows from the month groups, keeping sort order and the selected transaction.</summary>
    private void RebuildDesktopRows()
    {
        var selectedId = SelectedRow?.Transaction.Id;
        // Search / Gesamt mode shows its results in the same table (and inspector).
        var source = IsSearchActive ? SearchErgebnisGruppen : TransaktionsGruppen;
        var rows = TransactionTable.BuildRows(
            source.SelectMany(g => g),
            CategoryNameMap,
            AccountMap,
            System.Globalization.CultureInfo.CurrentCulture,
            Finanzuebersicht.Core.Services.CurrencyCulture.Instance);
        SetDesktopRows(TransactionTable.Sort(rows, SortColumn, SortAscending, System.Globalization.CultureInfo.CurrentCulture));

        // Keep the selection on the new row object without refilling the inspector,
        // so a reload (currency change, data change elsewhere) does not reset the form.
        var kept = selectedId == null ? null : DesktopRows.FirstOrDefault(r => r.Transaction.Id == selectedId);
        if (kept != null)
            kept.IsSelected = true;
        SelectedRow = kept;
    }

    // --- Suche & Filter ---

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsSearchActive))]
    [NotifyPropertyChangedFor(nameof(IsMonthMode))]
    [NotifyPropertyChangedFor(nameof(ShowTransactionTemplates))]
    [NotifyPropertyChangedFor(nameof(IsGesamtChipActive))]
    [NotifyPropertyChangedFor(nameof(IsCurrentMonthChipActive))]
    private string searchText = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsFilterActive))]
    [NotifyPropertyChangedFor(nameof(IsSearchActive))]
    [NotifyPropertyChangedFor(nameof(IsMonthMode))]
    [NotifyPropertyChangedFor(nameof(ShowTransactionTemplates))]
    [NotifyPropertyChangedFor(nameof(IsGesamtChipActive))]
    [NotifyPropertyChangedFor(nameof(IsCurrentMonthChipActive))]
    private string? selectedKategorieId = null;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsFilterActive))]
    [NotifyPropertyChangedFor(nameof(IsSearchActive))]
    [NotifyPropertyChangedFor(nameof(IsMonthMode))]
    [NotifyPropertyChangedFor(nameof(ShowTransactionTemplates))]
    [NotifyPropertyChangedFor(nameof(IsGesamtChipActive))]
    [NotifyPropertyChangedFor(nameof(IsCurrentMonthChipActive))]
    private TransactionTypeFilter selectedTypFilter = TransactionTypeFilter.Alle;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsFilterActive))]
    [NotifyPropertyChangedFor(nameof(IsSearchActive))]
    [NotifyPropertyChangedFor(nameof(IsMonthMode))]
    [NotifyPropertyChangedFor(nameof(ShowTransactionTemplates))]
    [NotifyPropertyChangedFor(nameof(IsGesamtChipActive))]
    [NotifyPropertyChangedFor(nameof(IsCurrentMonthChipActive))]
    private DateTime? vonDatum = null;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsFilterActive))]
    [NotifyPropertyChangedFor(nameof(IsSearchActive))]
    [NotifyPropertyChangedFor(nameof(IsMonthMode))]
    [NotifyPropertyChangedFor(nameof(ShowTransactionTemplates))]
    [NotifyPropertyChangedFor(nameof(IsGesamtChipActive))]
    [NotifyPropertyChangedFor(nameof(IsCurrentMonthChipActive))]
    private DateTime? bisDatum = null;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsSearchActive))]
    [NotifyPropertyChangedFor(nameof(IsMonthMode))]
    [NotifyPropertyChangedFor(nameof(ShowTransactionTemplates))]
    [NotifyPropertyChangedFor(nameof(IsGesamtChipActive))]
    [NotifyPropertyChangedFor(nameof(IsCurrentMonthChipActive))]
    private bool isGesamtMode;

    [ObservableProperty]
    private bool isFilterPanelOpen;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSearchResults))]
    private ObservableCollection<TransactionGroup> searchErgebnisGruppen = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSearchResults))]
    [NotifyPropertyChangedFor(nameof(SearchCountText))]
    private int totalSearchCount;

    [ObservableProperty]
    private ObservableCollection<KategorieFilterItem> availableKategorien = [];

    [ObservableProperty]
    private ObservableCollection<KategorieFilterItem> availableKonten = [];

    public bool IsFilterActive =>
        SelectedKategorieId != null ||
        SelectedAccountId != null ||
        SelectedTypFilter != TransactionTypeFilter.Alle ||
        IsDateFilterEnabled;

    public bool IsSearchActive =>
        IsGesamtMode ||
        !string.IsNullOrWhiteSpace(SearchText) ||
        IsFilterActive;

    public bool IsMonthMode => !IsSearchActive;

    public bool IsCurrentMonthChipActive => IsMonthMode;
    public bool IsGesamtChipActive => IsSearchActive;

    public string VormonatChipLabel =>
        AktuellerMonat.AddMonths(-1).ToString("MMMM", System.Globalization.CultureInfo.CurrentCulture);

    public string NaechsterChipLabel =>
        AktuellerMonat.AddMonths(1).ToString("MMMM", System.Globalization.CultureInfo.CurrentCulture);

    public string GesamtChipLabel => _loc.GetString(ResourceKeys.Lbl_Gesamt);

    public bool HasSearchResults => SearchErgebnisGruppen.Count > 0;

    public string SearchCountText => _loc.GetString(ResourceKeys.Lbl_SuchergebnisseAnzahl, TotalSearchCount);

    public string[] TypFilterItems =>
    [
        _loc.GetString(ResourceKeys.Lbl_AlleTypen),
        _loc.GetString(ResourceKeys.Lbl_Einnahmen),
        _loc.GetString(ResourceKeys.Lbl_Ausgaben)
    ];

    // --- Picker-Hilfsfelder ---

    [ObservableProperty]
    private KategorieFilterItem? selectedKategorieFilterItem;

    [ObservableProperty]
    private KategorieFilterItem? selectedKontoFilterItem;

    [ObservableProperty]
    private string? selectedAccountId = null;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsFilterActive))]
    [NotifyPropertyChangedFor(nameof(IsSearchActive))]
    [NotifyPropertyChangedFor(nameof(IsMonthMode))]
    [NotifyPropertyChangedFor(nameof(ShowTransactionTemplates))]
    [NotifyPropertyChangedFor(nameof(IsGesamtChipActive))]
    [NotifyPropertyChangedFor(nameof(IsCurrentMonthChipActive))]
    private bool isDateFilterEnabled;

    [ObservableProperty]
    private DateTime vonDatumPicker = new DateTime(DateTime.Today.Year, 1, 1);

    [ObservableProperty]
    private DateTime bisDatumPicker = DateTime.Today;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasUncategorizedTransactions))]
    [NotifyPropertyChangedFor(nameof(UncategorizedBadgeText))]
    private int uncategorizedCount;

    public bool HasUncategorizedTransactions => UncategorizedCount > 0;

    public string UncategorizedBadgeText => UncategorizedCount > 0
        ? _loc.GetString(ResourceKeys.Btn_UnkategorisiertFilter, UncategorizedCount)
        : _loc.GetString(ResourceKeys.Btn_UnkategorisiertFilterZero);

    // Typ-Filter als Index (0=Alle, 1=Einnahmen, 2=Ausgaben) für Picker
    private int _selectedTypIndex;

    [ObservableProperty]
    private string? selectedTypFilterItem;

    public int SelectedTypIndex
    {
        get => _selectedTypIndex;
        set
        {
            if (SetProperty(ref _selectedTypIndex, value))
            {
                SelectedTypFilter = value switch
                {
                    1 => TransactionTypeFilter.Einnahme,
                    2 => TransactionTypeFilter.Ausgabe,
                    _ => TransactionTypeFilter.Alle
                };

                var items = TypFilterItems;
                if (value >= 0 && value < items.Length)
                    SelectedTypFilterItem = items[value];
            }
        }
    }

    partial void OnSelectedTypFilterItemChanged(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return;

        var idx = Array.IndexOf(TypFilterItems, value);
        if (idx >= 0 && idx != _selectedTypIndex)
            SelectedTypIndex = idx;
    }

    partial void OnSelectedKategorieFilterItemChanged(KategorieFilterItem? value)
    {
        SelectedKategorieId = value?.Id;
    }

    partial void OnSelectedKontoFilterItemChanged(KategorieFilterItem? value)
    {
        SelectedAccountId = value?.Id;
    }

    partial void OnIsDateFilterEnabledChanged(bool value)
    {
        VonDatum = value ? VonDatumPicker : null;
        BisDatum = value ? BisDatumPicker : null;
        TriggerSearchDebounced();
    }

    partial void OnVonDatumPickerChanged(DateTime value)
    {
        if (IsDateFilterEnabled) VonDatum = value;
    }

    partial void OnBisDatumPickerChanged(DateTime value)
    {
        if (IsDateFilterEnabled) BisDatum = value;
    }

    protected override void OnMonatAnzeigeUpdated()
    {
        OnPropertyChanged(nameof(VormonatChipLabel));
        OnPropertyChanged(nameof(NaechsterChipLabel));
        OnPropertyChanged(nameof(AktuellerMonatName));
        OnPropertyChanged(nameof(VergleichText));
        OnPropertyChanged(nameof(MonatsVergleichBeschreibung));
    }

    protected override async Task OnMonthChangedAsync()
    {
        if (IsSearchActive)
            await ExitToMonthModeAsync();
        else
            await LoadTransaktionen();
    }

    partial void OnSearchTextChanged(string value) => TriggerSearchDebounced();
    partial void OnSelectedKategorieIdChanged(string? value) => TriggerSearchDebounced();
    partial void OnSelectedAccountIdChanged(string? value) => TriggerSearchDebounced();
    partial void OnSelectedTypFilterChanged(TransactionTypeFilter value) => TriggerSearchDebounced();
    partial void OnVonDatumChanged(DateTime? value) => TriggerSearchDebounced();
    partial void OnBisDatumChanged(DateTime? value) => TriggerSearchDebounced();

    private void TriggerSearchDebounced() =>
        _searchCoordinator.TriggerDebounced(ExecuteSearchAsync);

    private async Task ExecuteSearchAsync(int version = -1)
    {
        if (!IsSearchActive)
        {
            SearchErgebnisGruppen = [];
            TotalSearchCount = 0;
            return;
        }

        var query = new SearchTransactionsQuery(
            SearchText: SearchText.Trim(),
            KategorieId: SelectedKategorieId,
            AccountId: SelectedAccountId,
            Typ: SelectedTypFilter,
            VonDatum: VonDatum,
            BisDatum: BisDatum);

        IsLoading = true;
        var clearLoading = true;
        try
        {
            var outcome = await _searchCoordinator.ExecuteSearchAsync(query, isSearchActive: true, version);
            switch (outcome.Status)
            {
                case TransactionSearchExecuteStatus.Stale:
                    clearLoading = false;
                    break;
                case TransactionSearchExecuteStatus.Error:
                    SearchErgebnisGruppen = [];
                    TotalSearchCount = 0;
                    RebuildDesktopRows();
                    await _searchCoordinator.ShowSearchFailedAlertAsync();
                    break;
                case TransactionSearchExecuteStatus.Success:
                    var result = outcome.Result!;
                    SearchErgebnisGruppen = new ObservableCollection<TransactionGroup>(result.Gruppen);
                    TotalSearchCount = result.TotalCount;
                    IconMap = result.IconMap;
                    CategoryNameMap = result.CategoryNameMap;
                    ColorMap = result.ColorMap;
                    AccountMap = result.AccountMap;
                    RebuildDesktopRows();
                    break;
            }
        }
        finally
        {
            if (clearLoading)
                IsLoading = false;
        }
    }

    [RelayCommand]
    private void ToggleFilterPanel() => IsFilterPanelOpen = !IsFilterPanelOpen;

    [RelayCommand]
    private async Task EnterGesamtMode()
    {
        IsGesamtMode = true;
        await ExecuteSearchAsync();
    }

    [RelayCommand]
    private async Task SelectCurrentMonthChip()
    {
        if (IsMonthMode)
            return;

        await ExitToMonthModeAsync();
    }

    [RelayCommand]
    private async Task ClearSearch() => await ExitToMonthModeAsync();

    /// <summary>
    /// Leaves search/Gesamt/filter state and returns to plain month mode, matching
    /// the spec: tapping a month chip (or clearing search) always shows the current
    /// month's transactions with no filters left active.
    /// </summary>
    private async Task ExitToMonthModeAsync()
    {
        _searchCoordinator.CancelPending();
        IsGesamtMode = false;
        SearchText = string.Empty;
        SelectedKategorieId = null;
        SelectedKategorieFilterItem = AvailableKategorien.FirstOrDefault();
        SelectedAccountId = null;
        SelectedKontoFilterItem = AvailableKonten.FirstOrDefault();
        SelectedTypFilter = TransactionTypeFilter.Alle;
        SelectedTypIndex = 0;
        IsDateFilterEnabled = false;
        VonDatumPicker = new DateTime(DateTime.Today.Year, 1, 1);
        BisDatumPicker = DateTime.Today;
        VonDatum = null;
        BisDatum = null;
        IsFilterPanelOpen = false;
        SearchErgebnisGruppen = [];
        TotalSearchCount = 0;
        await LoadTransaktionen();
    }

    private async Task LoadKategorienAsync()
    {
        var items = await _searchCoordinator.LoadCategoryFilterItemsAsync();
        AvailableKategorien = items;
        SelectedKategorieFilterItem = items[0];
        SelectedTypFilterItem ??= TypFilterItems[SelectedTypIndex];
    }

    private async Task LoadKontenAsync()
    {
        var items = await _searchCoordinator.LoadAccountFilterItemsAsync(SelectedAccountId);
        AvailableKonten = items;
        SelectedKontoFilterItem = _searchCoordinator.ResolveSelectedAccountItem(items, SelectedAccountId);
    }

    [RelayCommand]
    private async Task LoadTransaktionen()
    {
        CurrencyRefreshRegistry.Register(this);
        HookAccountFilter();
        if (IsLoading)
        {
            // Overlapping OnAppearing + DataChanged (widget inbox) must not drop the second load.
            _reloadQueued = true;
            return;
        }

        IsLoading = true;
        try
        {
            do
            {
                _reloadQueued = false;
                var data = SelectedAccountId != null
                    ? await _loadTransactionsMonthUseCase.ExecuteAsync(AktuellerMonat, SelectedAccountId)
                    : await _loadTransactionsMonthUseCase.ExecuteForAccountsAsync(AktuellerMonat, _accountFilter?.AccountIds.ToList());
                TransaktionsGruppen = new ObservableCollection<TransactionGroup>(data.Gruppen);
                IconMap = data.IconMap;
                CategoryNameMap = data.CategoryNameMap;
                ColorMap = data.ColorMap;
                AccountMap = data.AccountMap;
                OnPropertyChanged(nameof(AccountFilterText));
                MonatsVergleich = new MonthExpenseComparison(data.AusgabenMonat, data.AusgabenVormonat);
                RebuildDesktopRows();

                if (AvailableKategorien.Count == 0)
                    await LoadKategorienAsync();
                if (AvailableKonten.Count == 0)
                    await LoadKontenAsync();

                await LoadTemplatesAsync();
                await RefreshUncategorizedCountAsync();
            } while (_reloadQueued);
        }
        catch (Exception ex)
        {
            LogError(nameof(LoadTransaktionen), ex);
            await _dialogService.ShowAlertAsync(
                _loc.GetString(ResourceKeys.Err_Titel),
                _loc.GetString(ResourceKeys.Err_LadenFehlgeschlagen, ex.Message),
                _loc.GetString(ResourceKeys.Btn_OK));
        }
        finally
        {
            IsLoading = false;
        }
    }

    private async Task RefreshUncategorizedCountAsync()
    {
        if (_countUncategorizedTransactionsUseCase == null)
        {
            UncategorizedCount = 0;
            return;
        }

        try
        {
            UncategorizedCount = await _countUncategorizedTransactionsUseCase.ExecuteAsync();
        }
        catch (Exception ex)
        {
            LogError(nameof(RefreshUncategorizedCountAsync), ex);
            UncategorizedCount = 0;
        }
    }

    private async Task LoadTemplatesAsync()
    {
        TransactionTemplates = await _templatesCoordinator.LoadAsync();
    }

    [RelayCommand]
    private async Task DeleteTransaktion(Transaction transaktion)
    {
        var dialogTitle = transaktion.IsTransfer
            ? _loc.GetString(ResourceKeys.Dlg_UmbuchungLoeschen)
            : _loc.GetString(ResourceKeys.Dlg_TransaktionLoeschen);
        var dialogText = transaktion.IsTransfer
            ? _loc.GetString(ResourceKeys.Dlg_UmbuchungLoeschenFrage, transaktion.Titel)
            : _loc.GetString(ResourceKeys.Dlg_TransaktionLoeschenFrage, transaktion.Titel);
        var confirm = await _dialogService.ShowConfirmationAsync(
            dialogTitle,
            dialogText,
            _loc.GetString(ResourceKeys.Btn_Ja), _loc.GetString(ResourceKeys.Btn_Nein));
        if (!confirm) return;

        try
        {
            if (transaktion.IsTransfer && !string.IsNullOrWhiteSpace(transaktion.TransferGroupId))
            {
                await _deleteTransactionUseCase.ExecuteTransferGroupAsync(transaktion.TransferGroupId);
            }
            else
            {
                var snapshot = CloneTransaction(transaktion);
                await _deleteTransactionUseCase.ExecuteAsync(transaktion.Id);

                // TransactionGroup is a plain List — mutating it does not refresh CollectionView.
                // Reload the month list so the row disappears immediately.
                await ReloadCurrentAsync();
                _appEvents.NotifyDataChanged();
                await _feedbackService.ShowSnackbarAsync(
                    _loc.GetString(ResourceKeys.Msg_Geloescht),
                    _loc.GetString(ResourceKeys.Btn_Rueckgaengig),
                    async () =>
                    {
                        await _restoreTransactionUseCase.ExecuteAsync(snapshot);
                        await ReloadCurrentAsync();
                        _appEvents.NotifyDataChanged();
                    });
                return;
            }

            await ReloadCurrentAsync();
            _appEvents.NotifyDataChanged();
            await _feedbackService.ShowSnackbarAsync(_loc.GetString(ResourceKeys.Msg_Geloescht));
        }
        catch (Exception ex)
        {
            LogError($"DeleteTransaktion failed for {transaktion.Id}", ex);
            await _dialogService.ShowAlertAsync(
                _loc.GetString(ResourceKeys.Err_Titel),
                _loc.GetString(ResourceKeys.Err_LoeschenFehlgeschlagen, ex.Message),
                _loc.GetString(ResourceKeys.Btn_OK));
        }
    }

    [RelayCommand]
    private async Task GoToDetail(Transaction? transaktion)
    {
        try
        {
            if (transaktion?.IsTransfer == true)
            {
                await _dialogService.ShowAlertAsync(
                    _loc.GetString(ResourceKeys.Err_Titel),
                    _loc.GetString(ResourceKeys.Err_UmbuchungNichtBearbeitbar),
                    _loc.GetString(ResourceKeys.Btn_OK));
                return;
            }

            if (transaktion == null)
            {
                await _createTransactionViewModel.ResetForCreateAsync();
                if (await _transactionCreateSheetService.ShowAsync(_createTransactionViewModel))
                    await LoadTransaktionenCommand.ExecuteAsync(null);
                return;
            }

            _logger?.LogDebug("GoToDetail called for transaction {Id}", transaktion.Id);

            var parameter = new Dictionary<string, object>
            {
                [NavigationQueryKeys.TransactionId] = transaktion.Id
            };

            if (_navigationService == null)
            {
                LogError("GoToDetail: navigation service is null");
                return;
            }

            await _navigationService.GoToAsync(Routes.TransactionDetail, parameter);
        }
        catch (Exception ex)
        {
            LogError("GoToDetail failed", ex);
        }
    }

    [RelayCommand]
    private async Task DuplicateTransaktion(Transaction transaktion)
    {
        if (transaktion == null) return;

        await _navigationService.GoToAsync(Routes.TransactionDetail, new Dictionary<string, object>
        {
            [NavigationQueryKeys.DuplicateTransaction] = transaktion
        });
    }

    [RelayCommand]
    private async Task CreateFromTemplate(TransactionTemplate template)
    {
        await _templatesCoordinator.CreateFromTemplateAsync(template);
        await LoadTemplatesAsync();
    }

    [RelayCommand]
    private async Task GoToTransfer()
    {
        await _createTransferViewModel.ResetForCreateAsync();
        if (await _transferCreateSheetService.ShowAsync(_createTransferViewModel))
            await LoadTransaktionenCommand.ExecuteAsync(null);
    }

    [RelayCommand]
    private async Task QuickCapture()
    {
        try
        {
            _quickExpenseCaptureViewModel.Reset();
            if (await _quickExpenseCaptureSheetService.ShowAsync(_quickExpenseCaptureViewModel))
                await LoadTransaktionenCommand.ExecuteAsync(null);
        }
        catch (Exception ex)
        {
            LogError(nameof(QuickCapture), ex);
            await _dialogService.ShowAlertAsync(
                _loc.GetString(ResourceKeys.Err_Titel),
                _loc.GetString(ResourceKeys.Err_SpeichernFehlgeschlagen, ex.Message),
                _loc.GetString(ResourceKeys.Btn_OK));
        }
    }

    [RelayCommand]
    private async Task FilterUncategorized()
    {
        if (_uncategorizedCategoryService == null)
            return;

        var id = await _uncategorizedCategoryService.FindIdAsync();
        if (string.IsNullOrWhiteSpace(id))
        {
            await _dialogService.ShowAlertAsync(
                _loc.GetString(ResourceKeys.Err_Titel),
                _loc.GetString(ResourceKeys.Msg_KeineUnkategorisierten),
                _loc.GetString(ResourceKeys.Btn_OK));
            return;
        }

        IsFilterPanelOpen = false;
        SelectedKategorieFilterItem = AvailableKategorien.FirstOrDefault(k => k.Id == id)
            ?? new KategorieFilterItem(id, _loc.GetString(ResourceKeys.Lbl_ImportStatusUnkategorisiert));
        SelectedKategorieId = id;
    }

    [RelayCommand]
    private async Task DeleteTemplate(TransactionTemplate template)
    {
        if (await _templatesCoordinator.DeleteAsync(template))
            await LoadTemplatesAsync();
    }

    [RelayCommand]
    private async Task ImportCsv()
        => await _importCoordinator.ImportCsvAsync(SelectedAccountId);

    public void RefreshCurrencyDisplay()
    {
        CurrencyDisplayRefresh.RebindTransactionGroups(TransaktionsGruppen);
        CurrencyDisplayRefresh.RebindTransactionGroups(SearchErgebnisGruppen);
        OnPropertyChanged(nameof(AusgabenMonatText));
        OnPropertyChanged(nameof(MonatsVergleichBeschreibung));
        RebuildDesktopRows();
        if (TransactionTemplates.Count > 0)
            TransactionTemplates = CurrencyDisplayRefresh.Clone(TransactionTemplates);
    }

    private static Transaction CloneTransaction(Transaction source) => new()
    {
        Id = source.Id,
        Betrag = source.Betrag,
        Titel = source.Titel,
        Datum = source.Datum,
        KategorieId = source.KategorieId,
        Typ = source.Typ,
        DauerauftragId = source.DauerauftragId,
        AccountId = source.AccountId,
        IsTransfer = source.IsTransfer,
        TransferGroupId = source.TransferGroupId,
        Verwendungszweck = source.Verwendungszweck,
        SparZielId = source.SparZielId
    };
}
