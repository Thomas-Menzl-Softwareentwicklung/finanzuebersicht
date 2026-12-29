#if DEBUG
namespace Finanzuebersicht.Platforms.Android;

/// <summary>
/// Android apps get no command line, and the activity intent arrives after <see cref="App"/> is built.
/// Test runs set the arguments with <c>adb shell setprop debug.finanzuebersicht.args "…"</c> instead.
/// </summary>
internal static class DebugLaunchArguments
{
    private const string PropertyName = "debug.finanzuebersicht.args";
    private static string[]? _arguments;

    internal static IEnumerable<string> Read() => _arguments ??= ReadProperty();

    private static string[] ReadProperty()
    {
        using var process = Java.Lang.Runtime.GetRuntime()?.Exec(["getprop", PropertyName]);
        if (process?.InputStream is not { } output)
            return [];
        using var reader = new StreamReader(output);
        return reader.ReadToEnd().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
    }
}
#endif
