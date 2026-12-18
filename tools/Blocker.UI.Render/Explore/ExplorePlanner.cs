using System.Text.RegularExpressions;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.VisualTree;
using Blocker.UI.Controls.Services;
using Blocker.UI.Views;

namespace Blocker.UI.Render.Explore;

/// <summary>Looks at what is on screen and lists what a person could do next, with weights.</summary>
internal sealed partial class ExplorePlanner
{
    private static readonly (string Name, PhysicalKey Key, RawInputModifiers Modifiers)[] Keys =
    [
        ("Enter", PhysicalKey.Enter, RawInputModifiers.None),
        ("Escape", PhysicalKey.Escape, RawInputModifiers.None),
        ("Tab", PhysicalKey.Tab, RawInputModifiers.None),
        ("Shift+Tab", PhysicalKey.Tab, RawInputModifiers.Shift),
        ("Space", PhysicalKey.Space, RawInputModifiers.None),
        ("Down", PhysicalKey.ArrowDown, RawInputModifiers.None),
        ("Up", PhysicalKey.ArrowUp, RawInputModifiers.None),
        ("Left", PhysicalKey.ArrowLeft, RawInputModifiers.None),
        ("Right", PhysicalKey.ArrowRight, RawInputModifiers.None),
        ("Home", PhysicalKey.Home, RawInputModifiers.None),
        ("End", PhysicalKey.End, RawInputModifiers.None),
        ("PageDown", PhysicalKey.PageDown, RawInputModifiers.None),
        ("Delete", PhysicalKey.Delete, RawInputModifiers.None),
        ("Backspace", PhysicalKey.Backspace, RawInputModifiers.None),
        ("F5", PhysicalKey.F5, RawInputModifiers.None),
        ("Ctrl+S", PhysicalKey.S, RawInputModifiers.Control),
        ("Ctrl+Enter", PhysicalKey.Enter, RawInputModifiers.Control),
        ("Ctrl+F", PhysicalKey.F, RawInputModifiers.Control),
        ("Ctrl+A", PhysicalKey.A, RawInputModifiers.Control),
        ("Ctrl+1", PhysicalKey.Digit1, RawInputModifiers.Control),
        ("Ctrl+2", PhysicalKey.Digit2, RawInputModifiers.Control),
        ("Ctrl+3", PhysicalKey.Digit3, RawInputModifiers.Control),
        ("Ctrl+4", PhysicalKey.Digit4, RawInputModifiers.Control),
        ("Ctrl+5", PhysicalKey.Digit5, RawInputModifiers.Control),
        ("Ctrl+,", PhysicalKey.Comma, RawInputModifiers.Control),
    ];

    private static readonly (int Width, int Height)[] Sizes = [(900, 600), (900, 1000), (1600, 600), (1600, 1000), (1100, 700), (1280, 800), (1000, 650)];

    private readonly ExploreSession _session;
    private readonly Random _random;
    private readonly ExploreText _text;
    private readonly ExploreState _state;
    private readonly ExploreMacros _macros;

    public ExplorePlanner(ExploreSession session, Random random, ExploreText text, ExploreState state)
    {
        _session = session;
        _random = random;
        _text = text;
        _state = state;
        _macros = new ExploreMacros(this, session, random, text, state);
    }

    public Random Random => _random;

    public ExploreText Text => _text;

    public ExploreSession Session => _session;

    public ExploreState State => _state;

    public PlannedAction Choose()
    {
        List<PlannedAction> plan = Plan();
        int roll = _random.Next(plan.Sum(a => a.Weight));
        foreach (PlannedAction action in plan)
        {
            roll -= action.Weight;
            if (roll < 0)
            {
                return action;
            }
        }

        return plan[0];
    }

    public List<PlannedAction> Plan()
    {
        List<PlannedAction> plan = [];
        if (_session.OpenDialog() is { } dialog)
        {
            PlanDialog(plan, dialog);
            return plan;
        }

        PlanControls(plan);
        PlanWindowLevel(plan);
        if (!_state.InMacro)
        {
            _macros.Plan(plan);
        }

        return plan;
    }

