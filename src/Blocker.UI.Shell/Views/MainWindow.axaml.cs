using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace Blocker.UI.Views;

/// <summary>Desktop window around the <see cref="ShellView"/>: title bar drag, maximize and, on macOS, its own caption buttons at the
/// right edge (the system buttons sit at the left, over the logo); everything else lives in the view.</summary>
internal sealed partial class MainWindow : Window
{
    /// <summary>Creates the window.</summary>
    /// <param name="shell">The shell it shows.</param>
    public MainWindow(ShellView shell)
    {
        InitializeComponent();
        ShellHost.Content = shell;
        DataContext = shell.DataContext;
        shell.WindowDragArea.PointerPressed += OnDragAreaPressed;
        shell.WindowDragArea.DoubleTapped += OnDragAreaDoubleTapped;
        if (OperatingSystem.IsMacOS())
        {
            UseOwnCaptionButtons();
        }
    }

    /// <summary>Hides the system title bar buttons and shows the app's own at the right edge.</summary>
    internal void UseOwnCaptionButtons()
    {
        WindowDecorations = WindowDecorations.BorderOnly;
        CaptionButtons.IsVisible = true;
    }

    private void OnMinimizeClick(object? sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

    private void OnMaximizeClick(object? sender, RoutedEventArgs e) => ToggleMaximized();

    private void OnCloseClick(object? sender, RoutedEventArgs e) => Close();

    private void OnDragAreaPressed(object? sender, PointerPressedEventArgs e)
    {
        if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
        {
            BeginMoveDrag(e);
        }
    }

    private void OnDragAreaDoubleTapped(object? sender, TappedEventArgs e) => ToggleMaximized();

    private void ToggleMaximized() =>
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
}
