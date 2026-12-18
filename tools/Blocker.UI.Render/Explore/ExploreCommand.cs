using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.Json;

namespace Blocker.UI.Render.Explore;

/// <summary>Command line of the exploration: <c>--explore --seeds 1-50 --steps 300 [--out dir] [--shot-every 25]</c>.</summary>
/// <param name="Seeds">The seeds to run.</param>
/// <param name="Steps">Steps per seed.</param>
/// <param name="OutputDirectory">Where screenshots, logs and the report go.</param>
/// <param name="ScreenshotEvery">A screenshot every this many steps; 0 for none.</param>
/// <param name="ReportOnly">Writes <c>report.md</c> from the <c>result.json</c> files of earlier runs in the output folder and runs nothing; this joins runs that were started in parallel processes.</param>
internal sealed record ExploreCommandOptions(IReadOnlyList<int> Seeds, int Steps, string OutputDirectory, int ScreenshotEvery, bool ReportOnly = false)
{
    public static bool IsExplore(string[] args) => args.Contains("--explore", StringComparer.Ordinal);

    public static ExploreCommandOptions Parse(string[] args)
    {
        int[] seeds = [1];
        int steps = 300;
        int every = 10;
        bool reportOnly = false;
        string output = Path.Combine(Environment.CurrentDirectory, "explore");
        for (int i = 0; i < args.Length; i++)
        {
            if (args[i] == "--explore")
            {
                continue;
            }

            if (args[i] == "--report-only")
            {
                reportOnly = true;
                continue;
            }

            string value = i + 1 < args.Length ? args[i + 1] : throw new ArgumentException($"{args[i]} needs a value.");
            switch (args[i])
            {
                case "--seeds":
                    seeds = ParseSeeds(value);
                    break;
                case "--steps":
                    steps = int.Parse(value, CultureInfo.InvariantCulture);
                    break;
                case "--out":
                    output = value;
                    break;
                case "--shot-every":
                    every = int.Parse(value, CultureInfo.InvariantCulture);
                    break;
                default:
                    throw new ArgumentException($"Unknown option {args[i]}.");
            }

            i++;
        }

        return new ExploreCommandOptions(seeds, steps, output, every, reportOnly);
    }

    private static int[] ParseSeeds(string value)
    {
        List<int> seeds = [];
        foreach (string part in value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            string[] range = part.Split('-', 2);
            int from = int.Parse(range[0], CultureInfo.InvariantCulture);
            int to = range.Length == 2 ? int.Parse(range[1], CultureInfo.InvariantCulture) : from;
            seeds.AddRange(Enumerable.Range(from, to - from + 1));
        }

        return [.. seeds];
    }
}

/// <summary>Runs many seeds one after another in this process and writes <c>report.md</c>.</summary>
internal static class ExploreCommand
{
    public static async Task<int> RunAsync(ExploreCommandOptions options, Action<string> log)
    {
        string pluginsDirectory = Path.Combine(AppContext.BaseDirectory, "plugins");
        _ = Directory.CreateDirectory(options.OutputDirectory);
        if (options.ReportOnly)
        {
            ExploreResult[] saved = [.. Directory.GetFiles(options.OutputDirectory, "result.json", SearchOption.AllDirectories).Select(f => JsonSerializer.Deserialize<ExploreResult>(File.ReadAllText(f))!).OrderBy(r => r.Seed)];
            int[] seeds = [.. saved.Select(r => r.Seed)];
            ExploreCommandOptions joined = options with { Seeds = seeds, Steps = saved.Max(r => r.StepsRun) };
            await File.WriteAllTextAsync(Path.Combine(options.OutputDirectory, "report.md"), ExploreReport.Write(saved, joined, TimeSpan.Zero));
            log($"report -> {Path.Combine(options.OutputDirectory, "report.md")} from {saved.Length} saved runs");
            return saved.Sum(r => r.Failures.Count());
        }

        List<ExploreResult> results = [];
        Stopwatch total = Stopwatch.StartNew();
        foreach (int seed in options.Seeds)
        {
            Stopwatch watch = Stopwatch.StartNew();
            using ExploreSession session = await ExploreSession.CreateAsync(pluginsDirectory);
            ExploreResult result = await new RandomExplorer(session, seed, new ExploreOptions(options.Steps, pluginsDirectory, options.OutputDirectory, options.ScreenshotEvery)).RunAsync();
            string seedDirectory = Path.Combine(options.OutputDirectory, seed.ToString("D3", CultureInfo.InvariantCulture));
            _ = Directory.CreateDirectory(seedDirectory);
            await File.WriteAllLinesAsync(Path.Combine(seedDirectory, "actions.log"), result.ActionLog);
            await File.WriteAllTextAsync(Path.Combine(seedDirectory, "result.json"), JsonSerializer.Serialize(result));
            results.Add(result);
            log($"seed {seed,4}: {result.Failures.Count()} failures, {result.Violations.Count(v => v.IsNotice)} notices, {result.Coverage.Count} distinct controls used, {watch.ElapsedMilliseconds} ms");
        }

        await File.WriteAllTextAsync(Path.Combine(options.OutputDirectory, "report.md"), ExploreReport.Write(results, options, total.Elapsed));
        log($"report -> {Path.Combine(options.OutputDirectory, "report.md")} ({total.Elapsed.TotalSeconds:0} s)");
        return results.Sum(r => r.Failures.Count());
    }
}

