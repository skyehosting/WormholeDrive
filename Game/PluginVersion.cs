using System.Reflection;

namespace WormholeDrive.Game;

/// <summary>
/// Which WormholeDrive this is. Not the assembly's own version: that one stays at 0.8.0 for good (WormholeDrive.csproj), because the
/// game names it in every message, and a plugin older than the name it reads can't take the message.
/// </summary>
internal static class PluginVersion
{
    public static Version? Running { get; } =
        Version.TryParse(typeof(PluginVersion).Assembly.GetCustomAttribute<AssemblyFileVersionAttribute>()?.Version, out Version? version) ? version : null;

    /// <summary>As players know it: "0.9.0".</summary>
    public static string? Text => Running?.ToString(3);
}
