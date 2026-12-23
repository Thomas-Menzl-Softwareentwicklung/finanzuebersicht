using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using Finanzuebersicht.Core.Services;
using Finanzuebersicht.Models;
using Finanzuebersicht.Presentation.Services;
using Finanzuebersicht.Resources.Strings;

namespace Finanzuebersicht.ViewModels;

public sealed record NoticeUnitOption(NoticePeriodUnit Value, string DisplayName);

public sealed record MonthsOption(int Months, string DisplayName);

public sealed record DaysOption(int Days, string DisplayName);

/// <summary>
/// „Vertrag (optional)“ im Dauerauftrags-Formular (Pro, seit 1.29). Hält die Eingaben, rechnet den letzten
/// Kündigungstag live aus und baut beim Speichern die <see cref="ContractTerms"/>. Ohne Pro: vorhandene
/// Angaben nur lesend (<see cref="ShowReadOnly"/>), sonst Pro-Hinweis (<see cref="IsLocked"/>).
/// </summary>
public partial class ContractEditorViewModel : ObservableObject
{
    private static readonly int[] RenewalPresets = [0, 3, 6, 12, 24];
    private static readonly int[] ReminderPresets = [0, 7, 14, 30];

    private const int DefaultNotice = 3;
    private const int DefaultRenewal = 12;
    private const int DefaultReminder = 14;
    private const int MaxNotice = 99;

    private readonly ILocalizationService _loc;
    private readonly IClock _clock;
    private bool _valuesInitialized;
    private bool _suppressUpdates;

    public ContractEditorViewModel(ILocalizationService loc, IClock clock)
    {
        _loc = loc;
        _clock = clock;
        NoticeUnits =
        [
            new(NoticePeriodUnit.Days, loc.GetString(ResourceKeys.Lbl_VertragEinheitTage)),
            new(NoticePeriodUnit.Weeks, loc.GetString(ResourceKeys.Lbl_VertragEinheitWochen)),
            new(NoticePeriodUnit.Months, loc.GetString(ResourceKeys.Lbl_VertragEinheitMonate))
        ];
        RenewalOptions = new ObservableCollection<MonthsOption>(RenewalPresets.Select(RenewalOption));
        ReminderOptions = new ObservableCollection<DaysOption>(ReminderPresets.Select(ReminderOption));
    }

    public IReadOnlyList<NoticeUnitOption> NoticeUnits { get; }

    public ObservableCollection<MonthsOption> RenewalOptions { get; }

    public ObservableCollection<DaysOption> ReminderOptions { get; }

    [ObservableProperty]
    private bool hasContract;

