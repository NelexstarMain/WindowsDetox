using System.Collections;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Blocker.UI.Controls;
using Blocker.UI.Controls.Rendering;
using Blocker.UI.Sdk;
using Fluent = Wpf.Ui.Controls;

namespace Blocker.UI.Render;

/// <summary>One image with every shared component: tokens, text styles, buttons in each state, inputs, selection, navigation, feedback, surfaces and plugin nodes.</summary>
internal sealed class ComponentSheet
{
    public const string Target = "gallery:components";

    private const double ColumnWidth = 578;
    private static readonly string[] States = ["Normal", "MouseOver", "Pressed", "Disabled", "Focused"];
    private static readonly string[] TextKeys = ["Display", "Title", "CardTitle", "Body", "Subtitle", "Caption", "Clock", "Mono", "MonoSmall", "Code", "MonoLarge", "TaskLabel"];

    private readonly List<(FrameworkElement Sample, TextBlock Caption)> _samples = [];
    private readonly List<(Control Control, string State)> _forced = [];

    public ComponentSheet(int width, int height)
    {
        UIElement[][] columns =
        [
            [CanvasAndGlass(), Shapes(), Tones(), WavyProgressSection(), Colours(), Spacing(), TypeRamp(), Surfaces()],
            [Buttons(), Inputs(), Selection(), PluginSettingsSection()],
            [Navigation(), Feedback(), PluginNodes()],
        ];
        Grid page = new() { Margin = new Thickness(40) };
        for (int index = 0; index < columns.Length; index++)
        {
            if (index > 0)
            {
                page.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(32) });
            }

            page.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            StackPanel column = new() { Width = ColumnWidth };
            foreach (UIElement section in columns[index])
            {
                column.Children.Add(section);
            }

