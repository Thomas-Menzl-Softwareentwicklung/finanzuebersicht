using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace Finanzuebersicht.Tests.Views;

/// <summary>
/// Every translated resx must carry the same keys and the same {n} placeholders as the
/// neutral (English) file — a missing placeholder throws in string.Format at runtime.
/// </summary>
public class AppResourcesLocalizationTests
{
    public static TheoryData<string> Cultures => new() { "de", "es", "fr" };

    [Theory]
    [MemberData(nameof(Cultures))]
    public void TranslatedResx_HasSameKeysAsNeutral(string culture)
    {
        var neutral = Load(null);
        var translated = Load(culture);

        var missing = neutral.Keys.Except(translated.Keys).ToArray();
        var extra = translated.Keys.Except(neutral.Keys).ToArray();

        Assert.True(missing.Length == 0, $"{culture}: missing keys: {string.Join(", ", missing)}");
        Assert.True(extra.Length == 0, $"{culture}: unknown keys: {string.Join(", ", extra)}");
    }

    [Theory]
    [MemberData(nameof(Cultures))]
    public void TranslatedResx_KeepsFormatPlaceholders(string culture)
    {
        var neutral = Load(null);
        var translated = Load(culture);

        var mismatched = neutral
            .Where(pair => translated.TryGetValue(pair.Key, out var value)
                           && !Placeholders(pair.Value).SetEquals(Placeholders(value)))
            .Select(pair => pair.Key)
            .ToArray();

        Assert.True(mismatched.Length == 0, $"{culture}: placeholder mismatch: {string.Join(", ", mismatched)}");
    }

    private static HashSet<string> Placeholders(string value) =>
        Regex.Matches(value, @"\{\d+\}").Select(match => match.Value).ToHashSet(StringComparer.Ordinal);

    private static Dictionary<string, string> Load(string? culture)
    {
        var file = culture is null ? "AppResources.resx" : $"AppResources.{culture}.resx";
        var path = Path.Combine(FindRepositoryRoot(), "Finanzuebersicht/Resources/Strings", file);
        return XDocument.Load(path).Root!
            .Elements("data")
            .ToDictionary(
                element => element.Attribute("name")!.Value,
                element => element.Element("value")?.Value ?? string.Empty,
                StringComparer.Ordinal);
    }

    private static string FindRepositoryRoot()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
            if (File.Exists(Path.Combine(directory.FullName, "Finanzuebersicht/Resources/Strings/AppResources.resx")))
                return directory.FullName;
        throw new DirectoryNotFoundException("Cannot locate AppResources.resx.");
    }
}
