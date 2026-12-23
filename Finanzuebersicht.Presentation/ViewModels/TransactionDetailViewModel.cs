using Finanzuebersicht.Core.Licensing;
using System.Collections.ObjectModel;
using Microsoft.Extensions.Logging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Finanzuebersicht.Application.UseCases.SparZiele;
using Finanzuebersicht.Application.UseCases.Transactions;
using Finanzuebersicht.Models;
using Finanzuebersicht.Navigation;
using Finanzuebersicht.Resources.Strings;

namespace Finanzuebersicht.ViewModels;

public partial class TransactionDetailViewModel(
    SaveTransactionDetailUseCase saveTransactionDetailUseCase,
    LoadTransactionDetailDataUseCase loadTransactionDetailDataUseCase,
    GetTransactionByIdUseCase getTransactionByIdUseCase,
    LoadSparZieleUseCase loadSparZieleUseCase,
    ITransactionValidationService validationService,
    ILocalizationService localizationService,
    INavigationService navigationService,
    IDialogService dialogService,
    IFeedbackService feedbackService,
    IAppEvents appEvents,
    ILogger<TransactionDetailViewModel>? logger = null,
    Finanzuebersicht.Core.Services.IClock? clock = null,
    SaveTransactionTemplateUseCase? saveTransactionTemplateUseCase = null,
    IProOverviewService? proOverview = null,
    LoadTransactionTemplatesUseCase? loadTransactionTemplatesUseCase = null,
    UseTransactionTemplateUseCase? useTransactionTemplateUseCase = null) : ObservableObject, IAutoLoadViewModel, IApplyQueryAttributes
{
    private readonly SaveTransactionDetailUseCase _saveTransactionDetailUseCase = saveTransactionDetailUseCase;
    private readonly LoadTransactionDetailDataUseCase _loadTransactionDetailDataUseCase = loadTransactionDetailDataUseCase;
    private readonly GetTransactionByIdUseCase _getTransactionByIdUseCase = getTransactionByIdUseCase;
    private readonly LoadSparZieleUseCase _loadSparZieleUseCase = loadSparZieleUseCase;
    private readonly ITransactionValidationService _validationService = validationService;
    private Transaction? _existingTransaction;
    private string? _selectedKategorieId;
    private string? _selectedAccountId;
    private string? _selectedSparZielId;
    private readonly ILocalizationService _loc = localizationService;
    private readonly INavigationService _navigationService = navigationService;
    private readonly IDialogService _dialogService = dialogService;
    private readonly IFeedbackService _feedbackService = feedbackService;
    private readonly IAppEvents _appEvents = appEvents;
    private readonly ILogger<TransactionDetailViewModel>? _logger = logger;
    private readonly Finanzuebersicht.Core.Services.IClock _clock = clock ?? Finanzuebersicht.Core.Services.SystemClock.Instance;
    private readonly SaveTransactionTemplateUseCase? _saveTransactionTemplateUseCase = saveTransactionTemplateUseCase;
    private readonly LoadTransactionTemplatesUseCase? _loadTransactionTemplatesUseCase = loadTransactionTemplatesUseCase;
    private readonly UseTransactionTemplateUseCase? _useTransactionTemplateUseCase = useTransactionTemplateUseCase;

    public System.Windows.Input.ICommand AutoLoadCommand => LoadKategorienCommand;

    [ObservableProperty]
    private string betragText = string.Empty;

    [ObservableProperty]
    private string titel = string.Empty;

    [ObservableProperty]
    private string verwendungszweck = string.Empty;

    [ObservableProperty]
    private DateTime datum = Finanzuebersicht.Core.Services.SystemClock.Instance.Today;

    [ObservableProperty]
    private Category? selectedKategorie;

    [ObservableProperty]
    private Account? selectedAccount;

    [ObservableProperty]
    private TransactionType typ = TransactionType.Ausgabe;

    [ObservableProperty]
    private ObservableCollection<Category> kategorien = [];

    [ObservableProperty]
    private ObservableCollection<Account> accounts = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSparZiele))]
    private ObservableCollection<SparZiel> sparZiele = [];

    public bool HasSparZiele => SparZiele.Count > 0;

    /// <summary>Templates offered as chips in the create sheet; empty while editing an existing transaction.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasTemplates))]
    private ObservableCollection<TransactionTemplate> templates = [];

    public bool HasTemplates => Templates.Count > 0;

    public string PageTitle => _loc.GetString(ResourceKeys.Title_Transaktion);

    [ObservableProperty]
    private SparZiel? selectedSparZiel;

    public Transaction? Transaction
    {
        set
        {
            if (value != null)
            {
                _ = LoadExistingSelectionAsync(value);
            }
        }
    }

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (TryGetStringId(query, NavigationQueryKeys.TransactionId, out var transactionId))
        {
            _ = LoadExistingByIdAsync(transactionId);
            return;
        }

        if (query.TryGetValue(NavigationQueryKeys.Transaction, out var val) && val is Transaction t)
        {
            Transaction = t;
        }
        else if (query.TryGetValue(NavigationQueryKeys.DuplicateTransaction, out var duplicateVal) && duplicateVal is Transaction duplicate)
        {
            ApplyTransactionDraft(duplicate, _clock.Today);
        }
        else if (query.TryGetValue(NavigationQueryKeys.TransactionTemplate, out var templateVal) && templateVal is TransactionTemplate template)
        {
            ApplyTemplateDraft(template);
        }
        else if (query.TryGetValue(NavigationQueryKeys.SparZielContribution, out var contributionVal) && contributionVal is SparZiel sparZiel)
        {
            ApplySparZielContribution(sparZiel);
        }
    }

    private async Task LoadExistingByIdAsync(string transactionId)
    {
        try
        {
            var transaction = await _getTransactionByIdUseCase.ExecuteAsync(transactionId);
            if (transaction is not null)
                Transaction = transaction;
        }
        catch (Exception ex)
        {
            _logger?.LogError(ex, "TransactionDetailViewModel: LoadExistingByIdAsync failed for {Id}", transactionId);
        }
    }

    private static bool TryGetStringId(IDictionary<string, object> query, string key, out string id)
    {
        if (query.TryGetValue(key, out var value) && value is string s && !string.IsNullOrWhiteSpace(s))
        {
            id = s;
            return true;
        }

        id = string.Empty;
        return false;
    }

    [RelayCommand]
    private async Task LoadKategorien()
    {
        var version = _formVersion;
        var data = await _loadTransactionDetailDataUseCase.ExecuteAsync(
            _selectedKategorieId ?? _existingTransaction?.KategorieId,
            _selectedAccountId ?? _existingTransaction?.AccountId);
        var summaries = await _loadSparZieleUseCase.ExecuteAsync();

        // The form shows another transaction by now; that one has its own load.
        if (version != _formVersion)
            return;

        // Closing a selection popup makes the page reappear and reload on iPhone: keep what the user picked.
        Kategorien = new ObservableCollection<Category>(data.Kategorien);
        SelectedKategorie = Kategorien.FirstOrDefault(k => k.Id == SelectedKategorie?.Id) ?? data.SelectedKategorie;
        Accounts = new ObservableCollection<Account>(data.Accounts);
        SelectedAccount = Accounts.FirstOrDefault(a => a.Id == SelectedAccount?.Id) ?? data.SelectedAccount;
        SparZiele = new ObservableCollection<SparZiel>(summaries.Select(s => s.SparZiel));
        var sparZielId = SelectedSparZiel?.Id ?? _selectedSparZielId;
        SelectedSparZiel = SparZiele.FirstOrDefault(z => z.Id == sparZielId);
    }

    [RelayCommand]
    private void SetTyp(string typName)
    {
        Typ = typName == "Einnahme" ? TransactionType.Einnahme : TransactionType.Ausgabe;
    }

    [RelayCommand]
    private async Task Save()
    {
        if (await TrySaveAsync())
            await _navigationService.GoBackAsync();
    }

    /// <summary>
    /// Shows an existing transaction for editing (Mac inspector). Reloads categories, accounts and
    /// savings goals so the pickers match this transaction, also when they were loaded before.
    /// </summary>
    public async Task LoadForEditAsync(Transaction transaction)
    {
        // Until the pickers are loaded the form must neither count as changed nor show the selection of the
        // previous transaction, which a save would write into this one.
        var version = ++_formVersion;
        _editSnapshot = null;
        Templates = [];
        SelectedKategorie = null;
        SelectedAccount = null;
        SelectedSparZiel = null;
        _existingTransaction = transaction;
        _selectedKategorieId = transaction.KategorieId;
        _selectedAccountId = transaction.AccountId;
        _selectedSparZielId = transaction.SparZielId;
        BetragText = transaction.Betrag.ToString("F2", System.Globalization.CultureInfo.CurrentCulture);
        Titel = transaction.Titel;
        Verwendungszweck = transaction.Verwendungszweck ?? string.Empty;
        Datum = transaction.Datum;
        Typ = transaction.Typ;
        await LoadKategorien();
        if (version == _formVersion)
            _editSnapshot = CaptureEditState();
    }

    private EditState? _editSnapshot;

    /// <summary>Counts up whenever the form shows something else, so a slower earlier load is dropped.</summary>
    private int _formVersion;

    private sealed record EditState(
        string BetragText, string Titel, string Verwendungszweck, DateTime Datum,
        TransactionType Typ, string? KategorieId, string? AccountId, string? SparZielId);

    private EditState CaptureEditState() => new(
        BetragText ?? string.Empty,
        Titel ?? string.Empty,
        Verwendungszweck ?? string.Empty,
        Datum.Date,
        Typ,
        SelectedKategorie?.Id,
        SelectedAccount?.Id,
        SelectedSparZiel?.Id);

    /// <summary>True when the form differs from what <see cref="LoadForEditAsync"/> loaded or the last save stored.</summary>
    public bool HasUnsavedChanges => _editSnapshot != null && _editSnapshot != CaptureEditState();

    public async Task ResetForCreateAsync()
    {
        _formVersion++;
        _editSnapshot = null;
        _existingTransaction = null;
        _selectedKategorieId = null;
        _selectedAccountId = null;
        _selectedSparZielId = null;
        BetragText = string.Empty;
        Titel = string.Empty;
        Verwendungszweck = string.Empty;
        Datum = _clock.Today;
        Typ = TransactionType.Ausgabe;
        SelectedKategorie = null;
        SelectedAccount = null;
        SelectedSparZiel = null;
        OnPropertyChanged(nameof(PageTitle));
        await LoadKategorienCommand.ExecuteAsync(null);
        await LoadTemplatesAsync();
    }

    private async Task LoadTemplatesAsync()
    {
        if (_loadTransactionTemplatesUseCase == null)
        {
            Templates = [];
            return;
        }

        var version = _formVersion;
        try
        {
            var list = await _loadTransactionTemplatesUseCase.ExecuteAsync();
            if (version == _formVersion && _existingTransaction == null)
                Templates = new ObservableCollection<TransactionTemplate>(list);
        }
        catch (Exception ex)
        {
            // Chips are a shortcut; the form works without them.
            _logger?.LogWarning(ex, "TransactionDetailViewModel: loading templates failed");
            Templates = [];
        }
    }

    /// <summary>Fills the create form from a template chip. Saving stays a separate step.</summary>
    [RelayCommand]
    private async Task ApplyTemplate(TransactionTemplate? template)
    {
        if (template == null || _existingTransaction != null)
            return;

        _selectedSparZielId = null;
        SelectedSparZiel = null;
        ApplyTemplateDraft(template);

        if (_useTransactionTemplateUseCase == null)
            return;
        try
        {
            await _useTransactionTemplateUseCase.ExecuteAsync(template);
        }
        catch (Exception ex)
        {
            _logger?.LogWarning(ex, "TransactionDetailViewModel: marking template {Id} as used failed", template.Id);
        }
    }

    public async Task<bool> TrySaveAsync()
    {
        try
        {
            if (!_validationService.TryValidate(
                    BetragText,
                    Titel,
                    SelectedKategorie != null,
                    System.Globalization.CultureInfo.CurrentCulture,
                    out var betrag,
                    out var error))
            {
                var message = error switch
                {
                    TransactionInputError.InvalidAmountFormat => _loc.GetString(ResourceKeys.Err_UngueltigerBetrag),
                    TransactionInputError.AmountMustBePositive => _loc.GetString(ResourceKeys.Err_BetragGroesserNull),
                    TransactionInputError.TitleRequired => _loc.GetString(ResourceKeys.Err_TitelErforderlich),
                    TransactionInputError.CategoryRequired => _loc.GetString(ResourceKeys.Err_KategorieErforderlich),
                    _ => _loc.GetString(ResourceKeys.Err_UngueltigerBetrag)
                };

                await _dialogService.ShowAlertAsync(
                    _loc.GetString(ResourceKeys.Err_Titel),
                    message,
                    _loc.GetString(ResourceKeys.Btn_OK));
                return false;
            }

            var result = await _saveTransactionDetailUseCase.ExecuteAsync(
                _existingTransaction,
                betrag,
                Titel,
                Datum,
                SelectedKategorie!.Id,
                SelectedAccount?.Id ?? _selectedAccountId,
                Typ,
                Verwendungszweck,
                SelectedSparZiel?.Id);

            if (!result.IsSuccess)
            {
                await UseCaseErrorPresenter.ShowAsync(_dialogService, _loc, result.Error!);
                return false;
            }

            if (_editSnapshot != null)
                _editSnapshot = CaptureEditState();
            _appEvents.NotifyDataChanged();
            await _feedbackService.ShowSnackbarAsync(_loc.GetString(ResourceKeys.Msg_Gespeichert));
            return true;
        }
        catch (Exception ex)
        {
            _logger?.LogError(ex, "Error saving transaction");
            await _dialogService.ShowAlertAsync(
                _loc.GetString(ResourceKeys.Err_Titel),
                _loc.GetString(ResourceKeys.Err_SpeichernFehlgeschlagen, ex.Message),
                _loc.GetString(ResourceKeys.Btn_OK));
            return false;
        }
    }

    [RelayCommand]
    private async Task SaveAsTemplate()
    {
        if (_saveTransactionTemplateUseCase == null) return;

        if (!_validationService.TryValidate(
                BetragText,
                Titel,
                SelectedKategorie != null,
                System.Globalization.CultureInfo.CurrentCulture,
                out var betrag,
                out var error))
        {
            var message = error switch
            {
                TransactionInputError.InvalidAmountFormat => _loc.GetString(ResourceKeys.Err_UngueltigerBetrag),
                TransactionInputError.AmountMustBePositive => _loc.GetString(ResourceKeys.Err_BetragGroesserNull),
                TransactionInputError.TitleRequired => _loc.GetString(ResourceKeys.Err_TitelErforderlich),
                TransactionInputError.CategoryRequired => _loc.GetString(ResourceKeys.Err_KategorieErforderlich),
                _ => _loc.GetString(ResourceKeys.Err_UngueltigerBetrag)
            };

            await _dialogService.ShowAlertAsync(
                _loc.GetString(ResourceKeys.Err_Titel),
                message,
                _loc.GetString(ResourceKeys.Btn_OK));
            return;
        }

        var template = new TransactionTemplate
        {
            Name = Titel,
            Titel = Titel,
            Betrag = betrag,
            KategorieId = SelectedKategorie!.Id,
            AccountId = SelectedAccount?.Id ?? _selectedAccountId,
            Typ = Typ,
            Verwendungszweck = Verwendungszweck ?? string.Empty
        };

        try
        {
            await _saveTransactionTemplateUseCase.ExecuteAsync(template);
        }
        catch (FeatureGateException ex)
        {
            await ProGate.ShowAsync(proOverview, _dialogService, _loc, ProOverviewRequest.FromGate(ex, _loc));
            return;
        }
        await _dialogService.ShowAlertAsync(
            _loc.GetString(ResourceKeys.Msg_VorlageGespeichert_Title),
            _loc.GetString(ResourceKeys.Msg_VorlageGespeichert_Body),
            _loc.GetString(ResourceKeys.Btn_OK));
    }

    private async Task SetKategorieAsync(string kategorieId)
    {
        _selectedKategorieId = kategorieId;

        try
        {
            if (Kategorien.Count == 0)
            {
                await LoadKategorien();
            }

            SelectedKategorie = Kategorien.FirstOrDefault(k => k.Id == kategorieId);
        }
        catch (Exception ex)
        {
            _logger?.LogWarning(ex, "Fehler beim Laden der Kategorie");
        }
    }

    private async Task LoadExistingSelectionAsync(Transaction transaction)
    {
        try
        {
            await LoadForEditAsync(transaction);
        }
        catch (Exception ex)
        {
            _logger?.LogWarning(ex, "Fehler beim Laden der Auswahl für die Transaktion");
        }
    }

    /// <summary>
    /// Before the edit page closes (iPhone/iPad back button, tab switch): unsaved edits are saved
    /// or discarded on request. Returns false when saving failed, so the page stays open.
    /// </summary>
    public async Task<bool> ConfirmLeaveAsync()
    {
        if (!HasUnsavedChanges)
            return true;

        var save = await _dialogService.ShowConfirmationAsync(
            _loc.GetString(ResourceKeys.Dlg_UngespeicherteAenderungen),
            _loc.GetString(ResourceKeys.Dlg_UngespeicherteAenderungenFrage, _existingTransaction?.Titel ?? Titel),
            _loc.GetString(ResourceKeys.Btn_Speichern),
            _loc.GetString(ResourceKeys.Btn_Verwerfen));
        if (save)
            return await TrySaveAsync();

        _editSnapshot = null;
        return true;
    }

    private async Task SetAccountAsync(string? accountId)
    {
        _selectedAccountId = accountId;

        try
        {
            if (Accounts.Count == 0)
            {
                await LoadKategorien();
                return;
            }

            SelectedAccount = accountId == null
                ? Accounts.FirstOrDefault(a => a.SystemKey == Finanzuebersicht.Constants.SystemAccountKeys.Default)
                    ?? Accounts.FirstOrDefault()
                : Accounts.FirstOrDefault(a => a.Id == accountId)
                    ?? Accounts.FirstOrDefault(a => a.SystemKey == Finanzuebersicht.Constants.SystemAccountKeys.Default)
                    ?? Accounts.FirstOrDefault();
        }
        catch (Exception ex)
        {
            _logger?.LogWarning(ex, "Fehler beim Laden des Kontos");
        }
    }

    private void ApplyTransactionDraft(Transaction source, DateTime datum)
    {
        _existingTransaction = null;
        BetragText = source.Betrag.ToString("F2", System.Globalization.CultureInfo.CurrentCulture);
        Titel = source.Titel;
        Verwendungszweck = source.Verwendungszweck ?? string.Empty;
        Datum = datum;
        Typ = source.Typ;
        _selectedKategorieId = source.KategorieId;
        _selectedAccountId = source.AccountId;
        _ = SetKategorieAsync(source.KategorieId);
        _ = SetAccountAsync(source.AccountId);
    }

    private void ApplySparZielContribution(SparZiel sparZiel)
    {
        _existingTransaction = null;
        _selectedSparZielId = sparZiel.Id;
        Titel = sparZiel.Titel;
        Typ = TransactionType.Einnahme;
        Datum = _clock.Today;
        if (sparZiel.MonatlicheSparrate is > 0)
            BetragText = sparZiel.MonatlicheSparrate.Value.ToString("F2", System.Globalization.CultureInfo.CurrentCulture);
    }

    private void ApplyTemplateDraft(TransactionTemplate template)
    {
        _existingTransaction = null;
        BetragText = template.Betrag.ToString("F2", System.Globalization.CultureInfo.CurrentCulture);
        Titel = template.Titel;
        Verwendungszweck = template.Verwendungszweck ?? string.Empty;
        Datum = _clock.Today;
        Typ = template.Typ;
        _selectedKategorieId = template.KategorieId;
        _selectedAccountId = template.AccountId;
        _ = SetKategorieAsync(template.KategorieId);
        _ = SetAccountAsync(template.AccountId);
    }
}
