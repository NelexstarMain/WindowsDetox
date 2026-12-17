using System.Text.RegularExpressions;

namespace Blocker.UI.Controls.Rendering;

/// <summary>Splits a hero value into the figures drawn in the display digits and the words shown beside them in the text face.</summary>
internal static partial class HeroNumber
{
    /// <summary>Splits <paramref name="value"/>: "1 h 30 min" -> ("1:30", "h"), "2 / 4 tasks" -> ("2/4", "tasks"), "now" -> ("now", null).</summary>
    /// <param name="value">The hero value as the plugin wrote it.</param>
    /// <returns>The figures and the unit words, or the value unchanged with no unit when it holds no digit.</returns>
    public static (string Figures, string? Unit) Split(string value)
    {
        string trimmed = value.Trim();
        if (!trimmed.Any(char.IsAsciiDigit))
        {
            return (value, null);
        }

        Match duration = Duration().Match(trimmed);
        if (duration.Success)
        {
            return duration.Groups[2].Success
                ? ($"{duration.Groups[1].Value}:{duration.Groups[2].Value.PadLeft(2, '0')}", "h")
                : (duration.Groups[1].Value, "h");
        }

        string[] tokens = trimmed.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        string figures = string.Concat(tokens.Where(IsFigure));
        string unit = string.Join(' ', tokens.Where(t => !IsFigure(t)));
        return (figures, unit.Length == 0 ? null : unit);
    }

    private static bool IsFigure(string token) => token.All(c => char.IsAsciiDigit(c) || c is ':' or '/' or '.' or ',' or '%');

    [GeneratedRegex(@"^(\d+)\s*h(?:\s+(\d+)\s*min)?$")]
    private static partial Regex Duration();
}