    public IEnumerable<RailItem> RailItems() =>
        _session.Window.GetVisualDescendants().OfType<RailItem>().Where(i => ControlProbe.IsUsable(i) && !string.IsNullOrEmpty(i.Label));

    public async Task NavigateAsync(RailItem item)
    {
        string label = item.Label ?? "?";
        _ = _state.VisitedPages.Add(label);
        await ClickAsync(item);
    }

    public async Task ClickAsync(Control control)
    {
        Rect visible = ControlProbe.VisibleRect(_session.Window, control);
        Point point = new(visible.X + (visible.Width * (0.3 + (0.4 * _random.NextDouble()))), visible.Y + (visible.Height * (0.3 + (0.4 * _random.NextDouble()))));
        if (_session.Window.InputHitTest(point) is Visual hit && !ControlProbe.IsAncestorOrSelf(control, hit))
        {
            string page = _session.CurrentPage();
            string coverer = hit.GetType().Name;
            _state.Notices.Add(new Finding("covered", $"covered|{page}|{ControlProbe.Describe(control)}|{coverer}", $"{ControlProbe.Describe(control)} is visible and enabled but a click on it lands on {coverer}"));
        }

        _state.Coverage.Add($"{_session.CurrentPage()}|{control.GetType().Name}|{ControlProbe.NameOf(control)}");
        await _session.ClickAsync(point);
    }

    public async Task TypeIntoAsync(Control field, TextHint hint, bool replace)
    {
        await ClickAsync(field);
        if (replace)
        {
            await _session.KeyAsync(PhysicalKey.A, RawInputModifiers.Control);
            await _session.KeyAsync(PhysicalKey.Delete);
        }

        (TextKind kind, string text) = _text.Next(hint);
        _state.Record($"    typed {kind} {Printable(text)}");
        await _session.TypeAsync(text);
        double after = _random.NextDouble();
        if (after < 0.55)
        {
            await _session.KeyAsync(PhysicalKey.Enter);
        }
        else if (after < 0.7)
        {
            await _session.KeyAsync(PhysicalKey.Tab);
        }
    }

    public TextHint HintFor(Control field)
    {
        string name = (field is TextBox box ? box.PlaceholderText : null) + " " + ControlProbe.NameOf(field);
        if (field is NumericUpDown || NumberName().IsMatch(name))
        {
            return TextHint.Number;
        }

        return DomainName().IsMatch(name) ? TextHint.Domain : TextHint.Any;
    }

    public static string Printable(string text)
    {
        string flat = text.ReplaceLineEndings("\\n").Replace("\t", "\\t", StringComparison.Ordinal);
        return flat.Length <= 60 ? $"\"{flat}\"" : $"\"{flat[..40]}…\"({text.Length} chars)";
    }

    public List<Control> UsableControls() =>
    [
        .. ControlProbe.Displayed(_session.Window)
            .Where(c => ControlProbe.IsInteractive(c) && ControlProbe.IsUsable(c) && c is not RailItem && !IsTemplatePart(c))
            .Where(c => ControlProbe.VisibleRect(_session.Window, c) is { Width: >= 6, Height: >= 6 }),
    ];

    private static bool IsTemplatePart(Control control) =>
        control.TemplatedParent is Control parent && (ControlProbe.IsInteractive(parent) || parent is ButtonSpinner);

