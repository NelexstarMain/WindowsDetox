using System.Reflection;
using Blocker.Core.Feedback;

namespace Blocker.UI.Services;

/// <summary>The application version, read from the assembly.</summary>
internal static class ApplicationVersion
{
    /// <summary>Gets the version without build metadata, for example <c>1.5.5</c>.</summary>
    public static string Current { get; } = Read();

    private static string Read()
    {
        Assembly assembly = typeof(ApplicationVersion).Assembly;
        string? informational = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        return informational?.Split('+')[0] ?? assembly.GetName().Version?.ToString(3) ?? "unknown";
    }
}

/// <summary>The only facts about the machine that a problem report carries.</summary>
/// <param name="AppVersion">Application version text.</param>
/// <param name="OsVersion">Windows version text.</param>
internal sealed record ReportEnvironment(string AppVersion, string OsVersion)
{
    /// <summary>Reads the running application and operating system.</summary>
    /// <returns>The environment.</returns>
    public static ReportEnvironment Detect() => new(ApplicationVersion.Current, WindowsVersionText.Describe(Environment.OSVersion.Version));
}
