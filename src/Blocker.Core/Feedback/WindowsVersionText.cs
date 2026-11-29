namespace Blocker.Core.Feedback;

/// <summary>Names a Windows version the way people know it.</summary>
public static class WindowsVersionText
{
    private const int FirstWindows11Build = 22000;

    /// <summary>Describes a Windows version, for example <c>Windows 11 (10.0.26100)</c>.</summary>
    /// <param name="version">The operating system version.</param>
    /// <returns>The text.</returns>
    public static string Describe(Version version)
    {
        ArgumentNullException.ThrowIfNull(version);
        if (version.Build < 0)
        {
            return $"Windows {version}";
        }

        string number = $"{version.Major}.{version.Minor}.{version.Build}";
        return (version.Major, version.Minor) switch
        {
            (10, 0) when version.Build >= FirstWindows11Build => $"Windows 11 ({number})",
            (10, 0) => $"Windows 10 ({number})",
            _ => $"Windows {number}",
        };
    }
}