    private void PlanControls(List<PlannedAction> plan)
    {
        foreach (RailItem item in RailItems())
        {
            string label = item.Label!;
            int weight = _state.NavigationLocked ? 0 : _state.VisitedPages.Contains(label) ? 14 : 140;
            if (weight > 0)
            {
                plan.Add(new PlannedAction("navigate", label, weight, () => NavigateAsync(item)));
            }
        }

        foreach (Control control in UsableControls())
        {
            string name = ControlProbe.Describe(control);
            switch (control)
            {
                case ComboBox combo:
                    plan.Add(new PlannedAction("choose", name, 5, () => ChooseAsync(combo)));
                    break;
                case NumericUpDown number:
                    plan.Add(new PlannedAction("type", name, 9, () => TypeIntoAsync(number, TextHint.Number, replace: true)));
                    break;
                case TextBox box when !box.IsReadOnly:
                    plan.Add(new PlannedAction("type", name, 16, () => TypeIntoAsync(box, HintFor(box), replace: _random.Next(2) == 0)));
                    break;
                case TextBox:
                    break;
                case Slider slider:
                    plan.Add(new PlannedAction("slide", name, 4, () => SlideAsync(slider)));
                    break;
                case ToggleButton:
                    plan.Add(new PlannedAction("toggle", name, 12, () => ClickAsync(control)));
                    break;
                case Button:
                    plan.Add(new PlannedAction("click", name, IsDestructive(name) ? 5 : 10, () => ClickAsync(control)));
                    break;
                default:
                    plan.Add(new PlannedAction("select", name, 8, () => ClickAsync(control)));
                    break;
            }
        }
    }

    private void PlanWindowLevel(List<PlannedAction> plan)
    {
        Window window = _session.Window;
        foreach ((string name, PhysicalKey key, RawInputModifiers modifiers) in Keys)
        {
            bool navigates = name.StartsWith("Ctrl+", StringComparison.Ordinal) && name.Length == 6 && char.IsDigit(name[5]);
            if (navigates && _state.NavigationLocked)
            {
                continue;
            }

            plan.Add(new PlannedAction("key", name, 1, () => _session.KeyAsync(key, modifiers)));
        }

        foreach (ScrollViewer scroller in ControlProbe.Displayed(window).OfType<ScrollViewer>().Where(s => s.Extent.Height > s.Viewport.Height + 1 && s.Viewport.Height > 20))
        {
            Rect rect = ControlProbe.VisibleRect(window, scroller);
            if (rect.Width < 10 || rect.Height < 10)
            {
                continue;
            }

            plan.Add(new PlannedAction("scroll", $"{scroller.Name ?? "ScrollViewer"} at ({rect.Center.X:0},{rect.Center.Y:0})", 7, async () =>
            {
                int notches = _random.Next(-4, 5);
                await _session.WheelAsync(rect.Center, notches == 0 ? -1 : notches);
            }));
        }

        plan.Add(new PlannedAction("resize", "random size", 3, () =>
        {
            (int width, int height) = _random.Next(3) == 0 ? Sizes[_random.Next(Sizes.Length)] : (_random.Next(900, 1601), _random.Next(600, 1001));
            _state.Record($"    window {width}x{height}");
            return _session.ResizeAsync(width, height);
        }));
        plan.Add(new PlannedAction("time", "pass time", 4, () => PassTimeAsync()));
        AddContentGestures(plan);
        AddHover(plan);
    }

    private void AddContentGestures(List<PlannedAction> plan)
    {
        Window window = _session.Window;
        plan.Add(new PlannedAction("click", "random point of the page", 4, async () =>
        {
            Point point = ContentPoint(window);
            _state.Record($"    at ({point.X:0},{point.Y:0})");
            await _session.ClickAsync(point);
        }));
        plan.Add(new PlannedAction("drag", "random drag across the page", 4, async () =>
        {
            Point from = ContentPoint(window);
            Point to = ContentPoint(window);
            _state.Record($"    from ({from.X:0},{from.Y:0}) to ({to.X:0},{to.Y:0})");
            await _session.DragAsync(from, to);
        }));
        plan.Add(new PlannedAction("click", "right click on the page", 1, async () => await _session.ClickAsync(ContentPoint(window), MouseButton.Right)));
    }

    private void AddHover(List<PlannedAction> plan) =>
        plan.Add(new PlannedAction("hover", "random point of the page", 3, async () => await _session.HoverAsync(ContentPoint(_session.Window))));

