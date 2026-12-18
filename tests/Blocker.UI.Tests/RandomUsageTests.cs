using System.Text;
using Blocker.UI.Render.Explore;

namespace Blocker.UI.Tests;

/// <summary>
/// A seeded random user on the real main window: navigates every page, clicks, toggles, types hostile text, opens and dismisses dialogs, resizes
/// the window and lets time pass. The seeds are fixed, so a failure names the seed and the actions that led to it; replay one with
/// <c>dotnet run --project tools/Blocker.UI.Render -- --explore --seeds N --steps M</c> to get screenshots.
/// </summary>
public sealed class RandomUsageTests
{
    private const int Steps = 20;

    [Theory]
    [InlineData(9)]
    [InlineData(13)]
    [InlineData(15)]
    [InlineData(16)]
    [InlineData(20)]
    [InlineData(31)]
    public async Task Random_usage_keeps_every_invariant(int seed)
    {
        ExploreResult result = await Run(seed, Steps);

        Assert.True(!result.Failures.Any(), Describe(result));
    }

    [Fact]
    public async Task The_same_seed_does_the_same_actions()
    {
        ExploreResult first = await Run(seed: 7, steps: 12);
        ExploreResult second = await Run(seed: 7, steps: 12);

        Assert.Equal(WithoutTimings(first.ActionLog), WithoutTimings(second.ActionLog));
    }

    private static Task<ExploreResult> Run(int seed, int steps) =>
        HeadlessUi.RunAsync(
            async () =>
            {
                string plugins = Path.Combine(AppContext.BaseDirectory, "plugins");
                using ExploreSession session = await ExploreSession.CreateAsync(plugins);
                return await new RandomExplorer(session, seed, new ExploreOptions(steps, plugins)).RunAsync();
            });

    private static string[] WithoutTimings(IEnumerable<string> log) =>
        [.. log.Select(line => System.Text.RegularExpressions.Regex.Replace(line, @"  \(\d+ run \+ \d+ settle \+ \d+ check ms\)$", string.Empty))];

    private static string Describe(ExploreResult result)
    {
        StringBuilder text = new();
        _ = text.AppendLine($"Seed {result.Seed} broke {result.Failures.Count()} invariant(s). Replay: dotnet run --project tools/Blocker.UI.Render -- --explore --seeds {result.Seed} --steps {Steps}");
        foreach (Violation violation in result.Failures)
        {
            _ = text.AppendLine($"- step {violation.Step} [{violation.Kind}] on '{violation.Page}': {violation.Message}");
            foreach (string action in violation.Actions)
            {
                _ = text.AppendLine("      " + action);
            }
        }

        return text.ToString();
    }
}
