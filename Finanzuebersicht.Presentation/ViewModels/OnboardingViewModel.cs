using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Finanzuebersicht.Application.UseCases.Accounts;
using Finanzuebersicht.Core.Licensing;
using Finanzuebersicht.Core.Services;
using Finanzuebersicht.Models;
using Finanzuebersicht.Navigation;
using Finanzuebersicht.Presentation.Services;
using Finanzuebersicht.Presentation.Services.Notifications;
using Finanzuebersicht.Resources.Strings;

namespace Finanzuebersicht.ViewModels;

public partial class OnboardingViewModel(
    IOnboardingCoordinator onboardingCoordinator,
    INavigationService navigationService,
    ILocalizationService localizationService,
    IDisplayCurrencyService displayCurrency,
    LoadAccountsUseCase loadAccountsUseCase,
    ILicenseService? licenseService = null,
    ISettingsService? settingsService = null,
    IProOverviewService? proOverview = null,
    MonthReviewNotificationScheduler? monthReviewNotifications = null,
    RecurringNotificationScheduler? recurringNotifications = null) : ObservableObject
{
    private readonly IOnboardingCoordinator _onboardingCoordinator = onboardingCoordinator;
    private readonly INavigationService _navigationService = navigationService;
    private readonly ILocalizationService _loc = localizationService;
    private readonly IDisplayCurrencyService _displayCurrency = displayCurrency;
    private readonly LoadAccountsUseCase _loadAccountsUseCase = loadAccountsUseCase;

    [ObservableProperty]
    private int currentStep;

    [ObservableProperty]
    private int selectedCurrencyIndex = displayCurrency.SelectedIndex;

    private bool _suppressNotificationApply;

    /// <summary>Opt-in switch; stays off unless the user turns it on.</summary>
    [ObservableProperty]
    private bool isReviewNotificationEnabled = monthReviewNotifications?.IsEnabled ?? false;

    /// <summary>Opt-in switch for "due standing orders" (1.29).</summary>
    [ObservableProperty]
    private bool isRecurringDueNotificationEnabled = recurringNotifications?.IsDueEnabled ?? false;

    [ObservableProperty]
    private bool showOpenNotificationSettings;

    private const int ReviewNotificationStep = 4;

    /// <summary>Windows has no local notifications, so its setup goes straight to the last step.</summary>
    private bool HasNotificationStep => monthReviewNotifications?.IsAvailable ?? true;

    public int TotalSteps => HasNotificationStep ? 6 : 5;

    public string StepIndicator => $"{CurrentStep + 1} / {TotalSteps}";

    public bool ShowWelcomeSetup => CurrentStep == 0;
    public bool ShowAccountActions => CurrentStep == 1;
    public bool ShowTransactionActions => CurrentStep == 2;
    public bool ShowBackupActions => CurrentStep == 3;
    public bool ShowReviewNotificationActions => HasNotificationStep && CurrentStep == ReviewNotificationStep;
    public bool ShowRecurringDueNotificationSwitch => recurringNotifications is not null;

    public string StepTitle => CurrentStep switch
    {
        0 => _loc.GetString(ResourceKeys.Onboarding_TitleWelcome),
        1 => _loc.GetString(ResourceKeys.Onboarding_TitleAccount),
        2 => _loc.GetString(ResourceKeys.Onboarding_TitleFirstTransaction),
        3 => _loc.GetString(ResourceKeys.Onboarding_TitleBackup),
        ReviewNotificationStep when HasNotificationStep => _loc.GetString(ResourceKeys.Onboarding_TitleReviewNotification),
        _ => _loc.GetString(ResourceKeys.Onboarding_TitleDone)
    };

    public string StepDescription => CurrentStep switch
    {
        0 => _loc.GetString(ResourceKeys.Onboarding_DescWelcome),
        1 => _loc.GetString(ResourceKeys.Onboarding_DescAccount),
        2 => _loc.GetString(ResourceKeys.Onboarding_DescFirstTransaction),
        3 => _loc.GetString(ResourceKeys.Onboarding_DescBackup),
        ReviewNotificationStep when HasNotificationStep => _loc.GetString(ResourceKeys.Onboarding_DescReviewNotification),
        _ => _loc.GetString(ResourceKeys.Onboarding_DescDone)
    };

    public bool IsLastStep => CurrentStep >= TotalSteps - 1;
    public bool IsFirstStep => CurrentStep == 0;

    public string PrimaryButtonText => IsLastStep
        ? _loc.GetString(ResourceKeys.Onboarding_Btn_ZumDashboard)
        : _loc.GetString(ResourceKeys.Btn_Weiter);

    partial void OnCurrentStepChanged(int value)
    {
        OnPropertyChanged(nameof(StepTitle));
        OnPropertyChanged(nameof(StepDescription));
        OnPropertyChanged(nameof(IsLastStep));
        OnPropertyChanged(nameof(IsFirstStep));
        OnPropertyChanged(nameof(PrimaryButtonText));
        OnPropertyChanged(nameof(StepIndicator));
        OnPropertyChanged(nameof(ShowWelcomeSetup));
        OnPropertyChanged(nameof(ShowAccountActions));
        OnPropertyChanged(nameof(ShowTransactionActions));
        OnPropertyChanged(nameof(ShowBackupActions));
        OnPropertyChanged(nameof(ShowReviewNotificationActions));
    }

    partial void OnSelectedCurrencyIndexChanged(int value)
        => _displayCurrency.SelectedIndex = value;

    [RelayCommand]
    private void SetCurrency(string indexStr)
    {
        if (int.TryParse(indexStr, out var idx))
            SelectedCurrencyIndex = idx;
    }

    [RelayCommand]
    private async Task Next()
    {
        if (IsLastStep)
        {
            // "Einrichtung wiederholen" opens the same wizard: only a first-time completion shows the sheet.
            var isFirstCompletion = settingsService?.Get(SettingsKeys.OnboardingCompleted, "false") != "true";
            _onboardingCoordinator.MarkCompleted();
            await _navigationService.GoBackAsync();
            if (isFirstCompletion)
                await ShowProOverviewOnceAsync();
            return;
        }

        CurrentStep++;
    }

    [RelayCommand]
    private void Back()
    {
        if (CurrentStep > 0)
            CurrentStep--;
    }

    [RelayCommand]
    private void Skip()
        => Complete();

    [RelayCommand]
    private async Task OpenDefaultAccount()
    {
        var accounts = await _loadAccountsUseCase.ExecuteAsync();
        var account = accounts.FirstOrDefault(a => !a.IsArchived)
            ?? accounts.FirstOrDefault();
        if (account is null) return;

        await _navigationService.GoToAsync(Routes.AccountDetail, new Dictionary<string, object>
        {
            [NavigationQueryKeys.AccountId] = account.Id
        });
    }

    [RelayCommand]
    private async Task OpenNewTransaction()
    {
        CompleteNavigationPending();
        await _navigationService.GoToAsync(Routes.TransactionsTab);
        await _navigationService.GoToAsync(Routes.TransactionDetail);
    }

    [RelayCommand]
    private Task OpenSettings()
        => _navigationService.GoToAsync(Routes.Settings);

    partial void OnIsReviewNotificationEnabledChanged(bool value)
    {
        if (!_suppressNotificationApply)
            _ = ApplyReviewNotificationCommand.ExecuteAsync(null);
    }

    partial void OnIsRecurringDueNotificationEnabledChanged(bool value)
    {
        if (!_suppressNotificationApply)
            _ = ApplyRecurringDueNotificationCommand.ExecuteAsync(null);
    }

    [RelayCommand]
    private async Task ApplyReviewNotification()
    {
        if (monthReviewNotifications is null)
            return;

        if (!IsReviewNotificationEnabled)
        {
            await monthReviewNotifications.DisableAsync();
            return;
        }

        var enabled = await monthReviewNotifications.EnableAsync();
        ShowOpenNotificationSettings = !enabled;
        SetNotificationSilently(() => IsReviewNotificationEnabled = enabled);
    }

    [RelayCommand]
    private async Task ApplyRecurringDueNotification()
    {
        if (recurringNotifications is null)
            return;

        var wanted = IsRecurringDueNotificationEnabled;
        var enabled = await recurringNotifications.SetDueEnabledAsync(wanted);
        ShowOpenNotificationSettings = wanted && !enabled;
        SetNotificationSilently(() => IsRecurringDueNotificationEnabled = enabled);
    }

    private void SetNotificationSilently(Action change)
    {
        _suppressNotificationApply = true;
        try
        {
            change();
        }
        finally
        {
            _suppressNotificationApply = false;
        }
    }

    [RelayCommand]
    private Task OpenNotificationSettings()
        => monthReviewNotifications?.OpenSystemSettingsAsync() ?? Task.CompletedTask;

    private void CompleteNavigationPending()
    {
        _onboardingCoordinator.MarkCompleted();
        _ = _navigationService.GoBackAsync();
    }

    private void Complete()
    {
        _onboardingCoordinator.MarkCompleted();
        _ = _navigationService.GoBackAsync();
    }

    /// <summary>Last-step "Next" only (not Skip): Store builds without Pro see the overview once.</summary>
    private Task ShowProOverviewOnceAsync()
    {
        if (proOverview is null || licenseService is null || settingsService is null)
            return Task.CompletedTask;
        if (licenseService.Channel != DistributionChannel.Store || licenseService.HasPro)
            return Task.CompletedTask;
        if (settingsService.Get(SettingsKeys.ProOverviewShownAfterOnboarding, "false") == "true")
            return Task.CompletedTask;

        settingsService.Set(SettingsKeys.ProOverviewShownAfterOnboarding, "true");
        return proOverview.ShowAsync(new ProOverviewRequest(ProOverviewSource.Onboarding));
    }
}