    private Point ContentPoint(Window window)
    {
        double left = Math.Min(260, window.Bounds.Width / 4);
        return new Point(_random.Next((int)left, Math.Max((int)left + 1, (int)window.Bounds.Width - 8)), _random.Next(48, Math.Max(49, (int)window.Bounds.Height - 8)));
    }

    public async Task PassTimeAsync()
    {
        TimeSpan elapsed = _random.Next(4) switch
        {
            0 => TimeSpan.FromSeconds(_random.Next(1, 60)),
            1 => TimeSpan.FromMinutes(_random.Next(1, 15)),
            2 => TimeSpan.FromMinutes(_random.Next(15, 90)),
            _ => TimeSpan.FromSeconds(_random.Next(5, 20)),
        };
        _state.Record($"    {elapsed.TotalMinutes:0.#} min pass");
        await _session.PassTimeAsync(elapsed);
    }

    private void PlanDialog(List<PlannedAction> plan, DialogHost dialog)
    {
        Window window = _session.Window;
        Control[] inside = [.. ControlProbe.Displayed(window).Where(c => ControlProbe.IsInsideDialog(c) && ControlProbe.IsUsable(c) && ControlProbe.IsInteractive(c) && !IsTemplatePart(c))];
        plan.Add(new PlannedAction("dialog-escape", "Escape", 30, () => _session.KeyAsync(PhysicalKey.Escape)));
        foreach (Control control in inside)
        {
            string name = ControlProbe.Describe(control);
            _state.Coverage.Add($"dialog|{control.GetType().Name}|{ControlProbe.NameOf(control)}");
            if (control is TextBox { IsReadOnly: false } box)
            {
                plan.Add(new PlannedAction("type", name, 14, () => TypeIntoAsync(box, HintFor(box), replace: true)));
            }
            else if (control is Button)
            {
                plan.Add(new PlannedAction("dialog-button", name, 25, () => ClickAsync(control)));
            }
        }

        plan.Add(new PlannedAction("key", "Tab", 6, () => _session.KeyAsync(PhysicalKey.Tab)));
        plan.Add(new PlannedAction("key", "Enter", 6, () => _session.KeyAsync(PhysicalKey.Enter)));
        plan.Add(new PlannedAction("click", "dim background", 4, () => _session.ClickAsync(new Point(8, window.Bounds.Height - 8))));
        plan.Add(new PlannedAction("resize", "random size", 3, () => _session.ResizeAsync(_random.Next(900, 1601), _random.Next(600, 1001))));
        plan.Add(new PlannedAction("time", "pass time", 3, () => PassTimeAsync()));
    }

    private async Task ChooseAsync(ComboBox combo)
    {
        await ClickAsync(combo);
        for (int i = _random.Next(0, 4); i > 0; i--)
        {
            await _session.KeyAsync(_random.Next(2) == 0 ? PhysicalKey.ArrowDown : PhysicalKey.ArrowUp);
        }

        await _session.KeyAsync(_random.Next(3) == 0 ? PhysicalKey.Escape : PhysicalKey.Enter);
    }

    private async Task SlideAsync(Slider slider)
    {
        Rect visible = ControlProbe.VisibleRect(_session.Window, slider);
        await _session.ClickAsync(new Point(visible.X + (visible.Width * _random.NextDouble()), visible.Center.Y));
    }

    private static bool IsDestructive(string name) => DestructiveName().IsMatch(name);

    [GeneratedRegex("remove|delete|clear|reset|end session|forget", RegexOptions.IgnoreCase)]
    private static partial Regex DestructiveName();

    [GeneratedRegex("minute|hour|number|duration|limit|passes|count|budget", RegexOptions.IgnoreCase)]
    private static partial Regex NumberName();

    [GeneratedRegex("example\\.com|website|domain|site|url", RegexOptions.IgnoreCase)]
    private static partial Regex DomainName();
}
