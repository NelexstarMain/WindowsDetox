using Blocker.HumanTest.Core;

namespace Blocker.HumanTest.Tests;

public sealed class HumanScenarioTests
{
    [Fact]
    public void Parse_reads_steps_in_order()
    {
        const string json = """
            {
              "name": "report a problem",
              "issue": 12,
              "steps": [
                { "launch": true },
                { "click": "Settings" },
                { "type": "Title", "text": "It crashed" },
                { "key": "Enter" },
                { "expect": "Thanks", "timeoutSeconds": 20 },
                { "expectGone": "Sending" },
                { "screenshot": "after-send" }
              ]
            }
            """;

        HumanScenario scenario = HumanScenario.Parse(json);

        Assert.Equal("report a problem", scenario.Name);
        Assert.Equal(12, scenario.Issue);
        Assert.Equal(
            [StepKind.Launch, StepKind.Click, StepKind.Type, StepKind.Key, StepKind.Expect, StepKind.ExpectGone, StepKind.Screenshot],
            scenario.Steps.Select(s => s.Kind));
        Assert.Equal(("Title", "It crashed"), (scenario.Steps[2].Target, scenario.Steps[2].Text));
        Assert.Equal(TimeSpan.FromSeconds(20), scenario.Steps[4].Timeout);
        Assert.Equal(HumanStep.DefaultTimeout, scenario.Steps[1].Timeout);
    }

    [Theory]
    [InlineData("""{ "name": "x", "steps": [] }""", "no steps")]
    [InlineData("""{ "steps": [ { "launch": true } ] }""", "name")]
    [InlineData("""{ "name": "x", "steps": [ { "fly": "away" } ] }""", "step 1")]
    [InlineData("""{ "name": "x", "steps": [ { "click": "A", "expect": "B" } ] }""", "step 1")]
    [InlineData("""{ "name": "x", "steps": [ { "type": "Title" } ] }""", "text")]
    public void Parse_rejects_invalid_scenarios(string json, string expectedMessagePart)
    {
        FormatException error = Assert.Throws<FormatException>(() => HumanScenario.Parse(json));

        Assert.Contains(expectedMessagePart, error.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Every_checked_in_scenario_parses()
    {
        string[] files = Directory.GetFiles(Path.Combine(AppContext.BaseDirectory, "human"), "*.json");

        Assert.NotEmpty(files);
        foreach (string file in files)
        {
            HumanScenario scenario = HumanScenario.Parse(File.ReadAllText(file));
            Assert.Equal(StepKind.Launch, scenario.Steps[0].Kind);
        }
    }
}
