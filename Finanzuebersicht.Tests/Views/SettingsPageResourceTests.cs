using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace Finanzuebersicht.Tests.Views;

public class SettingsPageResourceTests
{
    public static TheoryData<string> SettingsPages => new()
    {
        "Finanzuebersicht/Views/SettingsPage.xaml",
        "Finanzuebersicht/Views/Settings/SettingsAppLockPage.xaml",
        "Finanzuebersicht/Views/Settings/SettingsDataPage.xaml",
        "Finanzuebersicht/Views/Settings/SettingsPurchasesPage.xaml",
        "Finanzuebersicht/Views/Settings/SettingsWidgetsPage.xaml",
        "Finanzuebersicht/Views/Settings/SettingsAboutPage.xaml",
        "Finanzuebersicht/Controls/SettingsRow.xaml",
        "Finanzuebersicht/Views/Pro/ProOverviewPage.xaml",
    };

    [Theory]
    [MemberData(nameof(SettingsPages))]
    public void SettingsPages_StaticResourcesResolveBeforeNavigation(string relativePath)
    {
        var root = FindRepositoryRoot();
        var path = Path.Combine(root, relativePath);
        Assert.True(File.Exists(path), "Missing settings page: " + relativePath);
        var page = XDocument.Load(path);
        var keys = new HashSet<string>(StringComparer.Ordinal);
        CollectKeys(Path.Combine(root, "Finanzuebersicht/App.xaml"), keys);
        CollectKeys(path, keys);

        // A missing StaticResource throws while MAUI constructs the page, before OnAppearing.
        var missing = page.Descendants().Attributes()
            .SelectMany(attribute => Regex.Matches(attribute.Value, @"\{StaticResource\s+([^\s},]+)")
                .Select(match => match.Groups[1].Value))
            .Where(key => !keys.Contains(key))
            .Distinct()
            .ToArray();

        Assert.True(missing.Length == 0, $"Unresolved resources in {relativePath}: " + string.Join(", ", missing));
    }

    [Theory]
    [InlineData("Finanzuebersicht/Controls/SettingsRow.xaml")]
    [InlineData("Finanzuebersicht/Views/SettingsPage.xaml")]
    public void TappableRows_AreButtonsForVoiceOverAndKeyboard(string relativePath)
    {
        // A tap gesture alone has no button trait and no keyboard focus on Mac Catalyst.
        var page = XDocument.Load(Path.Combine(FindRepositoryRoot(), relativePath));
        var elements = page.Descendants().ToArray();

        Assert.DoesNotContain(elements, e => e.Name.LocalName == "TapGestureRecognizer");
        Assert.Contains(elements, e => e.Name.LocalName == "Button"
            && e.Attribute("Command") is not null
            && e.Attribute("SemanticProperties.Description") is not null);
    }

    [Fact]
    public void ProOverviewPage_BuyAndContinueShareStyle()
    {
        // Onboarding rule: "Continue" carries the same weight as the purchase button.
        var page = XDocument.Load(Path.Combine(FindRepositoryRoot(), "Finanzuebersicht/Views/Pro/ProOverviewPage.xaml"));
        var buttons = page.Descendants().Where(e => e.Name.LocalName == "Button").ToArray();
        var buy = buttons.Single(b => (string?)b.Attribute("Command") == "{Binding BuyCommand}");
        var next = buttons.Single(b => (string?)b.Attribute("IsVisible") == "{Binding IsOnboarding}");

        Assert.NotNull(buy.Attribute("Style"));
        Assert.Equal((string?)buy.Attribute("Style"), (string?)next.Attribute("Style"));
    }

    private static void CollectKeys(string path, HashSet<string> keys)
    {
        XNamespace xaml = "http://schemas.microsoft.com/winfx/2009/xaml";
        var document = XDocument.Load(path);
        foreach (var element in document.Descendants())
        {
            if (element.Attribute(xaml + "Key") is { } key)
                keys.Add(key.Value);
            if (element.Name.LocalName == "ResourceDictionary" && element.Attribute("Source") is { } source)
                CollectKeys(Path.Combine(Path.GetDirectoryName(path)!, source.Value), keys);
        }
    }

    private static string FindRepositoryRoot()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
            if (File.Exists(Path.Combine(directory.FullName, "Finanzuebersicht/Views/SettingsPage.xaml")))
                return directory.FullName;
        throw new DirectoryNotFoundException("Cannot locate SettingsPage.xaml.");
    }
}