            Grid.SetColumn(column, page.ColumnDefinitions.Count - 1);
            page.Children.Add(column);
        }

        Window = new Window
        {
            Width = width,
            Height = height,
            WindowStartupLocation = WindowStartupLocation.Manual,
            Left = 0,
            Top = 0,
            ShowInTaskbar = false,
            WindowStyle = WindowStyle.None,
            Background = Brush("Blocker.Canvas.Blobs"),
            Content = page,
        };
    }

    public Window Window { get; }

    /// <summary>Forces the visual states and writes the measured sizes under the samples; call once the window is laid out.</summary>
    public void Finish()
    {
        foreach ((Control control, string state) in _forced)
        {
            _ = VisualStateManager.GoToState(control, state, false);
        }

        Window.UpdateLayout();
        foreach ((FrameworkElement sample, TextBlock caption) in _samples)
        {
            caption.Text = FormattableString.Invariant($"{Round(sample.ActualWidth)}x{Round(sample.ActualHeight)}");
        }
    }

    private static double Round(double value) => Math.Round(value * 2) / 2;

    private static T Res<T>(string key) => (T)Application.Current.FindResource(key);

    private static Brush Brush(string key) => Res<Brush>(key);

    private static IEnumerable<object> KeysOf(ResourceDictionary dictionary) =>
        dictionary.Keys.Cast<object>().Concat(dictionary.MergedDictionaries.SelectMany(KeysOf));

    private static string[] Keys(Func<string, bool> filter) =>
        [.. KeysOf(Application.Current.Resources).OfType<string>().Where(filter).Distinct().Order(StringComparer.Ordinal)];

    private static TextBlock Label(string text, string style = "Blocker.Text.Caption", string brush = "Blocker.Text.Muted")
    {
        TextBlock block = new() { Text = text, Style = Res<Style>(style), Foreground = Brush(brush), TextWrapping = TextWrapping.NoWrap };
        return block;
    }

    private static UIElement Section(string title, params UIElement[] body)
    {
        StackPanel panel = new() { Margin = new Thickness(0, 0, 0, 32) };
        panel.Children.Add(new TextBlock { Text = title, Style = Res<Style>("Blocker.Text.CardTitle"), Margin = new Thickness(0, 0, 0, 12) });
        foreach (UIElement element in body)
        {
            panel.Children.Add(element);
        }

        return panel;
    }

    private static WrapPanel Wrap(params UIElement[] items)
    {
        WrapPanel panel = new() { Margin = new Thickness(0, 0, 0, 4) };
        foreach (UIElement item in items)
        {
            panel.Children.Add(item);
        }

        return panel;
    }

    private StackPanel Sample(FrameworkElement element, string? label = null, FrameworkElement? measured = null)
    {
        element.HorizontalAlignment = HorizontalAlignment.Left;
        TextBlock caption = Label("0x0");
        caption.Margin = new Thickness(0, 4, 0, 0);
        _samples.Add((measured ?? element, caption));
        StackPanel cell = new() { Margin = new Thickness(0, 0, 20, 12) };
        if (label is not null)
        {
            TextBlock name = Label(label);
            name.Margin = new Thickness(0, 0, 0, 4);
            cell.Children.Add(name);
        }

        cell.Children.Add(element);
        cell.Children.Add(caption);
        return cell;
    }

    private static readonly (string Name, string Fill, string On, ExpressiveShape Badge, ExpressiveShape Hero)[] ToneSet =
    [
        ("Olive", "Blocker.Primary.Container", "Blocker.On.Primary.Container", ExpressiveShape.Cookie9, ExpressiveShape.Pill),
        ("Steel", "Blocker.Secondary.Container", "Blocker.On.Secondary.Container", ExpressiveShape.Flower, ExpressiveShape.Arch),
        ("Lavender", "Blocker.Tertiary.Container", "Blocker.On.Tertiary.Container", ExpressiveShape.SoftBurst, ExpressiveShape.Squircle),
        ("Neutral", "Blocker.Neutral.Container", "Blocker.On.Neutral.Container", ExpressiveShape.Cookie4, ExpressiveShape.Pill),
    ];

    private UIElement CanvasAndGlass()
    {
        StackPanel panelBody = new();
        panelBody.Children.Add(new TextBlock { Text = "Glass panel", Style = Res<Style>("Blocker.Text.CardTitle") });
        panelBody.Children.Add(new TextBlock { Text = "Fill 5 %, edge lit from above", Style = Res<Style>("Blocker.Text.Subtitle") });
        Border panel = new() { Style = Res<Style>("Blocker.Panel"), Width = 260, Height = 120, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(24), Child = panelBody };
        StackPanel widgetBody = new();
        widgetBody.Children.Add(new TextBlock { Text = "Widget", Style = Res<Style>("Blocker.Text.CardTitle") });
        widgetBody.Children.Add(new ShapeBadge { Shape = ExpressiveShape.Pill, Fill = Brush("Blocker.Primary.Container"), Foreground = Brush("Blocker.On.Primary.Container"), Height = 56, Margin = new Thickness(0, 12, 0, 0), Content = new TextBlock { Text = "4h 20m", Style = Res<Style>("Blocker.Text.Hero"), Foreground = Brush("Blocker.On.Primary.Container") } });
        Border widget = new() { Style = Res<Style>("Blocker.Widget"), Width = 220, Height = 150, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(24), Child = widgetBody };
        Grid stage = new() { Width = 560, Height = 300 };
        stage.Children.Add(panel);
        stage.Children.Add(widget);
        Border canvas = new() { Width = 560, Height = 300, Background = Brush("Blocker.Canvas.Blobs"), CornerRadius = Res<CornerRadius>("Blocker.Radius.Panel"), Child = stage };
        return Section("Canvas & glass", Sample(canvas, "Canvas.Blobs + Blocker.Panel + Blocker.Widget (Glass.Shadow)"));
    }

    private UIElement Shapes()
    {
        List<UIElement> sections = [];
        foreach ((string name, string fill, string on, _, _) in ToneSet)
        {
            List<UIElement> cells = [];
            foreach (ExpressiveShape shape in Enum.GetValues<ExpressiveShape>())
            {
                ShapeBadge badge = new() { Shape = shape, Fill = Brush(fill), Width = 64, Height = 64, Content = new TextBlock { Text = "42", Style = Res<Style>("Blocker.Text.CardTitle"), Foreground = Brush(on) } };
                StackPanel cell = new() { Width = 76, Margin = new Thickness(0, 0, 0, 8) };
                cell.Children.Add(badge);
                TextBlock caption = Label(shape.ToString());
                caption.Margin = new Thickness(0, 4, 0, 0);
                cell.Children.Add(caption);
                cells.Add(cell);
            }

            sections.Add(Label(name, brush: "Blocker.Text.Secondary"));
            sections.Add(Wrap([.. cells]));
        }

        return Section("Shapes (64 px, four tone containers)", [.. sections]);
    }

    private UIElement Tones()
    {
        List<UIElement> cells = [];
        foreach ((string name, string fill, string on, ExpressiveShape badgeShape, ExpressiveShape heroShape) in ToneSet)
        {
            StackPanel row = new() { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 24, 12) };
            row.Children.Add(new ShapeBadge { Shape = badgeShape, Fill = Brush(fill), Width = 32, Height = 32, Margin = new Thickness(0, 0, 12, 0), Content = new Fluent.SymbolIcon(Fluent.SymbolRegular.Clock24) { Foreground = Brush(on) } });
            row.Children.Add(new ShapeBadge { Shape = heroShape, Fill = Brush(fill), Height = 56, MinWidth = 96, Padding = new Thickness(20, 0, 20, 0), Content = new TextBlock { Text = "42", Style = Res<Style>("Blocker.Text.Hero"), Foreground = Brush(on) } });
            cells.Add(Sample(row, name));
        }

        return Section("Tones (badge + hero shape)", Wrap([.. cells]));
    }

    private UIElement WavyProgressSection()
    {
        List<UIElement> rows = [];
        foreach ((string label, double value, bool indeterminate) in new[] { ("0 %", 0.0, false), ("35 %", 35.0, false), ("100 %", 100.0, false), ("Indeterminate", 0.0, true) })
        {
            WavyProgress bar = new() { Width = 360, Value = value, IsIndeterminate = indeterminate };
            rows.Add(Sample(bar, label));
        }

        return Section("Wavy progress", [.. rows]);
    }

    private UIElement Colours()
    {
        List<UIElement> cells = [];
        foreach (string key in Keys(k => k.StartsWith("Blocker.", StringComparison.Ordinal) && k.EndsWith(".Color", StringComparison.Ordinal)))
        {
            Color color = Res<Color>(key);
            Border swatch = new() { Width = 48, Height = 32, CornerRadius = new CornerRadius(6), Background = new SolidColorBrush(color), BorderBrush = Brush("Blocker.Border.Strong"), BorderThickness = new Thickness(1) };
            StackPanel text = new() { VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(10, 0, 0, 0) };
            text.Children.Add(Label(key["Blocker.".Length..^".Color".Length], "Blocker.Text.Caption", "Blocker.Text.Secondary"));
            text.Children.Add(Label(color.ToString(CultureInfo.InvariantCulture)));
            StackPanel swatchCell = Sample(swatch);
            swatchCell.Margin = new Thickness(0);
            StackPanel row = new() { Orientation = Orientation.Horizontal, Width = 188, Margin = new Thickness(0, 0, 0, 10) };
            row.Children.Add(swatchCell);
            row.Children.Add(text);
            cells.Add(row);
        }

        return Section("Colour", Wrap([.. cells]));
    }

    private UIElement TypeRamp()
    {
        StackPanel panel = new();
        foreach (string name in TextKeys)
        {
            string key = "Blocker.Text." + name;
            if (Application.Current.TryFindResource(key) is not Style style)
            {
                continue;
            }

            TextBlock sample = new() { Text = name is "Clock" or "MonoLarge" or "Code" ? "01:12:00" : "Focus on one thing at a time", Style = style };
            string weight = style.Setters.OfType<Setter>().FirstOrDefault(s => s.Property == TextBlock.FontWeightProperty)?.Value?.ToString() ?? "Normal";
            StackPanel cell = Sample(sample, FormattableString.Invariant($"{name}   {sample.FontSize}px   {weight}"));
            panel.Children.Add(cell);
        }

        return Section("Type ramp", panel);
    }

    private UIElement Spacing()
    {
        WrapPanel panel = new();
        foreach (double size in new double[] { 4, 8, 12, 16, 20, 24, 32, 48 })
        {
            Border bar = new() { Width = size, Height = 12, Background = Brush("Blocker.Text.Secondary"), CornerRadius = new CornerRadius(2) };
            panel.Children.Add(Sample(bar, FormattableString.Invariant($"{size} px")));
        }

        return Section("Spacing", panel);
    }

    private UIElement Buttons()
    {
        Grid grid = new();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(98) });
        foreach (string state in States)
        {
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(96) });
        }

        int row = 0;
        void AddRow(string title, Func<Button> create)
        {
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            TextBlock name = Label(title, brush: "Blocker.Text.Secondary");
            name.VerticalAlignment = VerticalAlignment.Top;
            name.Margin = new Thickness(0, 10, 0, 0);
            Grid.SetRow(name, row);
            grid.Children.Add(name);
            for (int column = 0; column < States.Length; column++)
            {
                Button button = create();
                FrameworkElement host = button;
                if (States[column] == "Disabled")
                {
                    button.IsEnabled = false;
                }
                else if (States[column] == "Focused")
                {
                    host = WithFocusVisual(button);
                }
                else if (States[column] != "Normal")
                {
                    _forced.Add((button, States[column]));
                }

                StackPanel cell = Sample(host, measured: button);
                cell.Margin = new Thickness(0, 0, 4, 12);

                Grid.SetRow(cell, row);
                Grid.SetColumn(cell, column + 1);
                grid.Children.Add(cell);
            }

            row++;
        }

        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        for (int column = 0; column < States.Length; column++)
        {
            TextBlock header = Label(States[column]);
            header.Margin = new Thickness(0, 0, 0, 4);
            Grid.SetColumn(header, column + 1);
            grid.Children.Add(header);
        }

        row = 1;
        foreach (string key in new[] { "Blocker.Button.Filled", "Blocker.Button.Tonal", "Blocker.Button.Text", "Blocker.Button.Outlined", "Blocker.Button.Large", "Blocker.Button.SecondaryCompact", "Blocker.Dialog.Button", "Blocker.Dialog.CancelButton", "Blocker.Dialog.PrimaryButton" })
        {
            Style style = Res<Style>(key);
            AddRow(key["Blocker.".Length..], () => new Button { Style = style, Content = "Save" });
        }

        foreach (string key in new[] { "Blocker.Button.Icon", "Blocker.Button.IconSmall" })
        {
            Style style = Res<Style>(key);
            AddRow(key["Blocker.".Length..], () => new Button { Style = style, Content = new Fluent.SymbolIcon(Fluent.SymbolRegular.Settings24) });
        }

        Style close = Res<Style>("Blocker.Snackbar.CloseButton");
        AddRow("Snackbar.CloseButton", () => new Button { Style = close, Content = new Fluent.SymbolIcon(Fluent.SymbolRegular.Dismiss24) });

        string[] aliases = ["Base", "Primary", "PrimaryPill", "Secondary", "SecondaryPill", "Warning", "WarningPill", "Subtle", "GhostPill", "SubtleCompact"];
        UIElement[] aliasCells = [.. aliases.Select(alias => (UIElement)Sample(new Button { Style = Res<Style>("Blocker.Button." + alias), Content = "Save" }, alias))];
        StackPanel buttons = new();
        buttons.Children.Add(grid);
        TextBlock aliasTitle = Label("Aliases of the variants above", brush: "Blocker.Text.Secondary");
        aliasTitle.Margin = new Thickness(0, 4, 0, 8);
        buttons.Children.Add(aliasTitle);
        buttons.Children.Add(Wrap(aliasCells));
        return Section("Buttons", buttons);
    }

    // The focus ring is an adorner at run time; here the style's own template is drawn over the button.
    private static FrameworkElement WithFocusVisual(Button button)
    {
        Grid host = new() { HorizontalAlignment = HorizontalAlignment.Left };
        host.Children.Add(button);
        for (Style? style = button.FocusVisualStyle; style is not null; style = style.BasedOn)
        {
            if (style.Setters.OfType<Setter>().FirstOrDefault(s => s.Property == Control.TemplateProperty)?.Value is ControlTemplate template)
            {
                host.Children.Add(new Control { Template = template, IsHitTestVisible = false });
                break;
            }
        }

        return host;
    }

    private UIElement Inputs()
    {
        Fluent.TextBox empty = new() { PlaceholderText = "Search apps", Width = 240 };
        Fluent.TextBox filled = new() { Text = "Reading list", Width = 240 };
        Fluent.TextBox disabled = new() { Text = "Disabled", Width = 240, IsEnabled = false };
        TextBox title = new() { Text = "Untitled task", Width = 240, Style = Res<Style>("Blocker.TextBox.Title") };
        TextBox plain = new() { Text = "Plain TextBox", Width = 240 };
        Fluent.NumberBox number = new() { ClearButtonEnabled = false, Width = 128, Minimum = 0, Maximum = 24, SmallChange = 1, MaxDecimalPlaces = 0, Value = 8 };
        ComboBox combo = new() { Width = 200, ItemsSource = new[] { "Every day", "Weekdays", "Weekends" }, SelectedIndex = 1 };
        return Section(
            "Inputs",
            Wrap(Sample(empty, "ui:TextBox empty"), Sample(filled, "ui:TextBox filled"), Sample(disabled, "ui:TextBox disabled")),
            Wrap(Sample(title, "Blocker.TextBox.Title"), Sample(plain, "TextBox"), Sample(number, "ui:NumberBox"), Sample(combo, "ComboBox")));
    }

    private UIElement Selection()
    {
        Fluent.ToggleSwitch off = new() { Content = "All websites" };
        Fluent.ToggleSwitch on = new() { Content = "All websites", IsChecked = true };
        Fluent.ToggleSwitch disabled = new() { Content = "Locked", IsChecked = true, IsEnabled = false };
        Style checkStyle = Res<Style>("Blocker.Check.Task");
        Style taskLabel = Res<Style>("Blocker.Text.TaskLabel");
        CheckBox open = new() { Style = checkStyle, Width = 200, Content = new TextBlock { Text = "Plan the week", Style = taskLabel } };
        CheckBox done = new() { Style = checkStyle, Width = 200, IsChecked = true, Content = new TextBlock { Text = "Inbox zero", Style = taskLabel } };
        StackPanel chips = new() { Orientation = Orientation.Horizontal };
        foreach ((string text, bool selected) in new[] { ("25 min", false), ("45 min", true), ("90 min", false) })
        {
            chips.Children.Add(new RadioButton { Style = Res<Style>("Blocker.Chip"), GroupName = "sheet-chips", Content = text, IsChecked = selected, Margin = new Thickness(0, 0, 8, 0) });
        }

        ListBox segmented = new() { Style = Res<Style>("App.SegmentedList"), SelectedIndex = 0 };
        foreach (string text in new[] { "Apps", "Websites", "Sets" })
        {
            _ = segmented.Items.Add(new ListBoxItem { Content = text });
        }

        ListBox pills = new() { Style = Res<Style>("App.PillList"), SelectedIndex = 1 };
        foreach (string text in new[] { "15 min", "25 min", "45 min", "60 min" })
        {
            _ = pills.Items.Add(new ListBoxItem { Content = text });
        }

        Border chip = new() { Style = Res<Style>("App.Chip"), Child = new TextBlock { Text = "Built in", Style = Res<Style>("App.ChipText") } };
        StackPanel chipButtons = new() { Orientation = Orientation.Horizontal };
        chipButtons.Children.Add(new Button { Style = Res<Style>("App.ChipButton"), Content = "Deep work" });
        chipButtons.Children.Add(new Button { Style = Res<Style>("App.ChipButton"), Content = "x", Margin = new Thickness(6, 0, 0, 0) });
        Border chipWithButtons = new() { Style = Res<Style>("App.Chip"), Child = chipButtons };
        return Section(
            "Selection",
            Wrap(Sample(off, "ToggleSwitch off"), Sample(on, "ToggleSwitch on"), Sample(disabled, "ToggleSwitch disabled")),
            Wrap(Sample(open, "Check.Task"), Sample(done, "Check.Task checked")),
            Wrap(Sample(chips, "Blocker.Chip (radio)"), Sample(segmented, "App.SegmentedList")),
            Wrap(Sample(pills, "App.PillList"), Sample(chip, "App.Chip"), Sample(chipWithButtons, "App.Chip + ChipButton")));
    }

    private UIElement Navigation()
    {
        Fluent.NavigationView nav = new() { PaneDisplayMode = Fluent.NavigationViewPaneDisplayMode.Left, OpenPaneLength = 240, ItemTemplate = Res<ControlTemplate>("Blocker.NavItem.Template"), IsBackButtonVisible = Fluent.NavigationViewBackButtonVisible.Collapsed, IsPaneToggleVisible = false, Background = Brushes.Transparent, Width = 240, Height = 190, Transition = Wpf.Ui.Animations.Transition.None };
        Style item = Res<Style>("Blocker.NavItem");
        Fluent.NavigationViewItem selected = new() { Style = item, Content = "Session" };
        Fluent.NavigationViewItem hover = new() { Style = item, Content = "Session setup (hover)" };
        _forced.Add((hover, "MouseOver"));
        foreach (Fluent.NavigationViewItem entry in new[] { selected, hover, new() { Style = item, Content = "App limits" }, new() { Style = item, Content = "Settings" } })
        {
            _ = nav.MenuItems.Add(entry);
        }

        selected.IsActive = true;
        Border column = new() { Background = Brush("Blocker.Bg.Base"), Child = nav, Width = 240, Height = 190 };
        return Section("Navigation", Sample(column, "Blocker.NavItem in NavigationView on Bg.Base: selected, hover, normal, normal"));
    }

    private UIElement Feedback()
    {
        Border badge = new() { Child = new ContentControl { Style = Res<Style>("Blocker.InfoBadge") }, Width = 16, Height = 16 };
        FrameworkElement tip = ToolTipReplica("Blocker.InfoTip.ToolTip", "Blocks apps that are not on the allowlist while a session runs.");
        Button close = new() { Style = Res<Style>("Blocker.Snackbar.CloseButton"), Content = new Fluent.SymbolIcon(Fluent.SymbolRegular.Dismiss24) };
        StackPanel words = new() { Margin = new Thickness(16, 14, 8, 14) };
        words.Children.Add(new TextBlock { Text = "Session completed", Style = Res<Style>("Blocker.Text.Body"), FontWeight = FontWeights.SemiBold });
        words.Children.Add(new TextBlock { Text = "25 minutes of focus are on today's streak.", Style = Res<Style>("Blocker.Text.Subtitle") });
        DockPanel note = new() { LastChildFill = true };
        DockPanel.SetDock(close, Dock.Right);
        close.VerticalAlignment = VerticalAlignment.Top;
        close.Margin = new Thickness(0, 14, 12, 0);
        note.Children.Add(close);
        note.Children.Add(words);
        Border snackbar = new() { Width = 380, Background = Brush("Blocker.Bg.Raised"), BorderBrush = Brush("Blocker.Glass.Stroke"), BorderThickness = new Thickness(1), CornerRadius = Res<CornerRadius>("Blocker.Radius.Menu"), Child = note };
        Border divider = new() { Style = Res<Style>("Blocker.SectionDivider"), Width = 300, Height = 1 };
        ScrollViewer scroll = new() { Width = 300, Height = 90, VerticalScrollBarVisibility = ScrollBarVisibility.Visible, Content = new TextBlock { Text = string.Join("\n", Enumerable.Range(1, 12).Select(i => $"List line {i}")), Style = Res<Style>("Blocker.Text.Body") } };
        SkeletonPlaceholder rows = new() { Shape = SkeletonShape.Rows, Width = 360, Height = 120 };
        SkeletonPlaceholder tiles = new() { Shape = SkeletonShape.Tiles, Width = 300, Height = 100 };
        return Section(
            "Feedback",
            Wrap(Sample(badge, "InfoBadge"), Sample(tip, "InfoTip.ToolTip"), Sample(divider, "SectionDivider")),
            Wrap(Sample(snackbar, "Snackbar note + CloseButton"), Sample(scroll, "ScrollBar (ScrollViewer)")),
            Wrap(Sample(rows, "SkeletonPlaceholder rows"), Sample(tiles, "SkeletonPlaceholder tiles")));
    }

    private UIElement Surfaces()
    {
        Border card = new() { Style = Res<Style>("Blocker.CardBorder"), Width = 270, Height = 64, Child = new TextBlock { Text = "CardBorder", Style = Res<Style>("Blocker.Text.Body"), VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center } };
        Border inset = new() { Style = Res<Style>("Blocker.InsetBorder"), Width = 270, Height = 64, Child = new TextBlock { Text = "InsetBorder", Style = Res<Style>("Blocker.Text.Body"), VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center } };
        StackPanel dialog = new() { Margin = new Thickness(24) };
        dialog.Children.Add(new TextBlock { Text = "End the session early?", Style = Res<Style>("Blocker.Text.Title") });
        dialog.Children.Add(new TextBlock { Text = "Blocking stops right away and today's streak ends.", Style = Res<Style>("Blocker.Text.Body"), Foreground = Brush("Blocker.Text.Secondary"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 16, 0, 24) });
        StackPanel buttons = new() { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        buttons.Children.Add(new Button { Style = Res<Style>("Blocker.Dialog.CancelButton"), Content = "Keep going" });
        buttons.Children.Add(new Button { Style = Res<Style>("Blocker.Dialog.PrimaryButton"), Content = "End session" });
        dialog.Children.Add(buttons);
        Border dialogCard = new() { Width = 420, Background = Brush("Blocker.Bg.Raised"), BorderBrush = Brush("Blocker.Glass.Stroke"), BorderThickness = new Thickness(1), CornerRadius = Res<CornerRadius>("Blocker.Radius.Dialog"), Child = dialog };
        return Section("Surfaces", Wrap(Sample(card, "CardBorder (transparent)"), Sample(inset, "InsetBorder (transparent)")), Wrap(Sample(GroupedList(), "Text.Section + GroupedList"), Sample(Panel(), "Blocker.Panel")), Wrap(Sample(dialogCard, "Dialog card replica")));
    }

    private static FrameworkElement Panel()
    {
        StackPanel body = new();
        body.Children.Add(new TextBlock { Text = "Panel", Style = Res<Style>("Blocker.Text.CardTitle") });
        body.Children.Add(new TextBlock { Text = "Glass fill, radius 24, padding 20", Style = Res<Style>("Blocker.Text.Subtitle") });
        return new Border { Style = Res<Style>("Blocker.Panel"), Width = 220, Child = body };
    }

    private static FrameworkElement GroupedList()
    {
        StackPanel rows = new();
        string[] titles = ["Start with Windows", "Show in tray", "Check for updates"];
        for (int index = 0; index < titles.Length; index++)
        {
            if (index > 0)
            {
                rows.Children.Add(new Border { Style = Res<Style>("Blocker.GroupedSeparator") });
            }

            Grid row = new();
            row.Children.Add(new TextBlock { Text = titles[index], Style = Res<Style>("Blocker.Text.Body"), VerticalAlignment = VerticalAlignment.Center });
            row.Children.Add(new Fluent.ToggleSwitch { IsChecked = index != 1, HorizontalAlignment = HorizontalAlignment.Right });
            rows.Children.Add(new Border { Style = Res<Style>("Blocker.GroupedRow"), Child = row });
        }

        StackPanel list = new() { Width = 300 };
        list.Children.Add(new TextBlock { Text = "General", Style = Res<Style>("Blocker.Text.Section"), Margin = new Thickness(0, 0, 0, 8) });
        list.Children.Add(new Border { Style = Res<Style>("Blocker.GroupedList"), Child = rows });
        return list;
    }

    private UIElement PluginNodes()
    {
        UiNode tree = Ui.Column(
            Ui.Row(Ui.Text("Display", UiTextStyle.Title), Ui.Text("Subtitle", UiTextStyle.Subtitle), Ui.Text("Body"), Ui.Text("Caption", UiTextStyle.Caption), Ui.Text("Mono 12:30", UiTextStyle.Mono)),
            Ui.Row(Ui.Text("Neutral"), Ui.Text("Accent", tone: UiTone.Accent), Ui.Text("Success", tone: UiTone.Success), Ui.Text("Warning", tone: UiTone.Warning), Ui.Text("Danger", tone: UiTone.Danger)),
            Ui.Row(
                Ui.Button("b1", "Primary", UiButtonVariant.Primary),
                Ui.Button("b2", "Secondary"),
                Ui.Button("b3", "Warning", UiButtonVariant.Warning),
                Ui.Button("b4", "Subtle", UiButtonVariant.Subtle, UiIcon.Settings),
                new UiButton("b5", "Disabled", IsEnabled: false)),
            Ui.Row(Ui.Toggle("t1", "Switch on", true, "Description"), Ui.Toggle("t2", "Switch off", false), Ui.Checkbox("t3", "Checkbox", true)),
            Ui.Form(
                "form",
                "Save",
                new UiTextField("f1", "Name", "Deep work", "Name"),
                new UiNumberField("f2", "Minutes", 25, 5, 120, 5),
                new UiSelectField("f3", "Repeat", [new UiOption("d", "Every day"), new UiOption("w", "Weekdays")], "w"),
                new UiCheckboxField("f4", "Notify me", true),
                new UiNoteField("f5", "Note", "Applies from tomorrow", "Detail line", UiIcon.Info)),
            Ui.Grid(
                2,
                Ui.Stat("Focus", "4h 20m", "today", UiTone.Accent, UiIcon.Clock),
                Ui.Progress(18, 25, "Session"),
                Ui.BarChart("Week", Ui.Point("Mon", 3), Ui.Point("Tue", 5), Ui.Point("Wed", 2), Ui.Point("Thu", 4)),
                new UiLineChart([new UiSeries("Focus", [Ui.Point("Mon", 3), Ui.Point("Tue", 5), Ui.Point("Wed", 2), Ui.Point("Thu", 4)])], "Trend"),
                Ui.DonutChart("Split", Ui.Point("Work", 60), Ui.Point("Study", 30), Ui.Point("Other", 10)),
                new UiHeatmap(["Mon", "Tue"], ["9", "10", "11", "12"], [[0, 1, 2, 3], [3, 2, 1, 0]], "Heat"),
                Ui.Glyph("M12 3 L21 12 L12 21 L3 12 Z", 32)),
            new UiTable([new UiTableColumn("App"), new UiTableColumn("Time", UiAlignment.End, true)], [new UiTableRow(["Editor", "2:10"]), new UiTableRow(["Browser", "0:45"])]),
            Ui.Card("Card", Ui.Text("Card body", UiTextStyle.Caption)));
        UiValidationResult validation = UiTreeValidator.Validate(tree);
        return !validation.IsValid
            ? throw new InvalidOperationException("The sheet's plugin tree is invalid: " + string.Join("; ", validation.Errors))
            : Section("Plugin SDK nodes (UiNodeView)", Sample(new UiNodeView { Node = tree, Width = ColumnWidth }));
    }

    private UIElement PluginSettingsSection()
    {
        UiNode tree = Ui.Column(
            Ui.Toggle("s1", "Auto-start sessions", true),
            Ui.Toggle("s2", "Week starts on Sunday", false, "Monday is the default"),
            Ui.Row(Ui.Text("Session length: 2 h"), new UiButton("s3", "Length -15 min", UiButtonVariant.Secondary, ShortLabel: "\u2212"), new UiButton("s4", "Length +15 min", UiButtonVariant.Secondary, ShortLabel: "+")),
            Ui.Text("Saved", UiTextStyle.Caption, UiTone.Success),
            Ui.Button("s5", "Clear past entries"),
            Ui.Button("s6", "Reset all", UiButtonVariant.Warning));
        return Section("Plugin settings section (IsGrouped)", Sample(new UiNodeView { Node = tree, IsGrouped = true, Width = ColumnWidth }));
    }

    private static FrameworkElement ToolTipReplica(string styleKey, string text)
    {
        Style style = Res<Style>(styleKey);
        T Setter<T>(DependencyProperty property) => style.Setters.OfType<Setter>().Where(s => s.Property == property).Select(s => s.Value).OfType<T>().First();
        var root = (Border)Setter<ControlTemplate>(Control.TemplateProperty).LoadContent();
        root.Padding = Setter<Thickness>(Control.PaddingProperty);
        root.MaxWidth = Setter<double>(FrameworkElement.MaxWidthProperty);
        root.Child = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, FontSize = Setter<double>(Control.FontSizeProperty), Foreground = Brush("Blocker.Text.Primary") };
        return root;
    }
}
