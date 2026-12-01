using System.IO.Abstractions;
using System.Text;
using System.Text.RegularExpressions;

namespace Blocker.Core.Feedback;

/// <summary>Produces the diagnostic log text a user may attach to a report.</summary>
public interface IDiagnosticLogSource
{
    /// <summary>Collects the redacted log tails.</summary>
    /// <returns>The text to attach, or <see langword="null"/> when no log could be read.</returns>
    string? Collect();
}

/// <summary>
/// Reads the tail of <c>setup.log</c> and of the newest <c>service-*.log</c>, removes the Windows user profile path and user name
/// and keeps the result within <see cref="ReportLimits.LogsMaxBytes"/>.
/// </summary>
public sealed partial class DiagnosticLogCollector : IDiagnosticLogSource
{
    private const int TailLines = 200;
    private const string SetupLogName = "setup.log";
    private const string ServiceLogPattern = "service-*.log";
    private const string Placeholder = "<user>";

    private readonly IFileSystem _fileSystem;
    private readonly string _logsDirectory;
    private readonly Regex _ownIdentity;

    /// <summary>Creates the collector.</summary>
    /// <param name="fileSystem">File system.</param>
    /// <param name="logsDirectory">The <c>ProgramData\WindowsDetox\logs</c> directory.</param>
    /// <param name="userProfilePath">Profile directory of the current user, for example <c>C:\Users\name</c>.</param>
    /// <param name="userName">Windows user name of the current user.</param>
    public DiagnosticLogCollector(IFileSystem fileSystem, string logsDirectory, string userProfilePath, string userName)
    {
        ArgumentNullException.ThrowIfNull(fileSystem);
        ArgumentException.ThrowIfNullOrWhiteSpace(logsDirectory);
        (_fileSystem, _logsDirectory) = (fileSystem, logsDirectory);
        _ownIdentity = BuildOwnIdentity(userProfilePath, userName);
    }

    /// <inheritdoc />
    public string? Collect()
    {
        List<Section> sections = [];
        AddSection(sections, _fileSystem.Path.Combine(_logsDirectory, SetupLogName));
        AddSection(sections, NewestServiceLog());
        if (sections.Count == 0)
        {
            return null;
        }

        while (Render(sections) is { } text && Encoding.UTF8.GetByteCount(text) > ReportLimits.LogsMaxBytes)
        {
            Section largest = sections.OrderByDescending(static s => s.Size).First();
            if (largest.Lines.Count == 0)
            {
                break;
            }

            largest.Lines.RemoveAt(0);
        }

        return Render(sections);
    }

    private static Regex BuildOwnIdentity(string userProfilePath, string userName)
    {
        List<string> alternatives = [];
        if (!string.IsNullOrWhiteSpace(userProfilePath))
        {
            string trimmed = userProfilePath.TrimEnd('\\', '/');
            alternatives.Add(Regex.Escape(trimmed));
            alternatives.Add(Regex.Escape(trimmed.Replace("\\", "\\\\", StringComparison.Ordinal)));
            alternatives.Add(Regex.Escape(trimmed.Replace('\\', '/')));
        }

        if (!string.IsNullOrWhiteSpace(userName))
        {
            alternatives.Add($@"(?<![\p{{L}}\p{{N}}_]){Regex.Escape(userName.Trim())}(?![\p{{L}}\p{{N}}_])");
        }

        string pattern = alternatives.Count == 0 ? "(?!)" : string.Join('|', alternatives);
        return new Regex(pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));
    }

    private string? NewestServiceLog()
    {
        try
        {
            return _fileSystem.Directory.Exists(_logsDirectory)
                ? _fileSystem.DirectoryInfo.New(_logsDirectory).GetFiles(ServiceLogPattern)
                    .OrderByDescending(static f => f.LastWriteTimeUtc)
                    .ThenByDescending(static f => f.Name, StringComparer.Ordinal)
                    .FirstOrDefault()?.FullName
                : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private void AddSection(List<Section> sections, string? path)
    {
        if (path is null || ReadTail(path) is not { } lines)
        {
            return;
        }

        sections.Add(new Section(_fileSystem.Path.GetFileName(path), [.. lines.Select(Redact)]));
    }

    private List<string>? ReadTail(string path)
    {
        try
        {
            using Stream stream = _fileSystem.File.Open(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            using StreamReader reader = new(stream, Encoding.UTF8);
            Queue<string> tail = new(TailLines + 1);
            while (reader.ReadLine() is { } line)
            {
                tail.Enqueue(line);
                if (tail.Count > TailLines)
                {
                    _ = tail.Dequeue();
                }
            }

            return [.. tail];
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private string Redact(string line)
    {
        string text = _ownIdentity.Replace(line, Placeholder);
        return OtherProfiles().Replace(text, Placeholder);
    }

    private static string Render(List<Section> sections) =>
        string.Join('\n', sections.Select(static s => $"=== {s.Name} ===\n{string.Join('\n', s.Lines)}"));

    [GeneratedRegex(@"[A-Za-z]:[\\/]{1,2}Users[\\/]{1,2}[^\\/\s""'<>|:*?]+", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex OtherProfiles();

    private sealed record Section(string Name, List<string> Lines)
    {
        public int Size => Lines.Sum(static l => l.Length + 1);
    }
}
