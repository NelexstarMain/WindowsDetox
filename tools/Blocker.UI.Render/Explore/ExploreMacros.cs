using System.Text.RegularExpressions;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;
using Blocker.UI.Views;

namespace Blocker.UI.Render.Explore;

/// <summary>Longer stretches of "work" a person does in one sitting, put together from the same input the single steps use.</summary>
internal sealed partial class ExploreMacros
{
    private readonly ExplorePlanner _planner;
    private readonly ExploreSession _session;
    private readonly Random _random;
    private readonly ExploreText _text;
    private readonly ExploreState _state;

    public ExploreMacros(ExplorePlanner planner, ExploreSession session, Random random, ExploreText text, ExploreState state)
    {
        _planner = planner;
        _session = session;
        _random = random;
        _text = text;
        _state = state;
    }

    public void Plan(List<PlannedAction> plan)
    {
        plan.Add(new PlannedAction("macro", "add websites one after another", 2, AddWebsitesAsync));
        plan.Add(new PlannedAction("macro", "run a session and use the app during it", 2, SessionDayAsync));
        plan.Add(new PlannedAction("macro", "fill the form on this page", 3, FillFormAsync));
        plan.Add(new PlannedAction("macro", "work on one page without leaving it", 4, PageBurstAsync));
        plan.Add(new PlannedAction("macro", "visit every page", 1, TourAsync));
        plan.Add(new PlannedAction("macro", "visit every page at the smallest and a large window", 6, SizesTourAsync));
        plan.Add(new PlannedAction("macro", "add and remove app and site rules", 2, RulesChurnAsync));
    }

    private async Task AddWebsitesAsync()
    {
        string page = _random.Next(2) == 0 ? "Session setup" : "App limits";
        if (!await GoToAsync(page))
        {
            return;
        }

        int count = _random.Next(3) == 0 ? 20 : _random.Next(5, 21);
        _state.Record($"    adding {count} websites on '{page}'");
        for (int i = 0; i < count; i++)
        {
            TextBox? field = FindWebsiteField();
            if (field is null)
            {
                _state.Record("    no website field on screen, macro stops");
                return;
            }

            field.BringIntoView();
            await _session.PumpAsync();
            await _planner.ClickAsync(field);
            await _session.KeyAsync(PhysicalKey.A, RawInputModifiers.Control);
            (TextKind kind, string text) = _text.Next(TextHint.Domain);
            _state.Record($"    [{i + 1}/{count}] typed {kind} {ExplorePlanner.Printable(text)}");
            await _session.TypeAsync(text);
            if (_random.Next(10) < 7)
            {
                await _session.KeyAsync(PhysicalKey.Enter);
            }
            else if (FindAddButton(field) is { } add)
            {
                await _planner.ClickAsync(add);
            }
        }
    }

    private async Task SessionDayAsync()
    {
        if (!await GoToAsync("Session"))
        {
            return;
        }

        Button? start = ControlProbe.Displayed(_session.Window).OfType<Button>().FirstOrDefault(b => ControlProbe.IsUsable(b) && ControlProbe.NameOf(b) == "Start session");
        if (start is not null)
        {
            await _planner.ClickAsync(start);
            await _session.SettleAsync();
        }
        else
        {
            await _session.KeyAsync(PhysicalKey.Enter, RawInputModifiers.Control);
        }

        bool previous = _state.InMacro;
        _state.InMacro = true;
        try
        {
            for (int i = _random.Next(6, 14); i > 0; i--)
            {
                await _planner.PassTimeAsync();
                await RunOneAsync();
            }
        }
        finally
        {
            _state.InMacro = previous;
        }
    }

    private async Task FillFormAsync()
    {
        TextBox[] fields = [.. _planner.UsableControls().OfType<TextBox>().Where(t => !t.IsReadOnly && t.TemplatedParent is null)];
        if (fields.Length == 0)
        {
            _state.Record("    no text field on this page");
            return;
        }

        TextBox[] chosen = [.. fields.OrderBy(_ => _random.Next()).Take(_random.Next(1, 4))];
        foreach (TextBox field in chosen)
        {
            await _planner.ClickAsync(field);
            await _session.KeyAsync(PhysicalKey.A, RawInputModifiers.Control);
            (TextKind kind, string text) = _text.Next(_planner.HintFor(field));
            _state.Record($"    typed {kind} {ExplorePlanner.Printable(text)} into {ControlProbe.Describe(field)}");
            await _session.TypeAsync(text);
        }

        Button? submit = FindSubmitButton(chosen[^1]);
        if (submit is not null && _random.Next(4) != 0)
        {
            await _planner.ClickAsync(submit);
        }
        else
        {
            await _session.KeyAsync(PhysicalKey.Enter);
        }
    }

