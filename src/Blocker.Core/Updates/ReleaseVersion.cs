using System.Globalization;

namespace Blocker.Core.Updates;

/// <summary>A stable <c>major.minor.patch</c> version; tags with a prerelease or build suffix are not versions of a release to offer.</summary>
/// <param name="Major">Major number.</param>
/// <param name="Minor">Minor number.</param>
/// <param name="Patch">Patch number.</param>
internal readonly record struct ReleaseVersion(int Major, int Minor, int Patch) : IComparable<ReleaseVersion>
{
    public static bool TryParse(string? text, out ReleaseVersion version)
    {
        version = default;
        if (text is null)
        {
            return false;
        }

        ReadOnlySpan<char> span = text;
        if (span.Length > 0 && span[0] is 'v' or 'V')
        {
            span = span[1..];
        }

        Span<Range> parts = stackalloc Range[4];
        if (span.Split(parts, '.') != 3
            || !TryPart(span[parts[0]], out int major)
            || !TryPart(span[parts[1]], out int minor)
            || !TryPart(span[parts[2]], out int patch))
        {
            return false;
        }

        version = new ReleaseVersion(major, minor, patch);
        return true;
    }

    public static ReleaseVersion FromAssemblyVersion(Version version) =>
        new(Math.Max(version.Major, 0), Math.Max(version.Minor, 0), Math.Max(version.Build, 0));

    public int CompareTo(ReleaseVersion other)
    {
        int major = Major.CompareTo(other.Major);
        if (major != 0)
        {
            return major;
        }

        int minor = Minor.CompareTo(other.Minor);
        return minor != 0 ? minor : Patch.CompareTo(other.Patch);
    }

    public override string ToString() => string.Create(CultureInfo.InvariantCulture, $"{Major}.{Minor}.{Patch}");

    private static bool TryPart(ReadOnlySpan<char> text, out int value) =>
        int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out value);
}
