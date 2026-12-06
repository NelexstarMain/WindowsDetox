using System.Globalization;
using System.Xml.Linq;

namespace Blocker.UI.Controls.Tests;

public sealed class ThemeMotionTests
{
    private const string MotionPrefix = "Blocker.Motion.";

    private static readonly XNamespace Presentation = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly XNamespace Xaml = "http://schemas.microsoft.com/winfx/2006/xaml";
    private static readonly string[] TimingAttributes = ["Duration", "GeneratedDuration", "BeginTime"];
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
            .Where(e => e.Name.LocalName.EndsWith("Ease", StringComparison.Ordinal) && e.Attribute(Xaml + "Key") is null)
            .Select(e => e.Name.LocalName)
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
            .Where(e => e.Name == Presentation + "Duration" || e.Name.LocalName == "TimeSpan")
            .Select(e => e.Attribute(Xaml + "Key")!.Value[MotionPrefix.Length..])
            .ToArray();

        Assert.All(timingKeys, key => Assert.Contains(key, AllowedTimingKeys));
    }

    [Fact]
    public void Every_scaled_element_scales_around_its_centre()
    {
        string[] offenders = Theme.Value.Descendants()
            .Where(e => e.Name.LocalName == "ScaleTransform")
            .Select(scale => scale.Ancestors().First(a => a.Name.LocalName.EndsWith(".RenderTransform", StringComparison.Ordinal)).Parent!)
            .Where(owner => owner.Attribute("RenderTransformOrigin")?.Value != "0.5,0.5")
            .Select(owner => owner.Attribute(Xaml + "Name")?.Value ?? owner.Name.LocalName)
            .ToArray();

        Assert.Empty(offenders);
    }

    [Fact]
    public void Buttons_press_in_quickly()
    {
        XElement transition = Transition(StyleOf("Blocker.Button.Base"), to: "Pressed", from: null);

        Assert.InRange(Seconds(transition.Attribute("GeneratedDuration")!.Value), 0.001, 0.06);
    }

    [Fact]
    public void Buttons_release_slower_than_they_press()
    {
        XElement transition = Transition(StyleOf("Blocker.Button.Base"), to: null, from: "Pressed");

        Assert.InRange(Seconds(transition.Attribute("GeneratedDuration")!.Value), 0.12, 0.16);
    }

    [Fact]
    public void Checkbox_tick_draws_after_the_box_has_started_to_change()
    {
        XElement transition = Transition(StyleOf("Blocker.Check.Task"), to: "Checked", from: null);

        Assert.Contains(transition.Descendants(Presentation + "DoubleAnimation"), a => a.Attribute("BeginTime") is not null);
    }

    [Fact]
    public void Toggle_thumb_returns_faster_than_it_leaves()
    {
        XElement checkStates = StyleOf("ui:ToggleSwitch")
            .Descendants(Presentation + "VisualStateGroup")
            .Single(g => g.Attribute(Xaml + "Name")?.Value == "CheckStates");
        XElement toUnchecked = Transition(checkStates, to: "Unchecked", from: null);
        XElement toChecked = Transition(checkStates, to: null, from: null);

        Assert.True(Seconds(toUnchecked.Attribute("GeneratedDuration")!.Value) < Seconds(toChecked.Attribute("GeneratedDuration")!.Value));
    }

    [Theory]
    [InlineData("Blocker.Check.Task")]
    [InlineData("ui:ToggleSwitch")]
    public void Toggles_fade_into_the_disabled_state(string style)
    {
        XElement disabled = StyleOf(style)
            .Descendants(Presentation + "VisualState")
            .Single(v => v.Attribute(Xaml + "Name")?.Value == "Disabled");

        Assert.NotEmpty(disabled.Descendants(Presentation + "DoubleAnimation"));
    }

    [Fact]
    public void Chip_focus_ring_fades_through_the_focus_states()
    {
        XElement chip = StyleOf("Blocker.Chip");

        Assert.Contains(chip.Descendants(Presentation + "VisualStateGroup"), g => g.Attribute(Xaml + "Name")?.Value == "FocusStates");
    }

    private static XElement Transition(XElement style, string? to, string? from) => style
        .Descendants(Presentation + "VisualTransition")
        .Single(t => t.Attribute("To")?.Value == to && t.Attribute("From")?.Value == from);

    private static XElement StyleOf(string keyOrTargetType) => Theme.Value.Descendants(Presentation + "Style")
        .Single(s => s.Attribute(Xaml + "Key")?.Value == keyOrTargetType
            || (s.Attribute(Xaml + "Key") is null && s.Attribute("TargetType")?.Value == keyOrTargetType));

    private static bool IsMotionReference(string value) =>
        value.StartsWith("{StaticResource " + MotionPrefix, StringComparison.Ordinal) && value.EndsWith('}');

    private static double Seconds(string reference)
    {
        string key = reference["{StaticResource ".Length..^1];
        XElement duration = Theme.Value.Descendants(Presentation + "Duration")
            .Single(e => e.Attribute(Xaml + "Key")?.Value == key);
        return TimeSpan.Parse(duration.Value, CultureInfo.InvariantCulture).TotalSeconds;
    }

    private static string ThemePath()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory is not null)
        {
            string candidate = Path.Combine(directory.FullName, "src", "Blocker.UI.Controls", "Themes", "Blocker.xaml");
            if (File.Exists(candidate))
            {
                return candidate;
            }

            directory = directory.Parent;
        }

        throw new FileNotFoundException("Blocker.xaml was not found above the test binaries.");
    }
}
