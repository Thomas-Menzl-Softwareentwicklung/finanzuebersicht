using Finanzuebersicht.Core.Licensing;
using Finanzuebersicht.Presentation.Services;
using Finanzuebersicht.Resources.Strings;
using Finanzuebersicht.Tests.TestHelpers;
using Finanzuebersicht.ViewModels;

namespace Finanzuebersicht.Tests.ViewModels.Settings;

public class AppearanceViewModelTests
{
    [Fact]
    public void Constructor_LoadsThemeFromSettings()
    {
        using var settingsScope = new SettingsScope(nameof(AppearanceViewModelTests), (SettingsKeys.Theme, ThemeValues.Dark));
        var themeService = Substitute.For<IThemeService>();
        var localizationService = CreateLocalizationService();

        var sut = CreateSut(settingsScope.Settings, themeService, localizationService);

        Assert.Equal(2, sut.SelectedThemeIndex);
    }

    [Fact]
    public void Constructor_LoadsLanguageFromLocalizationService()
    {
        using var settingsScope = new SettingsScope(nameof(AppearanceViewModelTests));
        var themeService = Substitute.For<IThemeService>();
        var localizationService = CreateLocalizationService("en");

        var sut = CreateSut(settingsScope.Settings, themeService, localizationService);

        Assert.Equal(2, sut.SelectedLanguageIndex);
    }

    [Fact]
    public void SetTheme_UpdatesIndexAndPersists()
    {
        using var settingsScope = new SettingsScope(nameof(AppearanceViewModelTests));
        var themeService = Substitute.For<IThemeService>();
        var localizationService = CreateLocalizationService();
        var sut = CreateSut(settingsScope.Settings, themeService, localizationService);

        sut.SetThemeCommand.Execute("1");

        Assert.Equal(1, sut.SelectedThemeIndex);
        Assert.Equal(ThemeValues.Light, settingsScope.Settings.Get(SettingsKeys.Theme));
        themeService.Received(1).Apply(ThemeValues.Light);
    }

    [Fact]
    public void OnSelectedThemeIndexChanged_AppliesTheme()
    {
        using var settingsScope = new SettingsScope(nameof(AppearanceViewModelTests));
        var themeService = Substitute.For<IThemeService>();
        var localizationService = CreateLocalizationService();
        var sut = CreateSut(settingsScope.Settings, themeService, localizationService);

        sut.SelectedThemeIndex = 2;

        Assert.Equal(ThemeValues.Dark, settingsScope.Settings.Get(SettingsKeys.Theme));
        themeService.Received(1).Apply(ThemeValues.Dark);
    }

    [Fact]
    public void SetLanguage_UpdatesIndex()
    {
        using var settingsScope = new SettingsScope(nameof(AppearanceViewModelTests));
        var themeService = Substitute.For<IThemeService>();
        var localizationService = CreateLocalizationService();
        var sut = CreateSut(settingsScope.Settings, themeService, localizationService);

        sut.SetLanguageCommand.Execute("2");

        Assert.Equal(2, sut.SelectedLanguageIndex);
        localizationService.Received(1).SetLanguage("en");
    }

    [Theory]
    [InlineData("de", 1)]
    [InlineData("en", 2)]
    [InlineData("es", 3)]
    [InlineData("fr", 4)]
    public void LanguageIndex_RoundTripsLanguageCode(string code, int index)
    {
        using var settingsScope = new SettingsScope(nameof(AppearanceViewModelTests));
        var themeService = Substitute.For<IThemeService>();
        var loaded = CreateSut(settingsScope.Settings, themeService, CreateLocalizationService(code));
        Assert.Equal(index, loaded.SelectedLanguageIndex);

        var localizationService = CreateLocalizationService();
        var sut = CreateSut(settingsScope.Settings, themeService, localizationService);
        sut.SetLanguageCommand.Execute(index.ToString(System.Globalization.CultureInfo.InvariantCulture));
        localizationService.Received(1).SetLanguage(code);
    }

