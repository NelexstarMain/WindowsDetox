using System.Diagnostics;
using System.Text.RegularExpressions;
using Avalonia.Controls;
using Blocker.Contracts;
using Blocker.UI.Controls.Services;

namespace Blocker.UI.Render.Explore;

/// <summary>
/// Uses the real main window like a person would, at random but reproducibly: the same seed gives the same sequence of actions on the
/// same data. After every step it checks the invariants and records each violation once, with the seed, the step, the last actions and a screenshot.
/// </summary>
internal sealed partial class RandomExplorer
{
    private const int ActionTail = 14;
    private const int EntranceMs = 650;
    private const int DismissMs = 600;

    private readonly ExploreSession _session;
    private readonly int _seed;
    private readonly ExploreOptions _options;
    private readonly Random _random;
    private readonly ExploreState _state = new();
    private readonly ExplorePlanner _planner;
    private readonly HashSet<string> _reported = new(StringComparer.Ordinal);
    private readonly ExploreResult _result;
    private int _step;
    private int _flushed;
    private int _snackbarsChecked;

    public RandomExplorer(ExploreSession session, int seed, ExploreOptions options)
    {
        _session = session;
        _seed = seed;
        _options = options;
        _random = new Random(seed);
        _planner = new ExplorePlanner(session, _random, new ExploreText(_random), _state);
        _result = new ExploreResult { Seed = seed };
        if (options.ScreenshotEvery > 0)
        {
            _state.Capture = name => SaveScreenshotAsync(Slug($"{_step:D3}-{name}"));
        }
    }

    /// <summary>Runs the whole exploration.</summary>
    /// <returns>The violations, the action log and the coverage.</returns>
    public async Task<ExploreResult> RunAsync()
    {
        ExploreWatchdog.Partial = () => _result;
        for (_step = 1; _step <= _options.Steps; _step++)
        {
            PlannedAction action = _planner.Choose();
            string page = _session.CurrentPage();
            int lineIndex = _state.Log.Count;
            _state.Record($"{_step:D3} [{page}] {action.Text}");
            Stopwatch clock = Stopwatch.StartNew();
            FlushLive();
            ExploreWatchdog.Beat(_seed, _step, action.Text, LivePath());
            object? dialogBefore = _session.DialogCard();
            try
            {
                await action.Run();
            }
            catch (Exception ex)
            {
                await ReportAsync("exception-in-input", $"exception-in-input|{page}|{action.Kind}|{ex.GetType().Name}|{FirstBlockerFrame(ex)}", $"{action.Text} threw {ex.GetType().Name}: {ex.Message} | {FirstBlockerFrame(ex)}", page);
            }

            long ran = clock.ElapsedMilliseconds;
            await _session.SettleAsync();
            long settled = clock.ElapsedMilliseconds;
            await CheckAsync(action, dialogBefore, page);
            _state.Log[lineIndex] += $"  ({ran} run + {settled - ran} settle + {clock.ElapsedMilliseconds - settled} check ms)";
            bool dialogChanged = (dialogBefore is null) != (_session.DialogCard() is null);
            bool landmark = action.Kind is "navigate" or "resize" or "dialog-escape" or "dialog-button" || dialogChanged;
            if (_options.ScreenshotEvery > 0 && (_step % _options.ScreenshotEvery == 0 || landmark))
            {
                await SaveScreenshotAsync(Slug($"{_step:D3}-{action.Kind}-{action.Label}"));
            }

            FlushLive();
            if (_step % 25 == 0)
            {
                ExploreSession.FlushUnobserved();
            }
        }

        await FinishAsync();
        ExploreWatchdog.Stop();
        _result.ActionLog.AddRange(_state.Log);
        _result.StepsRun = _options.Steps;
        foreach (string line in _state.Coverage)
        {
            _ = _result.Coverage.Add(line);
        }

        foreach (string visited in _state.VisitedPages)
        {
            _ = _result.PagesVisited.Add(visited);
        }

        return _result;
    }

    private async Task CheckAsync(PlannedAction action, object? dialogBefore, string pageBefore)
    {
        string page = _session.CurrentPage();
        foreach (string error in _session.Errors.Distinct().ToArray())
        {
            await ReportAsync("exception", "exception|" + Digits().Replace(error, "#"), error, page);
        }

        _session.ClearErrors();
        foreach (string hazard in _session.Hazards.Distinct().ToArray())
        {
            await ReportAsync("freeze-on-key", "freeze-on-key|" + Digits().Replace(hazard, "#"), $"Pressing Delete would freeze the app: {hazard}", page);
        }

        _session.Hazards.Clear();
        foreach (Finding finding in await ConfirmedAsync(page, () => ExploreAudit.Run(_session.Window, page)))
        {
            await ReportAsync(finding.Kind, finding.Signature, finding.Message, page);
        }

        if (_step % 3 == 0 || action.Kind is "navigate" or "resize")
        {
            foreach (Finding finding in await ConfirmedAsync(page, () => ExploreAudit.RunBlankCheck(_session.Window, page)))
            {
                await ReportAsync(finding.Kind, finding.Signature, finding.Message, page);
            }
        }

        await CheckDialogAsync(action, dialogBefore, page);
        CheckNavigation(action, pageBefore, page);
        foreach (Finding notice in _state.Notices.ToArray())
        {
            await ReportAsync(notice.Kind, notice.Signature, notice.Message, page, isNotice: true);
        }

        _state.Notices.Clear();
        CheckSnackbars(page);
        foreach (Finding notice in _state.Notices.ToArray())
        {
            await ReportAsync(notice.Kind, notice.Signature, notice.Message, page, isNotice: true);
        }

        _state.Notices.Clear();
    }

