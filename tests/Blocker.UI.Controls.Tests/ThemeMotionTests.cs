using System.Globalization;
using System.Xml.Linq;

namespace Blocker.UI.Controls.Tests;

public sealed class ThemeMotionTests
{
    private const string MotionPrefix = "Blocker.Motion.";
    private const string CentreOrigin = "50%,50%";

    private static readonly XNamespace Xaml = "http://schemas.microsoft.com/winfx/2006/xaml";
    private static readonly string[] TimingAttributes = ["Duration", "Delay"];
    private static readonly string[] AllowedTimingKeys = ["Fast", "Normal", "Emphasis", "Exit", "Press", "TickDelay"];

    private static readonly Lazy<XDocument> Theme = new(() => XDocument.Load(ThemePath()));

    [Fact]
    public void Timings_reference_shared_motion_resources_or_snap_instantly()
    {
        List<string> offenders = [];
        foreach (XElement element in Theme.Value.Descendants())
        {
            foreach (string name in TimingAttributes)
            {
                string? value = element.Attribute(name)?.Value;
                if (value is not null && value != "0" && !IsMotionReference(value))
                {
                    offenders.Add($"{element.Name.LocalName} {name}=\"{value}\"");
                }
            }
        }

        Assert.Empty(offenders);
    }

    [Fact]
    public void Easing_is_never_declared_inline()
    {
        string[] inline = Theme.Value.Descendants()
            .Where(e => e.Name.LocalName.EndsWith("Ease", StringComparison.Ordinal)
                || e.Name.LocalName.Contains("EaseIn", StringComparison.Ordinal)
                || e.Name.LocalName.Contains("EaseOut", StringComparison.Ordinal)
                || e.Name.LocalName.EndsWith("Easing", StringComparison.Ordinal))
            .Where(e => e.Attribute(Xaml + "Key") is null)
            .Select(e => e.Name.LocalName)
            .Concat(Theme.Value.Descendants()
                .Select(e => e.Attribute("Easing")?.Value)
                .OfType<string>()
                .Where(value => !IsMotionReference(value)))
            .ToArray();

        Assert.Empty(inline);
    }

    [Fact]
    public void Every_referenced_motion_resource_is_defined()
    {
        HashSet<string> defined = Theme.Value.Descendants()
            .Select(e => e.Attribute(Xaml + "Key")?.Value)
            .OfType<string>()
            .ToHashSet();
        string[] missing = Theme.Value.Descendants()
            .SelectMany(e => e.Attributes())
            .Select(a => a.Value)
            .Where(IsMotionReference)
            .Select(v => v[(v.IndexOf(MotionPrefix, StringComparison.Ordinal))..^1])
            .Where(key => !defined.Contains(key))
            .Distinct()
            .ToArray();

        Assert.Empty(missing);
    }

    [Fact]
    public void Timing_resources_defined_by_the_theme_are_a_small_known_set()
    {
        string[] timingKeys = Theme.Value.Descendants()
            .Where(e => e.Name.LocalName == "TimeSpan")
            .Select(e => e.Attribute(Xaml + "Key")!.Value[MotionPrefix.Length..])
            .ToArray();

        Assert.NotEmpty(timingKeys);
        Assert.All(timingKeys, key => Assert.Contains(key, AllowedTimingKeys));
    }

    [Fact]
    public void Every_scaled_element_scales_around_its_centre()
    {
        List<string> offenders = [];
        foreach (XElement theme in Themes())
        {
            foreach (XElement style in theme.Descendants().Where(e => e.Name.LocalName == "Style"))
            {
                bool scales = style.Elements()
                    .Any(setter => setter.Attribute("Property")?.Value == "RenderTransform" && setter.Attribute("Value")?.Value.StartsWith("scale(", StringComparison.Ordinal) == true);
                if (!scales)
                {
                    continue;
                }

                string target = style.Attribute("Selector")!.Value.Split('#')[^1];
                XElement owner = NamedElement(theme, target);
                if (owner.Attribute("RenderTransformOrigin")?.Value != CentreOrigin)
                {
                    offenders.Add($"{theme.Attribute(Xaml + "Key")?.Value}: {target}");
                }
            }
        }

        Assert.Empty(offenders);
    }

