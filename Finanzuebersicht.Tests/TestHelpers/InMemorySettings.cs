namespace Finanzuebersicht.Tests.TestHelpers;

/// <summary>Dictionary-backed <see cref="ISettingsService"/> substitute for ViewModel and service tests.</summary>
public static class InMemorySettings
{
    public static ISettingsService Create(Dictionary<string, string>? store = null)
    {
        store ??= new Dictionary<string, string>();
        var settings = Substitute.For<ISettingsService>();
        settings.Get(Arg.Any<string>(), Arg.Any<string>())
            .Returns(c => store.TryGetValue(c.ArgAt<string>(0), out var v) ? v : c.ArgAt<string>(1));
        settings.Contains(Arg.Any<string>()).Returns(c => store.ContainsKey(c.ArgAt<string>(0)));
        settings.When(s => s.Set(Arg.Any<string>(), Arg.Any<string>()))
            .Do(c => store[c.ArgAt<string>(0)] = c.ArgAt<string>(1));
        settings.When(s => s.Remove(Arg.Any<string>()))
            .Do(c => store.Remove(c.ArgAt<string>(0)));
        return settings;
    }
}
