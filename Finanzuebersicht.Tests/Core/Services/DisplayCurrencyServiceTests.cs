using Finanzuebersicht.Tests.TestHelpers;
using Finanzuebersicht.Infrastructure.Services;
using NSubstitute;

namespace Finanzuebersicht.Tests.Core.Services;

// DisplayCurrencyService registers itself in the global CurrencyCulture. Running these tests alone
// keeps other test classes from seeing USD or CHF in the middle of a test.
[Collection(nameof(CurrencyCultureCollection))]
public class DisplayCurrencyServiceTests : IDisposable
{
    public void Dispose()
    {
        var settings = Substitute.For<ISettingsService>();
        settings.Get(SettingsKeys.DisplayCurrency, "").Returns("");
        settings.Get(SettingsKeys.Currency, "EUR").Returns("EUR");
        _ = new DisplayCurrencyService(settings); // back to the default culture (de-DE)
    }

    [Fact]
    public void DefaultCurrency_IsEur_WithDeDeCulture()
    {
        var settings = Substitute.For<ISettingsService>();
        settings.Get(SettingsKeys.DisplayCurrency, "").Returns("");
        settings.Get(SettingsKeys.Currency, "EUR").Returns("EUR");

        var service = new DisplayCurrencyService(settings);

        Assert.Equal("EUR", service.CurrencyCode);
        Assert.Equal("de-DE", service.FormatCulture.Name);
        Assert.Equal("de-DE", CurrencyCulture.Instance.Name);
    }

    [Fact]
    public void LegacyCurrencyKey_IsUsedWhenDisplayCurrencyMissing()
    {
        var settings = Substitute.For<ISettingsService>();
        settings.Get(SettingsKeys.DisplayCurrency, "").Returns("");
        settings.Get(SettingsKeys.Currency, "EUR").Returns("USD");

        var service = new DisplayCurrencyService(settings);

        Assert.Equal("USD", service.CurrencyCode);
        Assert.Equal("en-US", service.FormatCulture.Name);
    }

    [Fact]
    public void SetCurrency_PersistsAndRaisesChanged()
    {
        var settings = Substitute.For<ISettingsService>();
        settings.Get(SettingsKeys.DisplayCurrency, "").Returns("");
        settings.Get(SettingsKeys.Currency, "EUR").Returns("EUR");

        var service = new DisplayCurrencyService(settings);
        var changed = false;
        service.Changed += () => changed = true;

        service.SelectedIndex = 2;

        Assert.Equal("USD", service.CurrencyCode);
        Assert.Equal("en-US", CurrencyCulture.Instance.Name);
        settings.Received(1).Set(SettingsKeys.DisplayCurrency, "USD");
        Assert.True(changed);
    }

    [Theory]
    [InlineData("usd", "USD", "en-US")]
    [InlineData(" usd ", "USD", "en-US")]
    [InlineData("chf", "CHF", "de-CH")]
    public void LoadCurrencyCode_NormalizesStoredValue(string stored, string expectedCode, string expectedCulture)
    {
        var settings = Substitute.For<ISettingsService>();
        settings.Get(SettingsKeys.DisplayCurrency, "").Returns(stored);

        var service = new DisplayCurrencyService(settings);

        Assert.Equal(expectedCode, service.CurrencyCode);
        Assert.Equal(expectedCulture, service.FormatCulture.Name);
    }

    [Theory]
    [InlineData(0, "EUR", "de-DE")]
    [InlineData(1, "CHF", "de-CH")]
    [InlineData(2, "USD", "en-US")]
    [InlineData(3, "GBP", "en-GB")]
    public void SelectedIndex_MapsToExpectedCulture(int index, string code, string culture)
    {
        var settings = Substitute.For<ISettingsService>();
        settings.Get(SettingsKeys.DisplayCurrency, "").Returns("");
        settings.Get(SettingsKeys.Currency, "EUR").Returns("EUR");

        var service = new DisplayCurrencyService(settings);
        service.SelectedIndex = index;

        Assert.Equal(code, service.CurrencyCode);
        Assert.Equal(culture, service.FormatCulture.Name);
    }

    [Theory]
    [InlineData("EUR", "de", "de-DE")]
    [InlineData("EUR", "en", "de-DE")]
    [InlineData("EUR", "es", "es-ES")]
    [InlineData("EUR", "fr", "fr-FR")]
    [InlineData("CHF", "fr", "fr-CH")]
    [InlineData("CHF", "es", "de-CH")]
    [InlineData("USD", "fr", "en-US")]
    [InlineData("GBP", "es", "en-GB")]
    public void ResolveCulture_UsesAppLanguageLayoutForNativeCurrency(string code, string language, string expected)
    {
        Assert.Equal(expected, DisplayCurrencyService.ResolveCulture(code, language).Name);
    }

    [Fact]
    public void ResolveCulture_FormatsEuroPerLanguage()
    {
        Assert.Equal("1.234,56 €", 1234.56m.ToString("C", DisplayCurrencyService.ResolveCulture("EUR", "de")));
        Assert.Equal("1.234,56 €", 1234.56m.ToString("C", DisplayCurrencyService.ResolveCulture("EUR", "es")));
        // fr-FR uses (narrow) no-break spaces; which one depends on the ICU version.
        var french = 1234.56m.ToString("C", DisplayCurrencyService.ResolveCulture("EUR", "fr"))
            .Replace('\u202f', ' ').Replace('\u00a0', ' ');
        Assert.Equal("1 234,56 €", french);
    }
}
