using System.Text.Json;

namespace Blocker.HumanTest.Core;

public enum StepKind
{
    Launch,
    Click,
    Type,
    Key,
    Expect,
    ExpectGone,
    Screenshot,
}

public sealed record HumanStep(StepKind Kind, string Target, string Text, TimeSpan Timeout)
{
    public static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(10);

    public string Describe() => Kind switch
    {
        StepKind.Launch => "launch",
        StepKind.Type => $"type \"{Text}\" into {Target}",
        _ => $"{Kind.ToString().ToLowerInvariant()} {Target}",
    };
}

public sealed record HumanScenario(string Name, int? Issue, IReadOnlyList<HumanStep> Steps)
{
    private static readonly Dictionary<string, StepKind> ActionKeys = new(StringComparer.Ordinal)
    {
        ["launch"] = StepKind.Launch,
        ["click"] = StepKind.Click,
        ["type"] = StepKind.Type,
        ["key"] = StepKind.Key,
        ["expect"] = StepKind.Expect,
        ["expectGone"] = StepKind.ExpectGone,
        ["screenshot"] = StepKind.Screenshot,
    };

    public static HumanScenario Parse(string json)
    {
        using JsonDocument document = JsonDocument.Parse(json);
        JsonElement root = document.RootElement;
        string name = root.TryGetProperty("name", out JsonElement nameElement) ? nameElement.GetString() ?? "" : "";
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new FormatException("the scenario needs a name");
        }

        int? issue = root.TryGetProperty("issue", out JsonElement issueElement) ? issueElement.GetInt32() : null;
        List<HumanStep> steps = root.TryGetProperty("steps", out JsonElement stepsElement)
            ? stepsElement.EnumerateArray().Select((step, index) => ParseStep(step, index + 1)).ToList()
            : [];
        if (steps.Count == 0)
        {
            throw new FormatException($"scenario \"{name}\" has no steps");
        }

        return new HumanScenario(name, issue, steps);
    }

    private static HumanStep ParseStep(JsonElement step, int number)
    {
        List<JsonProperty> actions = step.EnumerateObject().Where(p => ActionKeys.ContainsKey(p.Name)).ToList();
        if (actions.Count != 1)
        {
            throw new FormatException($"step {number} needs exactly one of: {string.Join(", ", ActionKeys.Keys)}");
        }

        StepKind kind = ActionKeys[actions[0].Name];
        string target = actions[0].Value.ValueKind == JsonValueKind.String ? actions[0].Value.GetString()! : "";
        string text = step.TryGetProperty("text", out JsonElement textElement) ? textElement.GetString() ?? "" : "";
        if (kind == StepKind.Type && text.Length == 0)
        {
            throw new FormatException($"step {number} types into {target} but has no text");
        }

        if (kind != StepKind.Launch && target.Length == 0)
        {
            throw new FormatException($"step {number} ({actions[0].Name}) needs a non-empty string value");
        }

        TimeSpan timeout = step.TryGetProperty("timeoutSeconds", out JsonElement timeoutElement)
            ? TimeSpan.FromSeconds(timeoutElement.GetDouble())
            : HumanStep.DefaultTimeout;
        return new HumanStep(kind, target, text, timeout);
    }
}