    [Fact]
    public void SetCurrency_UpdatesIndex()
    {
        using var settingsScope = new SettingsScope(nameof(AppearanceViewModelTests));
        var themeService = Substitute.For<IThemeService>();
        var localizationService = CreateLocalizationService();
        var displayCurrency = CreateDisplayCurrencyService();
        var sut = CreateSut(settingsScope.Settings, themeService, localizationService, displayCurrency);

        sut.SetCurrencyCommand.Execute("2");

        Assert.Equal(2, sut.SelectedCurrencyIndex);
        displayCurrency.Received(1).SelectedIndex = 2;
    }

    [Fact]
    public async Task RequestAdditionalLanguage_OpensMailto()
    {
        using var settingsScope = new SettingsScope(nameof(AppearanceViewModelTests));
        var browser = Substitute.For<IExternalBrowser>();
        var localization = CreateLocalizationService();
        localization.GetString(ResourceKeys.Mail_SubjectSpracheAnfragen)
            .Returns("Finanzübersicht language request");
        var sut = CreateSut(
            settingsScope.Settings,
            Substitute.For<IThemeService>(),
            localization,
            browser: browser);

        await sut.RequestAdditionalLanguageCommand.ExecuteAsync(null);

        await browser.Received(1).OpenAsync(
            new Uri(SupportContact.CreateLanguageRequestMailto("Finanzübersicht language request")));
    }

    [Fact]
    public async Task SendWindowsFeedback_OpensMailto()
    {
        using var settingsScope = new SettingsScope(nameof(AppearanceViewModelTests));
        var browser = Substitute.For<IExternalBrowser>();
        var localization = CreateLocalizationService();
        localization.GetString(ResourceKeys.Mail_SubjectWindowsFeedback).Returns("Windows feedback");
        var sut = CreateSut(
            settingsScope.Settings,
            Substitute.For<IThemeService>(),
            localization,
            browser: browser);

        await sut.SendWindowsFeedbackCommand.ExecuteAsync(null);

        await browser.Received(1).OpenAsync(new Uri(SupportContact.CreateMailto("Windows feedback")));
    }

    [Fact]
    public async Task RequestAdditionalLanguage_WhenOpenFails_ShowsAlert()
    {
        using var settingsScope = new SettingsScope(nameof(AppearanceViewModelTests));
        var browser = Substitute.For<IExternalBrowser>();
        browser.OpenAsync(Arg.Any<Uri>()).Returns(Task.FromException(new InvalidOperationException("no mail app")));
        var dialog = Substitute.For<IDialogService>();
        var localization = CreateLocalizationService();
        localization.GetString(ResourceKeys.Err_Titel).Returns("Error");
        localization.GetString(ResourceKeys.Btn_OK).Returns("OK");
        var sut = CreateSut(
            settingsScope.Settings,
            Substitute.For<IThemeService>(),
            localization,
            browser: browser,
            dialog: dialog);

        await sut.RequestAdditionalLanguageCommand.ExecuteAsync(null);

        await dialog.Received(1).ShowAlertAsync("Error", "no mail app", "OK");
    }

    private static AppearanceViewModel CreateSut(
        ISettingsService settings,
        IThemeService themeService,
        ILocalizationService localizationService,
        IDisplayCurrencyService? displayCurrency = null,
        IExternalBrowser? browser = null,
        IDialogService? dialog = null)
    {
        return new AppearanceViewModel(
            settings,
            themeService,
            localizationService,
            displayCurrency ?? CreateDisplayCurrencyService(),
            browser ?? Substitute.For<IExternalBrowser>(),
            dialog ?? Substitute.For<IDialogService>());
    }

    [Fact]
    public async Task ChooseTheme_PickedDark_SetsIndex2AndLabel()
    {
        using var settingsScope = new SettingsScope(nameof(AppearanceViewModelTests));
        var dialog = Substitute.For<IDialogService>();
        dialog.ShowActionSheetAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string[]>())
            .Returns(ResourceKeys.Btn_Dunkel);
        var sut = CreateSut(settingsScope.Settings, Substitute.For<IThemeService>(), CreateLocalizationService(), dialog: dialog);

        await sut.ChooseThemeCommand.ExecuteAsync(null);

