using System.IO.Abstractions.TestingHelpers;
using XFS = System.IO.Abstractions.TestingHelpers.MockUnixSupport;
using System.Text;
using Blocker.Core.Feedback;

namespace Blocker.Core.Tests.Feedback;

public sealed class DiagnosticLogCollectorTests
{
    private static readonly string Logs = XFS.Path(@"C:\ProgramData\WindowsDetox\logs");
    private const string Profile = @"C:\Users\Alice Smith";
    private const string UserName = "Alice Smith";

    private readonly MockFileSystem _fs = new();

    private DiagnosticLogCollector Create(string profile = Profile, string userName = UserName) => new(_fs, Logs, profile, userName);

    private void Write(string name, string content, DateTime? writtenUtc = null)
    {
        string path = _fs.Path.Combine(Logs, name);
        _fs.AddFile(path, new MockFileData(content) { LastWriteTime = writtenUtc ?? DateTime.UtcNow });
    }

    private static string Lines(string prefix, int count) => string.Join('\n', Enumerable.Range(1, count).Select(i => $"{prefix} {i}"));

    [Fact]
    public void Without_any_log_file_nothing_is_collected()
    {
        Assert.Null(Create().Collect());
    }

    [Fact]
    public void Only_the_last_200_lines_of_each_file_are_kept()
    {
        Write("setup.log", Lines("setup", 500));
        Write("service-20260101.log", Lines("service", 300));

        string text = Create().Collect()!;

        Assert.Contains("setup 500", text, StringComparison.Ordinal);
        Assert.Contains("setup 301", text, StringComparison.Ordinal);
        Assert.DoesNotContain("setup 300\n", text, StringComparison.Ordinal);
        Assert.Contains("service 300", text, StringComparison.Ordinal);
        Assert.Contains("service 101", text, StringComparison.Ordinal);
        Assert.DoesNotContain("service 100\n", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Only_the_newest_service_log_is_used_and_each_file_is_labelled()
    {
        Write("setup.log", "setup line");
        Write("service-20260101.log", "old service line", new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc));
        Write("service-20260102.log", "new service line", new DateTime(2026, 1, 2, 0, 0, 0, DateTimeKind.Utc));

        string text = Create().Collect()!;

        Assert.DoesNotContain("old service line", text, StringComparison.Ordinal);
        Assert.Contains("new service line", text, StringComparison.Ordinal);
        Assert.Contains("setup.log", text, StringComparison.Ordinal);
        Assert.Contains("service-20260102.log", text, StringComparison.Ordinal);
    }

    [Fact]
    public void A_missing_setup_log_does_not_hide_the_service_log()
    {
        Write("service-20260102.log", "service line");

        string text = Create().Collect()!;

        Assert.Contains("service line", text, StringComparison.Ordinal);
        Assert.DoesNotContain("setup.log", text, StringComparison.Ordinal);
    }

    [Fact]
    public void The_profile_path_and_the_user_name_are_replaced()
    {
        Write("setup.log", $"copy {Profile}\\AppData\\x.dll\nuser {UserName} signed in\nas ALICE SMITH\njson C:\\\\Users\\\\Alice Smith\\\\x");

        string text = Create().Collect()!;

        Assert.DoesNotContain("Alice", text, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Smith", text, StringComparison.OrdinalIgnoreCase);
        Assert.Contains(@"copy <user>\AppData\x.dll", text, StringComparison.Ordinal);
        Assert.Contains("user <user> signed in", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Other_user_profile_paths_are_replaced_too()
    {
        Write("service-20260102.log", @"opened D:\Users\Bob\Desktop\a.txt and c:\users\carol\x");

        string text = Create().Collect()!;

        Assert.DoesNotContain("Bob", text, StringComparison.Ordinal);
        Assert.DoesNotContain("carol", text, StringComparison.Ordinal);
        Assert.Contains(@"opened <user>\Desktop\a.txt and <user>\x", text, StringComparison.Ordinal);
    }

    [Fact]
    public void A_user_name_inside_another_word_is_left_alone()
    {
        Write("setup.log", "planning channel, ann logged in");

        string text = Create(@"C:\Users\ann", "ann").Collect()!;

        Assert.Contains("planning channel, <user> logged in", text, StringComparison.Ordinal);
    }

    [Fact]
    public void The_total_is_capped_at_32_kilobytes_keeping_the_newest_lines()
    {
        string wide = new('x', 300);
        Write("setup.log", string.Join('\n', Enumerable.Range(1, 200).Select(i => $"setup-{i} {wide}")));
        Write("service-20260102.log", string.Join('\n', Enumerable.Range(1, 200).Select(i => $"service-{i} {wide}")));

        string text = Create().Collect()!;

        Assert.True(Encoding.UTF8.GetByteCount(text) <= ReportLimits.LogsMaxBytes);
        Assert.Contains("setup-200 ", text, StringComparison.Ordinal);
        Assert.Contains("service-200 ", text, StringComparison.Ordinal);
        Assert.DoesNotContain("service-1 ", text, StringComparison.Ordinal);
    }
}
