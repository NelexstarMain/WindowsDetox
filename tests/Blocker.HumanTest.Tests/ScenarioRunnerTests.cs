using Blocker.HumanTest.Core;
using Microsoft.Extensions.Time.Testing;

namespace Blocker.HumanTest.Tests;

public sealed class ScenarioRunnerTests
{
    private readonly FakeTimeProvider _clock = new();
    private readonly FakeDesktop _desktop = new();

    private ScenarioRunner CreateRunner() => new(_desktop, _clock, interval =>
    {
        _clock.Advance(interval);
        _desktop.Tick(_clock.GetUtcNow());
        return Task.CompletedTask;
    });

    [Fact]
    public async Task Passing_scenario_reports_every_step_as_passed()
    {
        _desktop.VisibleTexts.Add("Session");
        HumanScenario scenario = Scenario("""[ { "launch": true }, { "click": "Session" }, { "expect": "Session" } ]""");

        ScenarioResult result = await CreateRunner().RunAsync(scenario);

        Assert.True(result.Passed);
        Assert.All(result.Steps, s => Assert.True(s.Passed));
        Assert.Equal(["launch", "click Session"], _desktop.Actions);
    }

    [Fact]
    public async Task Expect_waits_until_the_text_appears()
    {
        _desktop.ShowLater("Saved", _clock.GetUtcNow() + TimeSpan.FromSeconds(3));

        ScenarioResult result = await CreateRunner().RunAsync(Scenario("""[ { "launch": true }, { "expect": "Saved" } ]"""));

        Assert.True(result.Passed);
    }

    [Fact]
    public async Task Expect_fails_after_its_timeout_and_stops_the_scenario_with_a_failure_screenshot()
    {
        HumanScenario scenario = Scenario("""[ { "launch": true }, { "expect": "Saved", "timeoutSeconds": 2 }, { "click": "Next" } ]""");

        ScenarioResult result = await CreateRunner().RunAsync(scenario);

        Assert.False(result.Passed);
        Assert.Equal(2, result.Steps.Count);
        Assert.Contains("Saved", result.Steps[1].Detail, StringComparison.Ordinal);
        Assert.Contains("failure-demo", _desktop.Screenshots);
        Assert.DoesNotContain("click Next", _desktop.Actions);
        Assert.True(_clock.GetUtcNow() - _clock.Start >= TimeSpan.FromSeconds(2));
    }

    [Fact]
    public async Task Expect_keeps_waiting_when_reading_the_screen_fails_for_a_moment()
    {
        _desktop.VisibleTexts.Add("Mossy rock");
        _desktop.ReadFailuresLeft = 2;

        ScenarioResult result = await CreateRunner().RunAsync(Scenario("""[ { "launch": true }, { "expect": "Mossy rock" } ]"""));

        Assert.True(result.Passed);
    }

    [Fact]
    public async Task Expect_reports_the_read_failure_when_the_screen_never_becomes_readable()
    {
        _desktop.VisibleTexts.Add("Mossy rock");
        _desktop.ReadFailuresLeft = int.MaxValue;

        ScenarioResult result = await CreateRunner().RunAsync(Scenario("""[ { "launch": true }, { "expect": "Mossy rock", "timeoutSeconds": 2 } ]"""));

        Assert.False(result.Passed);
        Assert.Contains("element not available", result.Steps[1].Detail, StringComparison.Ordinal);
        Assert.True(_clock.GetUtcNow() - _clock.Start >= TimeSpan.FromSeconds(2));
    }

    [Fact]
    public async Task Click_retries_until_the_control_exists()
    {
        _desktop.ShowLater("OK", _clock.GetUtcNow() + TimeSpan.FromSeconds(1));

        ScenarioResult result = await CreateRunner().RunAsync(Scenario("""[ { "launch": true }, { "click": "OK" } ]"""));

        Assert.True(result.Passed);
        Assert.Contains("click OK", _desktop.Actions);
    }

    [Fact]
    public async Task Expect_gone_passes_once_the_text_disappears()
    {
        _desktop.VisibleTexts.Add("Sending");
        _desktop.HideLater("Sending", _clock.GetUtcNow() + TimeSpan.FromSeconds(2));

        ScenarioResult result = await CreateRunner().RunAsync(Scenario("""[ { "launch": true }, { "expectGone": "Sending" } ]"""));

        Assert.True(result.Passed);
    }