/// <summary>Formats the findings of a run: one line per violation, grouped by distinct cause.</summary>
internal static class ExploreReport
{
    public static string Write(IReadOnlyList<ExploreResult> results, ExploreCommandOptions options, TimeSpan elapsed)
    {
        StringBuilder text = new();
        Violation[] all = [.. results.SelectMany(r => r.Violations)];
        _ = text.AppendLine("# Random usage exploration").AppendLine();
        _ = text.AppendLine(CultureInfo.InvariantCulture, $"Seeds {options.Seeds.Min()}-{options.Seeds.Max()} ({options.Seeds.Count} runs) x {options.Steps} steps{(elapsed > TimeSpan.Zero ? $", {elapsed.TotalSeconds:0} s" : string.Empty)}. ");
        _ = text.AppendLine(CultureInfo.InvariantCulture, $"Failures: {all.Count(v => !v.IsNotice)} in {all.Where(v => !v.IsNotice).Select(v => v.Signature).Distinct().Count()} distinct causes. Notices: {all.Count(v => v.IsNotice)} in {all.Where(v => v.IsNotice).Select(v => v.Signature).Distinct().Count()} distinct causes.");
        _ = text.AppendLine(CultureInfo.InvariantCulture, $"Distinct controls used: {results.SelectMany(r => r.Coverage).Distinct().Count()}. Replay one seed: `dotnet run --project tools/Blocker.UI.Render -- --explore --seeds N --steps {options.Steps}`.").AppendLine();
        Section(text, "Failures", all.Where(v => !v.IsNotice), options);
        Section(text, "Notices (worth a look, not failures)", all.Where(v => v.IsNotice), options);
        _ = text.AppendLine("## Coverage").AppendLine();
        foreach (IGrouping<string, string> page in results.SelectMany(r => r.Coverage).Distinct().GroupBy(c => c.Split('|')[0]).OrderBy(g => g.Key, StringComparer.Ordinal))
        {
            _ = text.AppendLine(CultureInfo.InvariantCulture, $"- {page.Key}: {page.Count()} distinct controls");
        }

        return text.ToString();
    }

    private static void Section(StringBuilder text, string title, IEnumerable<Violation> violations, ExploreCommandOptions options)
    {
        _ = text.AppendLine("## " + title).AppendLine();
        int index = 0;
        foreach (IGrouping<string, Violation> cause in violations.GroupBy(v => v.Signature).OrderByDescending(g => g.Count()).ThenBy(g => g.Key, StringComparer.Ordinal))
        {
            Violation first = cause.OrderBy(v => v.Seed).ThenBy(v => v.Step).First();
            _ = text.AppendLine(CultureInfo.InvariantCulture, $"### {++index}. {first.Kind} on '{first.Page}' - {cause.Count()}x in seeds {string.Join(", ", cause.Select(v => v.Seed).Distinct().Order())}");
            _ = text.AppendLine().AppendLine(first.Message).AppendLine();
            foreach (Violation violation in cause.OrderBy(v => v.Seed).ThenBy(v => v.Step))
            {
                string shot = violation.Screenshot is { } path ? Path.GetRelativePath(options.OutputDirectory, path) : "no screenshot";
                _ = text.AppendLine(CultureInfo.InvariantCulture, $"- seed {violation.Seed} step {violation.Step}: {violation.Kind} | {shot}");
            }

            _ = text.AppendLine().AppendLine("Last actions of the first occurrence:").AppendLine();
            foreach (string action in first.Actions)
            {
                _ = text.AppendLine("    " + action);
            }

            _ = text.AppendLine();
        }

        if (index == 0)
        {
            _ = text.AppendLine("None.").AppendLine();
        }
    }
}

/// <summary>Notices a run that stopped making progress (the UI thread is stuck in the app) and ends the process with the evidence on disk.</summary>
internal static class ExploreWatchdog
{
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(120);
    private static readonly object Gate = new();
    private static string _text = "starting";
    private static string? _livePath;
    private static int _seed;
    private static int _step;
    private static long _beat = Environment.TickCount64;
    private static Timer? _timer;
    private static bool _active;

    public static Func<ExploreResult>? Partial { get; set; }

    public static void Beat(int seed, int step, string text, string? livePath)
    {
        lock (Gate)
        {
            (_seed, _step, _text, _livePath, _beat, _active) = (seed, step, text, livePath, Environment.TickCount64, true);
        }

        _timer ??= new Timer(_ => Check(), null, TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(10));
    }

    public static void Stop()
    {
        lock (Gate)
        {
            _active = false;
        }
    }

    private static void WriteHangResult(string livePath, string message)
    {
        string[] tail = [.. File.ReadAllLines(livePath).TakeLast(14)];
        string action = _text.Split(':')[0] + ":" + new string(_text.Where(c => !char.IsDigit(c)).Take(60).ToArray());
        ExploreResult result = Partial?.Invoke() ?? new ExploreResult { Seed = _seed };
        result.StepsRun = _step;
        result.ActionLog.AddRange(File.ReadAllLines(livePath));
        result.Violations.Add(new Violation(_seed, _step, "hang", $"hang|{action}", message, "unknown", null, tail));
        File.WriteAllText(Path.Combine(Path.GetDirectoryName(livePath)!, "result.json"), JsonSerializer.Serialize(result));
    }

    private static void Check()
    {
        lock (Gate)
        {
            if (!_active || TimeSpan.FromMilliseconds(Environment.TickCount64 - _beat) < Limit)
            {
                return;
            }

            string message = $"HANG: seed {_seed} step {_step} made no progress for {Limit.TotalSeconds:0} s in: {_text}";
            Console.Error.WriteLine(message);
            if (_livePath is not null)
            {
                File.AppendAllText(_livePath, message + Environment.NewLine);
                WriteHangResult(_livePath, message);
            }

            Environment.Exit(4);
        }
    }
}
