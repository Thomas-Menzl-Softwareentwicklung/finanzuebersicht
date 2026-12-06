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
    MonthReviewNotificationScheduler? monthReviewNotifications = null) : ObservableObject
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

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowEnableReviewNotification))]
    private bool isReviewNotificationEnabled = monthReviewNotifications?.IsEnabled ?? false;

    [ObservableProperty]
    private string reviewNotificationStatus = monthReviewNotifications?.IsEnabled == true
        ? localizationService.GetString(ResourceKeys.Onboarding_ReviewNotificationOn)
        : string.Empty;

    [ObservableProperty]
    private bool showOpenNotificationSettings;

    private const int ReviewNotificationStep = 4;

    public int TotalSteps => 6;

    public string StepIndicator => $"{CurrentStep + 1} / {TotalSteps}";

    public bool ShowWelcomeSetup => CurrentStep == 0;
    public bool ShowAccountActions => CurrentStep == 1;
    public bool ShowTransactionActions => CurrentStep == 2;
    public bool ShowBackupActions => CurrentStep == 3;
    public bool ShowReviewNotificationActions => CurrentStep == ReviewNotificationStep;
    public bool ShowEnableReviewNotification => !IsReviewNotificationEnabled;

    public string StepTitle => CurrentStep switch
    {
        0 => _loc.GetString(ResourceKeys.Onboarding_TitleWelcome),
        1 => _loc.GetString(ResourceKeys.Onboarding_TitleAccount),
        2 => _loc.GetString(ResourceKeys.Onboarding_TitleFirstTransaction),
        3 => _loc.GetString(ResourceKeys.Onboarding_TitleBackup),
        ReviewNotificationStep => _loc.GetString(ResourceKeys.Onboarding_TitleReviewNotification),
        _ => _loc.GetString(ResourceKeys.Onboarding_TitleDone)
    };

    public string StepDescription => CurrentStep switch
    {
        0 => _loc.GetString(ResourceKeys.Onboarding_DescWelcome),
        1 => _loc.GetString(ResourceKeys.Onboarding_DescAccount),
        2 => _loc.GetString(ResourceKeys.Onboarding_DescFirstTransaction),
        3 => _loc.GetString(ResourceKeys.Onboarding_DescBackup),
        ReviewNotificationStep => _loc.GetString(ResourceKeys.Onboarding_DescReviewNotification),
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

    /// <summary>Opt-in only: the review notification stays off unless the user taps this.</summary>
    [RelayCommand]
    private async Task EnableReviewNotification()
    {
        if (monthReviewNotifications is null)
            return;

        IsReviewNotificationEnabled = await monthReviewNotifications.EnableAsync();
        ShowOpenNotificationSettings = !IsReviewNotificationEnabled;
        ReviewNotificationStatus = _loc.GetString(IsReviewNotificationEnabled
            ? ResourceKeys.Onboarding_ReviewNotificationOn
            : ResourceKeys.Notif_PermissionDenied);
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
