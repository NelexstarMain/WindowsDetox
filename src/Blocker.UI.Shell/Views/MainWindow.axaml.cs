using Avalonia.Controls;
using Avalonia.Input;

namespace Blocker.UI.Views;

/// <summary>Desktop window around the <see cref="ShellView"/>: title bar drag and maximize; everything else lives in the view.</summary>
internal sealed partial class MainWindow : Window
{
    /// <summary>Creates the window.</summary>
    /// <param name="shell">The shell it shows.</param>
    public MainWindow(ShellView shell)
    {
        InitializeComponent();
        Content = shell;
        DataContext = shell.DataContext;
        shell.WindowDragArea.PointerPressed += OnDragAreaPressed;
        shell.WindowDragArea.DoubleTapped += OnDragAreaDoubleTapped;
    }

    private void OnDragAreaPressed(object? sender, PointerPressedEventArgs e)
    {
        if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
        {
            BeginMoveDrag(e);
        }
    }

    private void OnDragAreaDoubleTapped(object? sender, TappedEventArgs e) =>
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
}