    private async Task<IReadOnlyList<Finding>> ConfirmedAsync(string page, Func<IReadOnlyList<Finding>> audit)
    {
        IReadOnlyList<Finding> first = audit();
        HashSet<string> fresh = [.. first.Select(f => f.Signature).Where(s => !_reported.Contains(s))];
        if (fresh.Count == 0)
        {
            return [];
        }

        await _session.WaitAsync(EntranceMs);
        return [.. audit().Where(f => fresh.Contains(f.Signature))];
    }

    private async Task CheckDialogAsync(PlannedAction action, object? dialogBefore, string page)
    {
        if (dialogBefore is null || _session.DialogCard() is not { } cardAfter || !ReferenceEquals(cardAfter, dialogBefore))
        {
            return;
        }

        bool closes = action.Kind == "dialog-escape" || (action.Kind == "dialog-button" && ClosingButton().IsMatch(action.Label));
        if (closes)
        {
            await _session.WaitAsync(DismissMs);
            if (_session.DialogCard() is not { } still || !ReferenceEquals(still, dialogBefore))
            {
                return;
            }

            string title = TitleOf(cardAfter);
            await ReportAsync("dialog-stuck", $"dialog-stuck|{title}|{action.Text}", $"The dialog '{title}' stayed open after {action.Text}", page);
        }
    }

    private void CheckNavigation(PlannedAction action, string pageBefore, string pageAfter)
    {
        if (action.Kind != "navigate" || _session.OpenDialog() is not null)
        {
            return;
        }

        if (!string.Equals(action.Label, pageAfter, StringComparison.Ordinal) && _state.Log.Count > 0)
        {
            _state.Notices.Add(new Finding("navigation-ignored", $"navigation-ignored|{pageBefore}|{action.Label}", $"Clicking '{action.Label}' in the rail left the '{pageAfter}' page on screen (was '{pageBefore}')"));
        }
    }

    private void CheckSnackbars(string page)
    {
        while (_snackbarsChecked < _session.Snackbars.Shown.Count)
        {
            (string title, string message, NotificationSeverity severity) = _session.Snackbars.Shown[_snackbarsChecked++];
            if (severity == NotificationSeverity.Error)
            {
                _state.Notices.Add(new Finding("error-snackbar", $"error-snackbar|{title}|{Digits().Replace(message, "#")}", $"Error snackbar '{title}': {message}"));
            }
        }
    }

    private async Task FinishAsync()
    {
        if (_session.OpenDialog() is not null)
        {
            object? card = _session.DialogCard();
            await _session.KeyAsync(Avalonia.Input.PhysicalKey.Escape);
            await _session.SettleAsync();
            if (_session.OpenDialog() is not null && ReferenceEquals(card, _session.DialogCard()))
            {
                string title = TitleOf(_session.DialogCard()!);
                await ReportAsync("dialog-stuck", $"dialog-stuck|{title}|final Escape", $"The dialog '{title}' could not be closed with Escape at the end of the run", _session.CurrentPage());
            }
        }

        ExploreSession.FlushUnobserved();
        await _session.SettleAsync();
        foreach (string error in _session.Errors.Distinct().ToArray())
        {
            await ReportAsync("exception", "exception|" + Digits().Replace(error, "#"), error, _session.CurrentPage());
        }

        _session.ClearErrors();
    }

    private async Task ReportAsync(string kind, string signature, string message, string page, bool isNotice = false)
    {
        if (!_reported.Add(signature))
        {
            return;
        }

        string? screenshot = await SaveScreenshotAsync(Slug($"{_step:D3}-VIOLATION-{kind}"));
        string[] tail = [.. _state.Log.TakeLast(ActionTail)];
        _result.Violations.Add(new Violation(_seed, _step, kind, signature, message, page, screenshot, tail, isNotice));
    }

    private string? LivePath() =>
        _options.OutputDirectory is { } root ? Path.Combine(root, _seed.ToString("D3", System.Globalization.CultureInfo.InvariantCulture), "live.log") : null;

    private void FlushLive()
    {
        if (LivePath() is not { } path)
        {
            return;
        }

        _ = Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.AppendAllLines(path, _state.Log.Skip(_flushed));
        _flushed = _state.Log.Count;
    }

    private async Task<string?> SaveScreenshotAsync(string name)
    {
        string directory = Path.Combine(_options.OutputDirectory ?? Path.Combine(Path.GetTempPath(), "windowsdetox-explore"), _seed.ToString("D3", System.Globalization.CultureInfo.InvariantCulture));
        string path = Path.Combine(directory, name + ".png");
        try
        {
            await _session.SaveScreenshotAsync(path);
            return path;
        }
        catch (InvalidOperationException)
        {
            return null;
        }
    }

    private static string TitleOf(Control card) =>
        Avalonia.VisualTree.VisualExtensions.GetVisualDescendants(card).OfType<TextBlock>().FirstOrDefault(t => !string.IsNullOrWhiteSpace(t.Text))?.Text ?? "dialog";

    private static string FirstBlockerFrame(Exception exception) =>
        (exception.StackTrace ?? string.Empty).Split('\n').Select(l => l.Trim()).FirstOrDefault(l => l.Contains("Blocker.", StringComparison.Ordinal)) ?? "no Blocker frame";

    private static string Slug(string text)
    {
        string slug = NonName().Replace(text, "-").Trim('-');
        return slug.Length <= 80 ? slug : slug[..80];
    }

    [GeneratedRegex(@"\d+(\.\d+)?")]
    private static partial Regex Digits();

    [GeneratedRegex("[^A-Za-z0-9]+")]
    private static partial Regex NonName();

    [GeneratedRegex("'(cancel|close|keep[^']*|got it|no|ok|done|dismiss|not now|later)'", RegexOptions.IgnoreCase)]
    private static partial Regex ClosingButton();
}
