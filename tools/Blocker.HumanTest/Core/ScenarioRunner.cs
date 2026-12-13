namespace Blocker.HumanTest.Core;

public sealed record StepResult(string Description, bool Passed, string Detail);

public sealed record ScenarioResult(string Name, IReadOnlyList<StepResult> Steps)
{
    public bool Passed => Steps.All(s => s.Passed);
}

public sealed class ScenarioRunner(IDesktop desktop, TimeProvider clock, Func<TimeSpan, Task> pause)
{
    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(250);

    public async Task<ScenarioResult> RunAsync(HumanScenario scenario)
    {
        List<StepResult> results = [];
        foreach (HumanStep step in scenario.Steps)
        {
            StepResult result = await RunStepAsync(step);
            results.Add(result);
            if (!result.Passed)
            {
                string? screenshotError = TryScreenshot($"failure-{scenario.Name.Replace(' ', '-')}");
                string screenshotNote = screenshotError is null ? "" : $" (failure screenshot not saved: {screenshotError})";
                results[^1] = result with { Detail = $"{result.Detail}{screenshotNote} | {TryDescribe()}" };

                break;
            }
        }

        return new ScenarioResult(scenario.Name, results);
    }

    private async Task<StepResult> RunStepAsync(HumanStep step)
    {
        try
        {
            string? failure = step.Kind switch
            {
                StepKind.Launch => Do(desktop.Launch),
                StepKind.Key => Do(() => desktop.PressKey(step.Target)),
                StepKind.Screenshot => Do(() => desktop.Screenshot(step.Target)),
                StepKind.Click => await WaitAsync(() => desktop.TryClick(step.Target), step, $"no control named \"{step.Target}\" to click"),
                StepKind.Type => await WaitAsync(() => desktop.TryType(step.Target, step.Text), step, $"no text box named \"{step.Target}\""),
                StepKind.Expect => await WaitAsync(() => desktop.HasText(step.Target), step, $"\"{step.Target}\" never appeared"),
                StepKind.ExpectGone => await WaitAsync(() => !desktop.HasText(step.Target), step, $"\"{step.Target}\" was still shown"),
                _ => $"unsupported step {step.Kind}",
            };
            return new StepResult(step.Describe(), failure is null, failure ?? "");
        }
        catch (Exception ex)
        {
            return new StepResult(step.Describe(), false, ex.Message);
        }
    }

    private static string? Do(Action action)
    {
        action();
        return null;
    }

    private async Task<string?> WaitAsync(Func<bool> attempt, HumanStep step, string failure)
    {
        DateTimeOffset deadline = clock.GetUtcNow() + step.Timeout;
        Exception? lastReadFailure = null;
        while (!TryAttempt(attempt, ref lastReadFailure))
        {
            if (clock.GetUtcNow() >= deadline)
            {
                string cause = lastReadFailure is null ? string.Empty : $" (last screen read failed: {lastReadFailure.Message})";
                return $"{failure} within {step.Timeout.TotalSeconds:0.#} s{cause}";
            }

            await pause(PollInterval);
        }

        return null;
    }

    private static bool TryAttempt(Func<bool> attempt, ref Exception? lastReadFailure)
    {
        try
        {
            return attempt();
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            lastReadFailure = ex;
            return false;
        }
    }

    private string TryDescribe()
    {
        try
        {
            return desktop.Describe();
        }
        catch (Exception ex)
        {
            return $"desktop could not be described: {ex.Message}";
        }
    }

    private string? TryScreenshot(string name)
    {
        try
        {
            desktop.Screenshot(name);
            return null;
        }
        catch (Exception ex)
        {
            return ex.Message;
        }
    }
}