    [Fact]
    public void Buttons_press_in_quickly()
    {
        XElement pressed = Style("Blocker.Button.Base", "^:pressed /template/ Border#Root");
        XElement transition = pressed.Descendants().Single(e => e.Name.LocalName == "TransformOperationsTransition");

        Assert.InRange(Seconds(transition.Attribute("Duration")!.Value), 0.001, 0.06);
    }

    [Fact]
    public void Buttons_release_slower_than_they_press()
    {
        XElement root = NamedElement(ThemeOf("Blocker.Button.Base"), "Root");
        XElement transition = TransitionsOf(root).Single(e => e.Name.LocalName == "TransformOperationsTransition");

        Assert.InRange(Seconds(transition.Attribute("Duration")!.Value), 0.12, 0.16);
    }

    [Fact]
    public void Checkbox_tick_draws_after_the_box_has_started_to_change()
    {
        XElement tick = NamedElement(ThemeOf("Blocker.Check.Task"), "Tick");

        Assert.Contains(TransitionsOf(tick), t => t.Name.LocalName == "DoubleTransition" && t.Attribute("Delay") is not null);
    }

    [Fact]
    public void Checkbox_fades_into_the_disabled_state()
    {
        XElement theme = ThemeOf("Blocker.Check.Task");
        XElement disabled = Style("Blocker.Check.Task", "^:disabled /template/ Grid#Root");
        XElement faded = NamedElement(theme, disabled.Attribute("Selector")!.Value.Split('#')[^1]);

        Assert.Contains(disabled.Elements(), setter => setter.Attribute("Property")?.Value == "Opacity");
        Assert.Contains(TransitionsOf(faded), t => t.Name.LocalName == "DoubleTransition" && t.Attribute("Property")?.Value == "Opacity");
    }

    [Fact]
    public void Chip_focus_ring_fades_through_the_focus_states()
    {
        XElement chip = ThemeOf("Blocker.Chip");
        XElement focused = Style("Blocker.Chip", "^:focus-visible /template/ Border#FocusRing");
        XElement ring = NamedElement(chip, "FocusRing");

        Assert.Contains(focused.Elements(), setter => setter.Attribute("Property")?.Value == "Opacity");
        Assert.Contains(TransitionsOf(ring), t => t.Name.LocalName == "DoubleTransition" && t.Attribute("Property")?.Value == "Opacity");
    }

    private static IEnumerable<XElement> Themes() => Theme.Value.Descendants().Where(e => e.Name.LocalName == "ControlTheme");

    private static XElement ThemeOf(string key) => Themes().Single(t => t.Attribute(Xaml + "Key")?.Value == key);

    private static XElement Style(string themeKey, string selector) => ThemeOf(themeKey)
        .Descendants()
        .Single(e => e.Name.LocalName == "Style" && e.Attribute("Selector")?.Value == selector);

    private static XElement NamedElement(XElement theme, string name) => theme
        .Descendants()
        .Single(e => e.Attribute(Xaml + "Name")?.Value == name);

    private static IEnumerable<XElement> TransitionsOf(XElement element) => element
        .Elements()
        .Where(e => e.Name.LocalName.EndsWith(".Transitions", StringComparison.Ordinal))
        .SelectMany(e => e.Descendants())
        .Where(e => e.Name.LocalName.EndsWith("Transition", StringComparison.Ordinal));

    private static bool IsMotionReference(string value) =>
        value.StartsWith("{StaticResource " + MotionPrefix, StringComparison.Ordinal) && value.EndsWith('}');

    private static double Seconds(string reference)
    {
        string key = reference["{StaticResource ".Length..^1];
        XElement duration = Theme.Value.Descendants()
            .Single(e => e.Name.LocalName == "TimeSpan" && e.Attribute(Xaml + "Key")?.Value == key);
        return TimeSpan.Parse(duration.Value, CultureInfo.InvariantCulture).TotalSeconds;
    }

    private static string ThemePath()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory is not null)
        {
            string candidate = Path.Combine(directory.FullName, "src", "Blocker.UI.Controls", "Themes", "Blocker.axaml");
            if (File.Exists(candidate))
            {
                return candidate;
            }

            directory = directory.Parent;
        }

        throw new FileNotFoundException("Blocker.axaml was not found above the test binaries.");
    }
}
