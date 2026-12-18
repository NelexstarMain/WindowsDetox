using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Blocker.Contracts;
using Blocker.UI.Services;
using Blocker.UI.ViewModels;
using Blocker.UI.Views;
using Microsoft.Extensions.Time.Testing;

namespace Blocker.UI.Tests;

public sealed class SetupPageWindowWidthLayoutTests
{
    private const double NavigationWidth = 240;

    [Theory]
    [InlineData(900, 600)]
    [InlineData(1020, 761)]
    [InlineData(1100, 700)]
    public async Task Session_controls_stay_inside_the_page_at_the_window_width(double windowWidth, double windowHeight)
    {
        (Rect page, Dictionary<string, Rect> controls) = await HeadlessUi.RunAsync(() =>
        {
            SetupPage view = CreatePage(out _);
            HeadlessUi.Layout(view, windowWidth - NavigationWidth, windowHeight);
            Dictionary<string, Rect> found = [];
            int index = 0;
            foreach (Control control in view.GetVisualDescendants().OfType<Control>()
                         .Where(c => c.IsEffectivelyVisible && c.TemplatedParent is null && (c is NumericUpDown or ToggleSwitch || c is Button { Content: "Start session" })))
            {
                found[$"{control.GetType().Name} #{index++} {Avalonia.Automation.AutomationProperties.GetName(control)}"] = BoundsIn(view, control);
            }

            return (new Rect(view.Bounds.Size), found);
        });

        Assert.Contains(controls.Keys, k => k.StartsWith("Button", StringComparison.Ordinal));
        foreach ((string name, Rect bounds) in controls)
        {
            Assert.True(bounds.Right <= page.Right + 0.5, $"{name} {bounds} sticks out past the page {page} at window width {windowWidth}");
        }
    }

    [Theory]
    [InlineData(900, 600)]
    [InlineData(1020, 761)]
    [InlineData(1100, 700)]
    public async Task Set_name_box_does_not_overlap_the_set_chips_at_the_window_width(double windowWidth, double windowHeight)
    {
        (Rect nameBox, List<Rect> chips) = await HeadlessUi.RunAsync(() =>
        {
            SetupPage view = CreatePage(out AppSetsViewModel sets);
            HeadlessUi.Layout(view, windowWidth - NavigationWidth, windowHeight);
            sets.BeginSaveCommand.Execute(null);
            HeadlessUi.Layout(view, windowWidth - NavigationWidth, windowHeight);

            Control box = view.FindControl<TextBox>("SetNameBox")!;
            List<Rect> chipBounds = view.FindControl<Control>("SetsHost")!.GetVisualDescendants().OfType<Button>()
                .Where(b => b.IsEffectivelyVisible && (b.Content as string is "Daily setup" or "Browse" || Avalonia.Automation.AutomationProperties.GetName(b) == "Remove set"))
                .Select(b => BoundsIn(view, b)).ToList();
            return (BoundsIn(view, box), chipBounds);
        });

        Assert.NotEmpty(chips);
        foreach (Rect chip in chips)
        {
            Assert.False(nameBox.Intersects(chip), $"Set name box {nameBox} overlaps chip {chip} at window width {windowWidth}");
        }
    }

    [Theory]
    [InlineData(900, 600, false)]
    [InlineData(900, 600, true)]
    [InlineData(1020, 761, false)]
    [InlineData(1020, 761, true)]
    [InlineData(1400, 900, false)]
    [InlineData(1400, 900, true)]
    public async Task Left_card_controls_stay_inside_the_card_apart_and_the_search_box_stays_usable(double windowWidth, double windowHeight, bool naming)
    {
        (Rect card, Dictionary<string, Rect> controls, double searchWidth) = await HeadlessUi.RunAsync(() =>
        {
            SetupPage view = CreatePage(out AppSetsViewModel sets);
            HeadlessUi.Layout(view, windowWidth - NavigationWidth, windowHeight);
            if (naming)
            {
                sets.BeginSaveCommand.Execute(null);
                HeadlessUi.Layout(view, windowWidth - NavigationWidth, windowHeight);
            }

            Control host = view.FindControl<Control>("PickerHost")!;
            Control cardControl = host.FindAncestorOfType<Border>()!;
            return (BoundsIn(view, cardControl), InteractiveControls(view, host), view.FindControl<TextBox>("AppSearchBox")!.Bounds.Width);
        });

        Assert.NotEmpty(controls);
        AssertInsideCard(card, controls, windowWidth);
        AssertNoneIntersect(controls, windowWidth);
        Assert.True(searchWidth >= 200, $"Search apps box is only {searchWidth} px wide at window width {windowWidth} (naming {naming})");
    }