    [Fact]
    public async Task Type_key_and_screenshot_reach_the_desktop()
    {
        _desktop.VisibleTexts.Add("Title");
        HumanScenario scenario = Scenario("""
            [ { "launch": true }, { "type": "Title", "text": "Hi" }, { "key": "Enter" }, { "screenshot": "done" } ]
            """);

        ScenarioResult result = await CreateRunner().RunAsync(scenario);

        Assert.True(result.Passed);
        Assert.Equal(["launch", "type Title=Hi", "key Enter"], _desktop.Actions);
        Assert.Equal(["done"], _desktop.Screenshots);
    }

    [Fact]
    public async Task Desktop_exception_fails_the_step_instead_of_crashing()
    {
        _desktop.LaunchError = new InvalidOperationException("app did not start");

        ScenarioResult result = await CreateRunner().RunAsync(Scenario("""[ { "launch": true }, { "expect": "x" } ]"""));

        Assert.False(result.Passed);
        Assert.Single(result.Steps);
        Assert.Contains("app did not start", result.Steps[0].Detail, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Failed_failure_screenshot_is_reported_on_the_failing_step()
    {
        _desktop.ScreenshotError = new IOException("disk full");

        ScenarioResult result = await CreateRunner().RunAsync(Scenario("""[ { "launch": true }, { "expect": "x", "timeoutSeconds": 1 } ]"""));

        Assert.Contains("disk full", result.Steps[^1].Detail, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Failing_step_reports_what_the_desktop_showed()
    {
        _desktop.VisibleTexts.Add("Session");

        ScenarioResult result = await CreateRunner().RunAsync(Scenario("""[ { "launch": true }, { "click": "Insights", "timeoutSeconds": 1 } ]"""));

        Assert.Contains("on screen: Session", result.Steps[^1].Detail, StringComparison.Ordinal);
    }

    private static HumanScenario Scenario(string steps) => HumanScenario.Parse($$"""{ "name": "demo", "steps": {{steps}} }""");

    private sealed class FakeDesktop : IDesktop
    {
        private readonly List<(string Text, DateTimeOffset At, bool Show)> _pending = [];

        public HashSet<string> VisibleTexts { get; } = [];
        public List<string> Actions { get; } = [];
        public List<string> Screenshots { get; } = [];
        public Exception? LaunchError { get; set; }
        public Exception? ScreenshotError { get; set; }

        public void ShowLater(string text, DateTimeOffset at) => _pending.Add((text, at, true));
        public void HideLater(string text, DateTimeOffset at) => _pending.Add((text, at, false));

        public void Tick(DateTimeOffset now)
        {
            foreach ((string text, DateTimeOffset at, bool show) in _pending.Where(p => p.At <= now).ToList())
            {
                if (show)
                {
                    VisibleTexts.Add(text);
                }
                else
                {
                    VisibleTexts.Remove(text);
                }

                _pending.Remove((text, at, show));
            }
        }

        public void Launch()
        {
            if (LaunchError is not null)
            {
                throw LaunchError;
            }

            Actions.Add("launch");
        }

        public bool TryClick(string name)
        {
            if (!VisibleTexts.Contains(name))
            {
                return false;
            }

            Actions.Add($"click {name}");
            return true;
        }

        public bool TryType(string field, string text)
        {
            if (!VisibleTexts.Contains(field))
            {
                return false;
            }

            Actions.Add($"type {field}={text}");
            return true;
        }

        public void PressKey(string key) => Actions.Add($"key {key}");
        public int ReadFailuresLeft { get; set; }

        public bool HasText(string text)
        {
            if (ReadFailuresLeft > 0)
            {
                ReadFailuresLeft--;
                throw new InvalidOperationException("element not available");
            }

            return VisibleTexts.Contains(text);
        }

        public string Describe() => $"on screen: {string.Join(", ", VisibleTexts)}";
        public void Screenshot(string name)
        {
            if (ScreenshotError is not null)
            {
                throw ScreenshotError;
            }

            Screenshots.Add(name);
        }
    }
}