    private async Task PageBurstAsync()
    {
        RailItem[] pages = [.. _planner.RailItems()];
        if (pages.Length == 0)
        {
            return;
        }

        RailItem page = pages[_random.Next(pages.Length)];
        await _planner.NavigateAsync(page);
        await _session.SettleAsync();
        _state.Record($"    working only on '{page.Label}'");
        await StayAsync(_random.Next(8, 20));
    }

    private async Task TourAsync()
    {
        foreach (RailItem page in _planner.RailItems().OrderBy(_ => _random.Next()).ToArray())
        {
            RailItem? current = _planner.RailItems().FirstOrDefault(i => i.Label == page.Label);
            if (current is null)
            {
                continue;
            }

            _state.Record($"    visit '{current.Label}'");
            await _planner.NavigateAsync(current);
            await _session.SettleAsync();
        }
    }

    private async Task SizesTourAsync()
    {
        string[] labels = [.. _planner.RailItems().Select(i => i.Label!)];
        foreach ((int width, int height) in new[] { (900, 600), (1600, 1000) })
        {
            await _session.ResizeAsync(width, height);
            foreach (string label in labels)
            {
                if (_planner.RailItems().FirstOrDefault(i => i.Label == label) is not { } item)
                {
                    continue;
                }

                await _planner.NavigateAsync(item);
                if (_state.Capture is { } capture)
                {
                    await _session.WaitAsync(450);
                    await capture($"size{width}x{height}-{label}");
                }
                else
                {
                    await _session.SettleAsync();
                }
            }
        }

        await _session.ResizeAsync(1100, 700);
    }

    private async Task RulesChurnAsync()
    {
        if (!await GoToAsync("App limits"))
        {
            return;
        }

        _state.Record("    adding and removing rules on 'App limits'");
        await StayAsync(_random.Next(12, 26));
    }

    private async Task StayAsync(int steps)
    {
        bool locked = _state.NavigationLocked;
        bool inMacro = _state.InMacro;
        _state.NavigationLocked = true;
        _state.InMacro = true;
        try
        {
            for (int i = 0; i < steps; i++)
            {
                await RunOneAsync();
            }
        }
        finally
        {
            _state.NavigationLocked = locked;
            _state.InMacro = inMacro;
        }
    }

    private async Task RunOneAsync()
    {
        PlannedAction step = _planner.Choose();
        _state.Record($"    . {step.Text}");
        await step.Run();
        await _session.PumpAsync();
        if (_session.OpenDialog() is not null)
        {
            await _session.SettleAsync();
        }
    }

    private async Task<bool> GoToAsync(string label)
    {
        RailItem? item = _planner.RailItems().FirstOrDefault(i => i.Label == label);
        if (item is null)
        {
            _state.Record($"    page '{label}' is not in the rail");
            return false;
        }

        await _planner.NavigateAsync(item);
        await _session.SettleAsync();
        return true;
    }

    private TextBox? FindWebsiteField() =>
        _planner.UsableControls().OfType<TextBox>().FirstOrDefault(t => t.PlaceholderText is { } p && (p.Contains("example.com", StringComparison.OrdinalIgnoreCase) || p.Contains("website", StringComparison.OrdinalIgnoreCase)));

    private static Button? FindAddButton(Control field) =>
        field.GetVisualAncestors().OfType<Control>().Take(4).Select(a => a.GetVisualDescendants().OfType<Button>().FirstOrDefault(b => ControlProbe.IsUsable(b) && AddName().IsMatch(ControlProbe.NameOf(b)))).FirstOrDefault(b => b is not null);

    private static Button? FindSubmitButton(Control field) =>
        field.GetVisualAncestors().OfType<Control>().Take(4).Select(a => a.GetVisualDescendants().OfType<Button>().FirstOrDefault(b => ControlProbe.IsUsable(b) && SubmitName().IsMatch(ControlProbe.NameOf(b)))).FirstOrDefault(b => b is not null);

    [GeneratedRegex("^(add|\\+)", RegexOptions.IgnoreCase)]
    private static partial Regex AddName();

    [GeneratedRegex("add|save|create|submit|apply|new|set|plan|log|ok", RegexOptions.IgnoreCase)]
    private static partial Regex SubmitName();
}