        Assert.Equal(2, sut.SelectedThemeIndex);
        Assert.Equal(ResourceKeys.Btn_Dunkel, sut.ThemeLabel);
        await dialog.Received(1).ShowActionSheetAsync(
            ResourceKeys.Lbl_Darstellung,
            ResourceKeys.Btn_Abbrechen,
            Arg.Is<string[]>(o => o.SequenceEqual(new[] { ResourceKeys.Btn_System, ResourceKeys.Btn_Hell, ResourceKeys.Btn_Dunkel })));
    }

    [Theory]
    [InlineData(null)]
    [InlineData(ResourceKeys.Btn_Abbrechen)]
    public async Task ChooseTheme_Cancelled_KeepsIndex(string? picked)
    {
        using var settingsScope = new SettingsScope(nameof(AppearanceViewModelTests), (SettingsKeys.Theme, ThemeValues.Light));
        var themeService = Substitute.For<IThemeService>();
        var dialog = Substitute.For<IDialogService>();
        dialog.ShowActionSheetAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string[]>()).Returns(picked);
        var sut = CreateSut(settingsScope.Settings, themeService, CreateLocalizationService(), dialog: dialog);

        await sut.ChooseThemeCommand.ExecuteAsync(null);

        Assert.Equal(1, sut.SelectedThemeIndex);
        themeService.DidNotReceive().Apply(Arg.Any<string>());
    }

    [Fact]
    public async Task ChooseCurrency_PickedChf_SetsIndex1()
    {
        using var settingsScope = new SettingsScope(nameof(AppearanceViewModelTests));
        var displayCurrency = CreateDisplayCurrencyService();
        var dialog = Substitute.For<IDialogService>();
        dialog.ShowActionSheetAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string[]>())
            .Returns(ResourceKeys.Stn_CurrencyChf);
        var sut = CreateSut(settingsScope.Settings, Substitute.For<IThemeService>(), CreateLocalizationService(), displayCurrency, dialog: dialog);

        await sut.ChooseCurrencyCommand.ExecuteAsync(null);

        Assert.Equal(1, sut.SelectedCurrencyIndex);
        Assert.Equal(ResourceKeys.Stn_CurrencyChf, sut.CurrencyLabel);
    }

    [Fact]
    public async Task ChooseLanguage_PickedFrench_SetsLanguage()
    {
        using var settingsScope = new SettingsScope(nameof(AppearanceViewModelTests));
        var localization = CreateLocalizationService();
        var dialog = Substitute.For<IDialogService>();
        dialog.ShowActionSheetAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string[]>())
            .Returns(ResourceKeys.Stn_SpracheFranzoesisch);
        var sut = CreateSut(settingsScope.Settings, Substitute.For<IThemeService>(), localization, dialog: dialog);

        await sut.ChooseLanguageCommand.ExecuteAsync(null);

        Assert.Equal(4, sut.SelectedLanguageIndex);
        localization.Received(1).SetLanguage("fr");
    }

    [Fact]
    public void LanguageLabel_FollowsSelectedLanguageIndex()
    {
        using var settingsScope = new SettingsScope(nameof(AppearanceViewModelTests));
        var sut = CreateSut(settingsScope.Settings, Substitute.For<IThemeService>(), CreateLocalizationService());

        sut.SetLanguageCommand.Execute("2");

        Assert.Equal(ResourceKeys.Stn_SpracheEnglisch, sut.LanguageLabel);
    }

    [Fact]
    public void RefreshLabels_UsesCurrentLocalization()
    {
        using var settingsScope = new SettingsScope(nameof(AppearanceViewModelTests));
        var localization = CreateLocalizationService();
        var sut = CreateSut(settingsScope.Settings, Substitute.For<IThemeService>(), localization);
        localization.GetString(ResourceKeys.Btn_System).Returns("Système");

        sut.RefreshLabels();

        Assert.Equal("Système", sut.ThemeLabel);
    }

    private static IDisplayCurrencyService CreateDisplayCurrencyService(int selectedIndex = 0)
    {
        var displayCurrency = Substitute.For<IDisplayCurrencyService>();
        displayCurrency.SelectedIndex.Returns(selectedIndex);
        return displayCurrency;
    }

    private static ILocalizationService CreateLocalizationService(string currentLanguageCode = "")
    {
        var localizationService = Substitute.For<ILocalizationService>();
        localizationService.CurrentLanguageCode.Returns(currentLanguageCode);
        localizationService.GetString(Arg.Any<string>()).Returns(ci => (string)ci[0]!);
        return localizationService;
    }
}