    [Theory]
    [InlineData(900, 600)]
    [InlineData(1020, 761)]
    [InlineData(1400, 900)]
    public async Task Right_card_controls_stay_inside_the_card_and_the_page(double windowWidth, double windowHeight)
    {
        (Rect page, Rect card, Dictionary<string, Rect> controls) = await HeadlessUi.RunAsync(() =>
        {
            SetupPage view = CreatePage(out _);
            HeadlessUi.Layout(view, windowWidth - NavigationWidth, windowHeight);
            Border cardControl = view.GetVisualDescendants().OfType<Border>().Single(b => Grid.GetColumn(b) == 2 && b.Parent is Grid);
            return (new Rect(view.Bounds.Size), BoundsIn(view, cardControl), InteractiveControls(view, cardControl));
        });

        Assert.NotEmpty(controls);
        AssertInsideCard(card, controls, windowWidth);
        foreach ((string name, Rect bounds) in controls)
        {
            Assert.True(bounds.Right <= page.Right + 0.5, $"{name} {bounds} sticks out past the page {page} at window width {windowWidth}");
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Layout_settles_and_keeps_both_cards_usable_at_every_window_width(bool naming)
    {
        List<string> failures = await HeadlessUi.RunAsync(() =>
        {
            SetupPage view = CreatePage(out AppSetsViewModel sets);
            HeadlessUi.Layout(view, 900 - NavigationWidth, 700);
            Window window = (Window)TopLevel.GetTopLevel(view)!;
            if (naming)
            {
                sets.BeginSaveCommand.Execute(null);
            }

            Control leftHost = view.FindControl<Control>("PickerHost")!;
            Control leftCard = leftHost.FindAncestorOfType<Border>()!;
            Border rightCard = view.GetVisualDescendants().OfType<Border>().Single(b => Grid.GetColumn(b) == 2 && b.Parent is Grid);
            TextBox search = view.FindControl<TextBox>("AppSearchBox")!;
            List<string> found = [];
            for (int width = 900; width <= 1400; width++)
            {
                window.Width = width - NavigationWidth;
                window.Height = 700;
                Settle(view);
                Dictionary<Control, Rect> first = AllBounds(view);
                Settle(view);
                foreach ((Control control, Rect bounds) in AllBounds(view))
                {
                    if (!first.TryGetValue(control, out Rect before) || !before.Equals(bounds))
                    {
                        found.Add($"width {width}: {control.GetType().Name} bounds changed on the second layout pass ({(first.ContainsKey(control) ? before.ToString() : "absent")} -> {bounds}), layout did not settle");
                        break;
                    }
                }

                Rect page = new(view.Bounds.Size);
                Rect searchBounds = BoundsIn(view, search);
                if (search.Bounds.Width < 200)
                {
                    found.Add($"width {width}: Search apps box is only {search.Bounds.Width} px wide");
                }

                Button selectAll = view.GetVisualDescendants().OfType<Button>().First(b => b.GetVisualDescendants().OfType<TextBlock>().Any(t => t.Text == "Select all shown"));
                Rect selectAllBounds = BoundsIn(view, selectAll);
                if (selectAll.IsEffectivelyVisible && selectAllBounds.Intersects(searchBounds))
                {
                    found.Add($"width {width}: Select all shown {selectAllBounds} intersects the search box {searchBounds}");
                }

                foreach ((string cardName, Control card) in new[] { ("left card", leftCard), ("right card", (Control)rightCard) })
                {
                    Rect cardBounds = BoundsIn(view, card);
                    foreach ((string name, Rect bounds) in InteractiveControls(view, card))
                    {
                        bool insideCard = bounds.Left >= cardBounds.Left - 0.5 && bounds.Right <= cardBounds.Right + 0.5;
                        bool insidePage = bounds.Right <= page.Right + 0.5;
                        if (!insideCard || !insidePage)
                        {
                            found.Add($"width {width}: {cardName} {name} {bounds} sticks out of the card {cardBounds} or page {page}");
                        }
                    }
                }
            }

            return found;
        });

        Assert.True(failures.Count == 0, $"{failures.Count} problems (naming {naming}); widths affected: {string.Join(",", failures.Select(f => f.Split(':')[0]).Distinct())}{Environment.NewLine}{string.Join(Environment.NewLine, failures.Take(20))}");
    }

    private static void Settle(SetupPage view)
    {
        Dispatcher.UIThread.RunJobs();
        view.UpdateLayout();
    }

    private static Dictionary<Control, Rect> AllBounds(SetupPage view) =>
        view.GetVisualDescendants().OfType<Control>().ToDictionary(c => c, c => BoundsIn(view, c));

    private static Dictionary<string, Rect> InteractiveControls(SetupPage view, Control scope)
    {
        Dictionary<string, Rect> found = [];
        int index = 0;
        foreach (Control control in scope.GetVisualDescendants().OfType<Control>()
                     .Where(c => c.IsEffectivelyVisible && c.TemplatedParent is null && c is Button or TextBox or NumericUpDown or ToggleSwitch))
        {
            string label = control is Button { Content: string text } ? text : Avalonia.Automation.AutomationProperties.GetName(control) ?? "";
            found[$"{control.GetType().Name} #{index++} '{label}'"] = BoundsIn(view, control);
        }

        return found;
    }

    private static void AssertInsideCard(Rect card, Dictionary<string, Rect> controls, double windowWidth)
    {
        foreach ((string name, Rect bounds) in controls)
        {
            Assert.True(bounds.Left >= card.Left - 0.5 && bounds.Right <= card.Right + 0.5, $"{name} {bounds} sticks out of its card {card} at window width {windowWidth}");
        }
    }

    private static void AssertNoneIntersect(Dictionary<string, Rect> controls, double windowWidth)
    {
        List<KeyValuePair<string, Rect>> list = [.. controls];
        for (int i = 0; i < list.Count; i++)
        {
            for (int j = i + 1; j < list.Count; j++)
            {
                Assert.False(list[i].Value.Intersects(list[j].Value), $"{list[i].Key} {list[i].Value} overlaps {list[j].Key} {list[j].Value} at window width {windowWidth}");
            }
        }
    }

    private static SetupPage CreatePage(out AppSetsViewModel sets)
    {
        FakeServiceConnection connection = new();
        FakeSnackbarService snackbar = new();
        connection.On<ScanAppsResponse>(IpcMethods.AllowlistScanApps, () => new ScanAppsResponse([]));
        connection.On<AllowlistDto>(IpcMethods.AllowlistGet, () => new AllowlistDto([], []));
        connection.On<AppSetsDto>(IpcMethods.AppSetsGet, () => new AppSetsDto([new("Daily setup", [], ["github.com"]), new("Browse", [], ["example.com"])]));
        AllowlistViewModel allowlist = new(connection, snackbar);
        SetupViewModel setup = new(connection, allowlist, new FakeDialogService(), new FakeAppDialogs(), snackbar, new Navigator(), new FakeTicker(), new FakeTimeProvider());
        sets = new AppSetsViewModel(connection, snackbar, new FakeDialogService(), allowlist);
        return new SetupPage(setup, allowlist, sets);
    }

    private static Rect BoundsIn(Visual root, Control control) =>
        new(control.TranslatePoint(default, root) ?? default, control.Bounds.Size);
}
