using System.Text.Json;
using System.Text.RegularExpressions;

namespace Blocker.Core.Feedback;

/// <summary>The outcome of building the relay request: either the JSON body or every reason it could not be built.</summary>
/// <param name="Json">The request body, or <see langword="null"/> when the report is invalid.</param>
/// <param name="Errors">Messages for the user; empty when the body was built.</param>
public sealed record PayloadResult(string? Json, IReadOnlyList<string> Errors)
{
    /// <summary>Gets whether <see cref="Json"/> is available.</summary>
    public bool IsValid => Json is not null;
}

/// <summary>Validates a report against <see cref="ReportLimits"/> and serializes it for the relay.</summary>
public static partial class ProblemReportPayload
{
    /// <summary>Builds the JSON body of the relay request.</summary>
    /// <param name="report">The report.</param>
    /// <returns>The body, or the problems that prevent sending.</returns>
    public static PayloadResult Build(ProblemReport report)
    {
        ArgumentNullException.ThrowIfNull(report);
        string title = Whitespace().Replace(report.Title, " ").Trim();
        string description = report.Description.Trim();
        List<string> errors = [];
        CheckText(title, ReportLimits.TitleMaxLength, "Enter a title.", $"The title is longer than {ReportLimits.TitleMaxLength} characters.", errors);
        CheckText(description, ReportLimits.DescriptionMaxLength, "Describe the problem.", $"The description is longer than {ReportLimits.DescriptionMaxLength} characters.", errors);
        if (report.Screenshots.Count > ReportLimits.MaxScreenshots)
        {
            errors.Add($"At most {ReportLimits.MaxScreenshots} screenshots can be attached.");
        }

        string? logs = string.IsNullOrWhiteSpace(report.Logs) ? null : report.Logs.Trim();
        if (logs?.Length > ReportLimits.LogsMaxLength)
        {
            errors.Add($"The logs are longer than {ReportLimits.LogsMaxLength} characters.");
        }

        errors.AddRange(report.Screenshots.Select(ScreenshotCheck.Validate).OfType<string>());
        if (string.IsNullOrWhiteSpace(report.AppVersion) || string.IsNullOrWhiteSpace(report.OsVersion))
        {
            errors.Add("Version information is missing.");
        }

        if (errors.Count > 0)
        {
            return new PayloadResult(null, errors);
        }

        Dictionary<string, object> body = new()
        {
            ["title"] = title,
            ["description"] = description,
            ["appVersion"] = report.AppVersion.Trim(),
            ["osVersion"] = report.OsVersion.Trim(),
            ["screenshots"] = report.Screenshots.Select(s => Convert.ToBase64String(s.Bytes)),
        };
        if (logs is not null)
        {
            body["logs"] = logs;
        }

        string json = JsonSerializer.Serialize(body);
        return new PayloadResult(json, []);
    }

    private static void CheckText(string text, int maxLength, string missing, string tooLong, List<string> errors)
    {
        if (text.Length == 0)
        {
            errors.Add(missing);
        }
        else if (text.Length > maxLength)
        {
            errors.Add(tooLong);
        }
    }

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();
}
