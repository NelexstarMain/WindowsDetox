using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using Blocker.UI.Views;
using Microsoft.Extensions.DependencyInjection;

namespace Blocker.UI.Shell.Tests;

public sealed class CaptionButtonsTests
{
    [Fact]
    public async Task Own_caption_buttons_sit_at_the_right_edge_clear_of_the_logo()
    {
        (double buttonsLeft, double logoRight, double windowWidth, double buttonsRight) = await HeadlessShell.RunAsync(() =>
        {
            using ServiceProvider services = new ServiceCollection().AddLogging().AddPreviewShell().BuildServiceProvider();
            MainWindow window = services.GetRequiredService<MainWindow>();
            window.UseOwnCaptionButtons();
            window.Show();
            window.UpdateLayout();
            Control buttons = Named(window, "Close window").GetVisualParent<Control>()!;
            TextBlock logo = window.GetVisualDescendants().OfType<TextBlock>().First(t => t.Text == "Windows Detox");
            double left = buttons.TranslatePoint(default, window)!.Value.X;
            double right = left + buttons.Bounds.Width;
            double logoEnd = logo.TranslatePoint(new Point(logo.Bounds.Width, 0), window)!.Value.X;
            double width = window.Bounds.Width;
            window.Close();
            return Task.FromResult((left, logoEnd, width, right));
        });

        Assert.True(buttonsLeft > logoRight, $"buttons start at {buttonsLeft}, logo ends at {logoRight}");
        Assert.InRange(windowWidth - buttonsRight, 0, 24);
    }

    [Fact]
    public async Task Own_caption_buttons_minimize_and_close_the_window()
    {
        (WindowState afterMinimize, bool closed) = await HeadlessShell.RunAsync(() =>
        {
            using ServiceProvider services = new ServiceCollection().AddLogging().AddPreviewShell().BuildServiceProvider();
            MainWindow window = services.GetRequiredService<MainWindow>();
            bool wasClosed = false;
            window.Closed += (_, _) => wasClosed = true;
            window.UseOwnCaptionButtons();
            window.Show();
            Named(window, "Minimize window").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            WindowState state = window.WindowState;
            Named(window, "Close window").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            return Task.FromResult((state, wasClosed));
        });

        Assert.Equal(WindowState.Minimized, afterMinimize);
        Assert.True(closed);
    }

    private static Button Named(Window window, string name) =>
        window.GetVisualDescendants().OfType<Button>().Single(b => Avalonia.Automation.AutomationProperties.GetName(b) == name);
}
