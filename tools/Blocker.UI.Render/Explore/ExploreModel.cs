namespace Blocker.UI.Render.Explore;

/// <summary>What a run is allowed to do and where it writes.</summary>
/// <param name="Steps">Number of top-level steps.</param>
/// <param name="PluginsDirectory">Folder with one <c>plugin.json</c> folder per bundled plugin.</param>
/// <param name="OutputDirectory">Folder for screenshots and logs, or <see langword="null"/> to write nothing but the violation screenshots to a temp folder.</param>
/// <param name="ScreenshotEvery">Saves a screenshot every this many steps; 0 for none.</param>
internal sealed record ExploreOptions(int Steps, string PluginsDirectory, string? OutputDirectory = null, int ScreenshotEvery = 0);

/// <summary>One invariant that did not hold.</summary>
/// <param name="Seed">The seed of the run.</param>
/// <param name="Step">The step after which it was seen.</param>
/// <param name="Kind">Short name of the invariant.</param>
/// <param name="Signature">Stable identity of the cause across steps and seeds.</param>
/// <param name="Message">What is wrong.</param>
/// <param name="Page">The page on screen.</param>
/// <param name="Screenshot">Path of the screenshot taken when it was seen.</param>
/// <param name="Actions">The last actions before it.</param>
/// <param name="IsNotice">Whether it is only worth a look (an error snackbar, a covered control), not a failure.</param>
internal sealed record Violation(int Seed, int Step, string Kind, string Signature, string Message, string Page, string? Screenshot, IReadOnlyList<string> Actions, bool IsNotice = false);

/// <summary>Everything a run produced.</summary>
[System.Text.Json.Serialization.JsonObjectCreationHandling(System.Text.Json.Serialization.JsonObjectCreationHandling.Populate)]
internal sealed class ExploreResult
{
    public required int Seed { get; init; }

    public List<Violation> Violations { get; } = [];

    public List<string> ActionLog { get; } = [];

    public SortedSet<string> Coverage { get; } = new(StringComparer.Ordinal);

    public SortedSet<string> PagesVisited { get; } = new(StringComparer.Ordinal);

    public int StepsRun { get; set; }

    [System.Text.Json.Serialization.JsonIgnore]
    public IEnumerable<Violation> Failures => Violations.Where(v => !v.IsNotice);
}

/// <summary>One thing the explorer can do next, with the weight it is chosen by.</summary>
/// <param name="Kind">Short name: navigate, click, type, key, scroll, resize, time, macro, dialog.</param>
/// <param name="Label">What it acts on, as written in the action log.</param>
/// <param name="Weight">Relative likelihood.</param>
/// <param name="Run">Does it.</param>
internal sealed record PlannedAction(string Kind, string Label, int Weight, Func<Task> Run)
{
    public string Text => $"{Kind}: {Label}";
}

/// <summary>What the planner and the macros share while a run goes on.</summary>
internal sealed class ExploreState
{
    public HashSet<string> VisitedPages { get; } = new(StringComparer.Ordinal);

    public SortedSet<string> Coverage { get; } = new(StringComparer.Ordinal);

    public List<Finding> Notices { get; } = [];

    public List<string> Log { get; } = [];

    public Func<string, Task>? Capture { get; set; }

    public bool NavigationLocked { get; set; }

    public bool InMacro { get; set; }

    public void Record(string line) => Log.Add(line);
}
