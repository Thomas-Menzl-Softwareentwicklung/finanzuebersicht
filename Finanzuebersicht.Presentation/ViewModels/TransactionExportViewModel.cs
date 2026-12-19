using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using Finanzuebersicht.Application.Results;
using Finanzuebersicht.Application.UseCases.Export;
using Finanzuebersicht.Core.Services;
using Finanzuebersicht.Presentation.Services;
using Finanzuebersicht.Resources.Strings;

namespace Finanzuebersicht.ViewModels;

public enum ExportPeriod
{
    LastYear,
    ThisYear,
    LastMonth,
    ThisMonth,
    Custom
}

/// <summary>One entry of a filter picker; <see cref="Id"/> null = "all".</summary>
public sealed record ExportOption(string? Id, string Name);

public sealed record ExportPeriodOption(ExportPeriod Period, string Name);

/// <summary>Form of the filtered CSV export sheet (#64, Pro): period, account, category.</summary>
public partial class TransactionExportViewModel(
    ExportTransactionsCsvUseCase exportUseCase,
    ILocalizationService localizationService,
    IClock? clock = null) : ObservableObject
{
    private readonly ExportTransactionsCsvUseCase _exportUseCase = exportUseCase;
    private readonly ILocalizationService _loc = localizationService;
    private readonly IClock _clock = clock ?? SystemClock.Instance;

    public string PageTitle => _loc.GetString(ResourceKeys.Title_TransaktionenExportieren);

    [ObservableProperty]
    private ObservableCollection<ExportPeriodOption> periodOptions = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsCustomPeriod))]
    private ExportPeriodOption? selectedPeriod;

    public bool IsCustomPeriod => SelectedPeriod?.Period == ExportPeriod.Custom;

    [ObservableProperty]
    private DateTime from;

    [ObservableProperty]
    private DateTime to;

    [ObservableProperty]
    private ObservableCollection<ExportOption> accountOptions = [];

    [ObservableProperty]
    private ExportOption? selectedAccount;

    [ObservableProperty]
    private ObservableCollection<ExportOption> categoryOptions = [];

    [ObservableProperty]
    private ExportOption? selectedCategory;

    /// <summary>Fresh form: last full calendar year (the usual tax year), all accounts and categories.</summary>
    public async Task ResetAsync()
    {
        var today = _clock.Today;
        PeriodOptions =
        [
            new(ExportPeriod.LastYear, _loc.GetString(ResourceKeys.Opt_ExportLetztesJahr, today.Year - 1)),
            new(ExportPeriod.ThisYear, _loc.GetString(ResourceKeys.Opt_ExportDiesesJahr, today.Year)),
            new(ExportPeriod.LastMonth, _loc.GetString(ResourceKeys.Opt_ExportLetzterMonat)),
            new(ExportPeriod.ThisMonth, _loc.GetString(ResourceKeys.Opt_ExportDieserMonat)),
            new(ExportPeriod.Custom, _loc.GetString(ResourceKeys.Opt_ExportEigenerZeitraum))
        ];
        SelectedPeriod = PeriodOptions[0];

        var (accounts, categories) = await _exportUseCase.LoadOptionsAsync();
        AccountOptions = new ObservableCollection<ExportOption>(
            new[] { new ExportOption(null, _loc.GetString(ResourceKeys.Lbl_AlleKonten)) }
                .Concat(accounts.Select(a => new ExportOption(a.Id, a.Name))));
        CategoryOptions = new ObservableCollection<ExportOption>(
            new[] { new ExportOption(null, _loc.GetString(ResourceKeys.Lbl_AlleKategorien)) }
                .Concat(categories.Select(c => new ExportOption(c.Id, c.Name))));
        SelectedAccount = AccountOptions[0];
        SelectedCategory = CategoryOptions[0];
    }

    partial void OnSelectedPeriodChanged(ExportPeriodOption? value)
    {
        if (value is null || value.Period == ExportPeriod.Custom)
            return;
        (From, To) = Range(value.Period, _clock.Today);
    }

    /// <summary>First and last day of the period, relative to <paramref name="today"/>.</summary>
    public static (DateTime From, DateTime To) Range(ExportPeriod period, DateTime today)
    {
        var monthStart = new DateTime(today.Year, today.Month, 1);
        return period switch
        {
            ExportPeriod.LastYear => (new DateTime(today.Year - 1, 1, 1), new DateTime(today.Year - 1, 12, 31)),
            ExportPeriod.ThisYear => (new DateTime(today.Year, 1, 1), new DateTime(today.Year, 12, 31)),
            ExportPeriod.LastMonth => (monthStart.AddMonths(-1), monthStart.AddDays(-1)),
            ExportPeriod.ThisMonth => (monthStart, monthStart.AddMonths(1).AddDays(-1)),
            _ => (today, today)
        };
    }

    public TransactionExportFilter CreateFilter()
        => new(From, To, SelectedAccount?.Id, SelectedCategory?.Id);

    public string FileName()
    {
        var (from, to) = From <= To ? (From, To) : (To, From);
        return $"Finanzuebersicht_Export_{from:yyyy-MM-dd}_{to:yyyy-MM-dd}.csv";
    }

    public Task<UseCaseResult<TransactionExportResult>> ExportAsync(CancellationToken cancellationToken = default)
        => _exportUseCase.ExecuteAsync(CreateFilter(), Texts(), CultureInfo.CurrentCulture, cancellationToken);

    private TransactionExportTexts Texts() => new(
        _loc.GetString(ResourceKeys.Lbl_Datum),
        _loc.GetString(ResourceKeys.Lbl_Titel),
        _loc.GetString(ResourceKeys.Lbl_Betrag),
        _loc.GetString(ResourceKeys.Csv_Typ),
        _loc.GetString(ResourceKeys.Lbl_Kategorie),
        _loc.GetString(ResourceKeys.Lbl_Konto),
        _loc.GetString(ResourceKeys.Lbl_Verwendungszweck),
        _loc.GetString(ResourceKeys.Lbl_Einnahme),
        _loc.GetString(ResourceKeys.Lbl_Ausgabe),
        _loc.GetString(ResourceKeys.Csv_SummeProKategorie),
        _loc.GetString(ResourceKeys.Csv_Summe));
}
