using System.Windows;

namespace Blocker.UI.Controls;

/// <summary>Tells an element with endless motion (a rotation, a drifting wave) whether it may run: loaded, visible, animations on and its window shown and not minimised.</summary>
internal sealed class ContinuousMotionGate
{
    private readonly FrameworkElement _owner;
    private readonly Action _changed;
    private Window? _window;

    internal ContinuousMotionGate(FrameworkElement owner, Action changed)
    {
        _owner = owner;
        _changed = changed;
        owner.Loaded += (_, _) =>
        {
            Attach(Window.GetWindow(owner));
            Update();
        };
        owner.Unloaded += (_, _) =>
        {
            Attach(null);
            Update();
        };
        owner.IsVisibleChanged += (_, _) => Update();
    }

    internal bool CanRun => _owner.IsLoaded && _owner.IsVisible && Motion.Enabled && _window is not { WindowState: WindowState.Minimized } and not { IsVisible: false };

    internal void Update() => _changed();

    private void Attach(Window? window)
    {
        if (ReferenceEquals(_window, window))
        {
            return;
        }

        if (_window is not null)
        {
            _window.StateChanged -= OnWindowChanged;
            _window.IsVisibleChanged -= OnWindowVisibilityChanged;
        }

        _window = window;
        if (_window is not null)
        {
            _window.StateChanged += OnWindowChanged;
            _window.IsVisibleChanged += OnWindowVisibilityChanged;
        }
    }

    private void OnWindowChanged(object? sender, EventArgs e) => Update();

    private void OnWindowVisibilityChanged(object sender, DependencyPropertyChangedEventArgs e) => Update();
}