    /// <summary>Pro: Schalter und Felder sind bedienbar.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsLocked), nameof(ShowReadOnly))]
    private bool isEditable = true;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsLocked), nameof(ShowReadOnly))]
    private bool hasStoredContract;

    /// <summary>Free ohne Vertragsangaben: nur der Pro-Hinweis.</summary>
    public bool IsLocked => !IsEditable && !HasStoredContract;

    /// <summary>Free mit vorhandenen Angaben (Erstattung, Sync): anzeigen, nicht bearbeiten.</summary>
    public bool ShowReadOnly => !IsEditable && HasStoredContract;

    /// <summary>Startdatum des Dauerauftrags; für Standardwert und Prüfung von „Laufzeit bis“.</summary>
    [ObservableProperty]
    private DateTime startdatum;

    [ObservableProperty]
    private DateTime minimumTermEnd;

    [ObservableProperty]
    private string noticePeriodText = DefaultNotice.ToString(CultureInfo.InvariantCulture);

    [ObservableProperty]
    private NoticeUnitOption? selectedNoticeUnit;

    [ObservableProperty]
    private MonthsOption? selectedRenewal;

    [ObservableProperty]
    private DaysOption? selectedReminder;

    [ObservableProperty]
    private string deadlineText = string.Empty;

    /// <summary>False while cancellation reminders are switched off or not allowed: then no reminder date is promised.</summary>
    [ObservableProperty]
    private bool remindersActive = true;

    /// <summary>False on platforms without notifications: the reminder field and its hints are hidden, a stored value is kept.</summary>
    public bool RemindersAvailable { get; init; } = true;

    /// <summary>A reminder is chosen, but it would not arrive.</summary>
    [ObservableProperty]
    private bool showReminderOffHint;

    public void Load(ContractTerms? terms, DateTime startdatum, bool canEdit)
    {
        _suppressUpdates = true;
        Startdatum = startdatum.Date;
        IsEditable = canEdit;
        HasStoredContract = terms != null;
        if (terms != null)
        {
            ApplyValues(terms.MinimumTermEnd.Date, terms.NoticePeriod, terms.NoticePeriodUnit, terms.RenewalMonths, terms.CancellationReminderDays);
            _valuesInitialized = true;
        }
        else
        {
            _valuesInitialized = false;
        }
        HasContract = terms != null;
        _suppressUpdates = false;
        UpdateDeadlineText();
    }

    public void ResetForCreate(DateTime startdatum, bool canEdit) => Load(null, startdatum, canEdit);

    /// <summary>
    /// Baut die Vertragsangaben aus den Eingaben. Schalter aus ⇒ <c>true</c> mit <c>null</c>.
    /// Nicht bearbeitbar (Free) ⇒ <c>true</c> ohne Prüfung. Ungültige Eingaben ⇒ <c>false</c> und ein ResourceKey für die Meldung.
    /// </summary>
    public bool TryBuild(out ContractTerms? terms, out string? errorKey)
    {
        terms = null;
        errorKey = null;
        // Without Pro the stored details are kept as they are (never sent to save), so they must never
        // block saving the standing order either — the fields are disabled and could not be fixed.
        if (!HasContract || !IsEditable)
            return true;

        if (!TryParseNotice(out var notice))
        {
            errorKey = ResourceKeys.Err_VertragFrist;
            return false;
        }

        if (MinimumTermEnd.Date < Startdatum.Date)
        {
            errorKey = ResourceKeys.Err_VertragLaufzeitVorStart;
            return false;
        }

        terms = CurrentTerms(notice);
        return true;
    }

    partial void OnHasContractChanged(bool value)
    {
        if (value && !_valuesInitialized)
        {
            _suppressUpdates = true;
            ApplyValues(DefaultTermEnd(), DefaultNotice, NoticePeriodUnit.Months, DefaultRenewal, DefaultReminder);
            _valuesInitialized = true;
            _suppressUpdates = false;
        }
        UpdateDeadlineText();
    }

    partial void OnRemindersActiveChanged(bool value) => UpdateDeadlineText();

    partial void OnIsEditableChanged(bool value) => UpdateDeadlineText();

    partial void OnMinimumTermEndChanged(DateTime value) => UpdateDeadlineText();

    partial void OnNoticePeriodTextChanged(string value) => UpdateDeadlineText();

    partial void OnSelectedNoticeUnitChanged(NoticeUnitOption? value) => UpdateDeadlineText();

    partial void OnSelectedRenewalChanged(MonthsOption? value) => UpdateDeadlineText();

    partial void OnSelectedReminderChanged(DaysOption? value) => UpdateDeadlineText();

    private void ApplyValues(DateTime termEnd, int notice, NoticePeriodUnit unit, int renewal, int reminder)
    {
        MinimumTermEnd = termEnd;
        NoticePeriodText = notice.ToString(CultureInfo.InvariantCulture);
        SelectedNoticeUnit = NoticeUnits.FirstOrDefault(u => u.Value == unit) ?? NoticeUnits[^1];
        SelectedRenewal = EnsureOption(RenewalOptions, Math.Max(0, renewal), o => o.Months, RenewalOption);
        SelectedReminder = EnsureOption(ReminderOptions, Math.Max(0, reminder), o => o.Days, ReminderOption);
    }

    /// <summary>Startdatum + 12 Monate − 1 Tag, in 12-Monats-Schritten in die Zukunft gerückt.</summary>
    private DateTime DefaultTermEnd()
    {
        var today = _clock.Today.Date;
        var start = Startdatum == default ? today : Startdatum.Date;
        for (var k = 1; k < 1000; k++)
        {
            var candidate = start.AddMonths(12 * k).AddDays(-1);
            if (candidate >= today)
                return candidate;
        }
        return today.AddMonths(12);
    }

    private static T EnsureOption<T>(ObservableCollection<T> options, int value, Func<T, int> key, Func<int, T> create)
    {
        var existing = options.FirstOrDefault(o => key(o) == value);
        if (existing != null)
            return existing;

        // Value from elsewhere (sync, older version): keep it as its own entry instead of dropping it.
        var option = create(value);
        var index = 0;
        while (index < options.Count && key(options[index]) < value)
            index++;
        options.Insert(index, option);
        return option;
    }

    private MonthsOption RenewalOption(int months) => new(
        months,
        months == 0
            ? _loc.GetString(ResourceKeys.Lbl_VertragMonatlichKuendbar)
            : _loc.GetString(ResourceKeys.Lbl_VertragNMonate, months));

    private DaysOption ReminderOption(int days) => new(
        days,
        days == 0
            ? _loc.GetString(ResourceKeys.Lbl_VertragKeineErinnerung)
            : _loc.GetString(ResourceKeys.Lbl_VertragNTageVorher, days));

    private bool TryParseNotice(out int notice)
        => int.TryParse(NoticePeriodText?.Trim(), NumberStyles.Integer, CultureInfo.CurrentCulture, out notice)
           && notice >= 1 && notice <= MaxNotice;

    private ContractTerms CurrentTerms(int notice) => new()
    {
        MinimumTermEnd = MinimumTermEnd.Date,
        NoticePeriod = notice,
        NoticePeriodUnit = SelectedNoticeUnit?.Value ?? NoticePeriodUnit.Months,
        RenewalMonths = SelectedRenewal?.Months ?? 0,
        CancellationReminderDays = SelectedReminder?.Days ?? 0
    };

    private void UpdateDeadlineText()
    {
        if (_suppressUpdates)
            return;
        ShowReminderOffHint = false;
        if (!HasContract || !TryParseNotice(out var notice))
        {
            DeadlineText = string.Empty;
            return;
        }

        var terms = CurrentTerms(notice);
        if (ContractDeadlineCalculator.TryCalculate(terms, _clock.Today) is not { } deadline)
        {
            DeadlineText = string.Empty;
            return;
        }
        var culture = CultureInfo.CurrentCulture;
        if (deadline.Kind == ContractDeadlineKind.AnyTime)
        {
            DeadlineText = _loc.GetString(ResourceKeys.Lbl_VertragJederzeit, NoticeText(notice, terms.NoticePeriodUnit));
            return;
        }

        var text = _loc.GetString(ResourceKeys.Lbl_VertragLetzterTag, deadline.LastCancellationDay!.Value.ToString("d", culture));
        if (deadline.ReminderDate is not null && !(RemindersAvailable && RemindersActive))
            ShowReminderOffHint = IsEditable && RemindersAvailable;
        else if (deadline.ReminderDate is { } reminder)
            text += " " + _loc.GetString(ResourceKeys.Lbl_VertragErinnerungAm, reminder.ToString("d", culture));
        DeadlineText = text;
    }

    private string NoticeText(int notice, NoticePeriodUnit unit)
    {
        var key = (unit, notice == 1) switch
        {
            (NoticePeriodUnit.Days, true) => ResourceKeys.Lbl_VertragFristTag,
            (NoticePeriodUnit.Days, false) => ResourceKeys.Lbl_VertragFristTage,
            (NoticePeriodUnit.Weeks, true) => ResourceKeys.Lbl_VertragFristWoche,
            (NoticePeriodUnit.Weeks, false) => ResourceKeys.Lbl_VertragFristWochen,
            (_, true) => ResourceKeys.Lbl_VertragFristMonat,
            _ => ResourceKeys.Lbl_VertragFristMonate
        };
        return _loc.GetString(key, notice);
    }
}
