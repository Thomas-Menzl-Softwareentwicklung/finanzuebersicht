using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Finanzuebersicht.Core.Constants;
using Finanzuebersicht.Core.Licensing;
using Finanzuebersicht.Presentation.Services;
using Finanzuebersicht.Resources.Strings;
using Microsoft.Extensions.Logging;

namespace Finanzuebersicht.ViewModels;

public partial class AppearanceViewModel : ObservableObject
{
    private readonly ISettingsService _settings;
    private readonly IThemeService _themeService;
    private readonly ILocalizationService _loc;
    private readonly IDisplayCurrencyService _displayCurrency;
    private readonly IExternalBrowser _externalBrowser;
    private readonly IDialogService _dialogService;
    private readonly ILogger<AppearanceViewModel>? _logger;

    [ObservableProperty]
    private int selectedThemeIndex;

    [ObservableProperty]
    private int selectedLanguageIndex;

    [ObservableProperty]
    private int selectedCurrencyIndex;

    private static readonly string[] ThemeKeys = [ResourceKeys.Btn_System, ResourceKeys.Btn_Hell, ResourceKeys.Btn_Dunkel];
    private static readonly string[] LanguageKeys =
    [
        ResourceKeys.Stn_SpracheSystem, ResourceKeys.Stn_SpracheDeutsch, ResourceKeys.Stn_SpracheEnglisch,
        ResourceKeys.Stn_SpracheSpanisch, ResourceKeys.Stn_SpracheFranzoesisch
    ];
    private static readonly string[] CurrencyKeys =
        [ResourceKeys.Stn_CurrencyEur, ResourceKeys.Stn_CurrencyChf, ResourceKeys.Stn_CurrencyUsd, ResourceKeys.Stn_CurrencyGbp];

    [ObservableProperty]
    private string themeLabel = string.Empty;

    [ObservableProperty]
    private string languageLabel = string.Empty;

    [ObservableProperty]
    private string currencyLabel = string.Empty;

    public AppearanceViewModel(
        ISettingsService settings,
        IThemeService themeService,
        ILocalizationService localizationService,
        IDisplayCurrencyService displayCurrency,
        IExternalBrowser externalBrowser,
        IDialogService dialogService,
        ILogger<AppearanceViewModel>? logger = null)
    {
        _settings = settings;
        _themeService = themeService;
        _loc = localizationService;
        _displayCurrency = displayCurrency;
        _externalBrowser = externalBrowser;
        _dialogService = dialogService;
        _logger = logger;

        var theme = _settings.Get(SettingsKeys.Theme, ThemeValues.System);
        selectedThemeIndex = theme switch
        {
            ThemeValues.Light => 1,
            ThemeValues.Dark => 2,
            _ => 0
        };

        var lang = _loc.CurrentLanguageCode;
        selectedLanguageIndex = lang switch
        {
            "de" => 1,
            "en" => 2,
            "es" => 3,
            "fr" => 4,
            _ => 0
        };

        selectedCurrencyIndex = _displayCurrency.SelectedIndex;
        RefreshLabels();
    }

    /// <summary>Re-reads the row values in the current language (after a language change).</summary>
    public void RefreshLabels()
    {
        ThemeLabel = LabelFor(ThemeKeys, SelectedThemeIndex);
        LanguageLabel = LabelFor(LanguageKeys, SelectedLanguageIndex);
        CurrencyLabel = LabelFor(CurrencyKeys, SelectedCurrencyIndex);
    }

    private string LabelFor(string[] keys, int index)
        => _loc.GetString(keys[Math.Clamp(index, 0, keys.Length - 1)]);

    /// <summary>Shows an action sheet for <paramref name="keys"/>; returns the picked index or null.</summary>
    private async Task<int?> PickAsync(string titleKey, string[] keys)
    {
        var options = keys.Select(_loc.GetString).ToArray();
        var picked = await _dialogService.ShowActionSheetAsync(
            _loc.GetString(titleKey), _loc.GetString(ResourceKeys.Btn_Abbrechen), options);
        var index = picked is null ? -1 : Array.IndexOf(options, picked);
        return index >= 0 ? index : null;
    }

    [RelayCommand]
    private async Task ChooseThemeAsync()
    {
        if (await PickAsync(ResourceKeys.Lbl_Darstellung, ThemeKeys) is int index)
            SelectedThemeIndex = index;
    }

    [RelayCommand]
    private async Task ChooseLanguageAsync()
    {
        if (await PickAsync(ResourceKeys.Lbl_Sprache, LanguageKeys) is int index)
            SelectedLanguageIndex = index;
    }

    [RelayCommand]
    private async Task ChooseCurrencyAsync()
    {
        if (await PickAsync(ResourceKeys.Lbl_Anzeigewaehrung, CurrencyKeys) is int index)
            SelectedCurrencyIndex = index;
    }

    partial void OnSelectedThemeIndexChanged(int value)
    {
        var themeKey = value switch
        {
            1 => ThemeValues.Light,
            2 => ThemeValues.Dark,
            _ => ThemeValues.System
        };

        _settings.Set(SettingsKeys.Theme, themeKey);
        _themeService.Apply(themeKey);
        ThemeLabel = LabelFor(ThemeKeys, value);
    }

    partial void OnSelectedLanguageIndexChanged(int value)
    {
        var code = value switch
        {
            1 => "de",
            2 => "en",
            3 => "es",
            4 => "fr",
            _ => string.Empty
        };

        _loc.SetLanguage(string.IsNullOrEmpty(code) ? null : code);
        RefreshLabels();
    }

    partial void OnSelectedCurrencyIndexChanged(int value)
    {
        _displayCurrency.SelectedIndex = value;
        CurrencyLabel = LabelFor(CurrencyKeys, value);
    }

    [RelayCommand]
    private void SetTheme(string indexStr)
    {
        if (int.TryParse(indexStr, out var idx))
        {
            SelectedThemeIndex = idx;
        }
    }

    [RelayCommand]
    private void SetLanguage(string indexStr)
    {
        if (int.TryParse(indexStr, out var idx))
        {
            SelectedLanguageIndex = idx;
        }
    }

    [RelayCommand]
    private void SetCurrency(string indexStr)
    {
        if (int.TryParse(indexStr, out var idx))
        {
            SelectedCurrencyIndex = idx;
        }
    }

    [RelayCommand]
    private Task RequestAdditionalLanguageAsync() => OpenMailAsync(ResourceKeys.Mail_SubjectSpracheAnfragen);

    /// <summary>Feedback on the hardly tested Windows version; the row is shown on Windows only.</summary>
    [RelayCommand]
    private Task SendWindowsFeedbackAsync() => OpenMailAsync(ResourceKeys.Mail_SubjectWindowsFeedback);

    private async Task OpenMailAsync(string subjectKey)
    {
        try
        {
            await _externalBrowser.OpenAsync(new Uri(SupportContact.CreateMailto(_loc.GetString(subjectKey))));
        }
        catch (Exception ex)
        {
            _logger?.LogWarning(ex, "Failed to open support mailto");
            await _dialogService.ShowAlertAsync(
                _loc.GetString(ResourceKeys.Err_Titel),
                ex.Message,
                _loc.GetString(ResourceKeys.Btn_OK));
        }
    }
}
