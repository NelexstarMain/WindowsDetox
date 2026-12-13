using Avalonia;
using Avalonia.Controls;
using Avalonia.VisualTree;

namespace Blocker.UI.Controls;

/// <summary>Tells an element with endless motion (a rotation, a drifting wave) whether it may run: attached, visible, animations on and its window shown and not minimised.</summary>
internal sealed class ContinuousMotionGate
{
    private readonly Control _owner;
    private readonly Action _changed;
    private Window? _window;

    internal ContinuousMotionGate(Control owner, Action changed)
    {
        _owner = owner;
        _changed = changed;
        owner.AttachedToVisualTree += (_, _) =>
        {
            Attach(TopLevel.GetTopLevel(owner) as Window);
            Update();
        };
        owner.DetachedFromVisualTree += (_, _) =>
        {
            Attach(null);
            Update();
        };
        owner.PropertyChanged += (_, e) =>
        {
            if (e.Property == Visual.IsVisibleProperty)
            {
                Update();
            }
        };
    }

    internal bool CanRun => _owner.IsAttachedToVisualTree() && _owner.IsEffectivelyVisible && Motion.Enabled && _window is not { WindowState: WindowState.Minimized } and not { IsVisible: false };

    internal void Update() => _changed();

    private void Attach(Window? window)
    {
        if (ReferenceEquals(_window, window))
        {
            return;
        }

        if (_window is not null)
        {
            _window.PropertyChanged -= OnWindowChanged;
        }

        _window = window;
        if (_window is not null)
        {
            _window.PropertyChanged += OnWindowChanged;
        }
    }

    private void OnWindowChanged(object? sender, Avalonia.AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property == Window.WindowStateProperty || e.Property == Visual.IsVisibleProperty)
        {
            Update();
        }
    }
}
