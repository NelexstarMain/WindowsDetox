using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Blocker.UI.Controls;
using Blocker.UI.Controls.Services;

namespace Blocker.UI.Render;

/// <summary>A window with one control at a known place, to film its motion: <c>motion:&lt;control&gt;</c>.</summary>
internal static class ControlShot
{
    public const string Prefix = "motion:";

    public static Window Create(string control, int[]? size)
    {
        var root = new Panel();
        root.Children.Add(Content(control, root));
        return new Window
        {
            Width = size is { Length: 2 } ? size[0] : 240,
            Height = size is { Length: 2 } ? size[1] : 100,
            WindowStartupLocation = WindowStartupLocation.Manual,
            Position = new PixelPoint(0, 0),
            ShowInTaskbar = false,
            WindowDecorations = WindowDecorations.None,
            Background = new SolidColorBrush(Color.FromRgb(0xC9, 0xD6, 0xDB)),
            Content = root,
        };
    }

    private static Control Content(string control, Panel root) => control switch
    {
        "filled" => Centre(Button("Start session", "Blocker.Button.Filled")),
        "tonal" => Centre(Button("Start session", "Blocker.Button.Tonal")),
        "glass" => Centre(Button("Start session", "Blocker.Button.OutlinedLarge")),
        "icon" => Centre(Button("+", "Blocker.Button.Icon")),
        "switch" => Centre(new ToggleSwitch { OnContent = null, OffContent = null }),
        "check" => Centre(new CheckBox { Theme = Theme("Blocker.Check.Task"), HorizontalAlignment = HorizontalAlignment.Center }),
        "textbox" => Centre(new StackPanel { Width = 180, Spacing = 8, Children = { new TextBox(), Button("Away", "Blocker.Button.Text") } }),
        "chip" => Centre(new RadioButton { Theme = Theme("Blocker.Chip"), Content = "25 minutes" }),
        "list" => Centre(new ListBox { Width = 180, ItemsSource = new[] { "Figtree", "Segoe UI", "Consolas" } }),
        "menu" => Menu(),
        "skeleton" => new SkeletonPlaceholder { Shape = SkeletonShape.Rows, Margin = new Thickness(16) },
        "tooltip" => Tooltip(),
        "dialog" => Dialog(root),
        _ => throw new InvalidOperationException($"Unknown control '{control}'."),
    };

    private static ControlTheme Theme(string key) =>
        Application.Current!.TryFindResource(key, out object? value) && value is ControlTheme theme ? theme : throw new InvalidOperationException(key);

    private static Button Button(string text, string theme) => new() { Content = text, Theme = Theme(theme), HorizontalAlignment = HorizontalAlignment.Center };

    private static Control Centre(Control control)
    {
        control.HorizontalAlignment = HorizontalAlignment.Center;
        control.VerticalAlignment = VerticalAlignment.Center;
        return control;
    }

    private static Control Menu()
    {
        Button button = Button("Menu", "Blocker.Button.Tonal");
        button.Flyout = new MenuFlyout { Items = { new MenuItem { Header = "Rename" }, new MenuItem { Header = "Duplicate" }, new MenuItem { Header = "Delete" } } };
        button.VerticalAlignment = VerticalAlignment.Top;
        button.Margin = new Thickness(0, 12, 0, 0);
        return button;
    }

    private static Control Tooltip()
    {
        Button button = Button("Hover me", "Blocker.Button.Tonal");
        ToolTip.SetTip(button, "Look for installed apps again");
        ToolTip.SetShowDelay(button, 0);
        return Centre(button);
    }

    private static Control Dialog(Panel root)
    {
        var host = new DialogHost();
        var bar = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Margin = new Thickness(8), VerticalAlignment = VerticalAlignment.Top };
        Button open = Button("Open", "Blocker.Button.Tonal");
        open.Width = 80;
        open.Click += (_, _) => _ = host.ShowAsync("Blocking stops right away.", "End the session?", "End session", "Keep going");
        Button close = Button("Close", "Blocker.Button.Tonal");
        close.Width = 80;
        close.Click += (_, _) => host.Close(DialogResult.Close);
        bar.Children.Add(open);
        bar.Children.Add(close);
        root.Children.Add(host);
        return bar;
    }
}
