using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace Blocker.UI.Controls;

/// <summary>
/// Lets the panels of a container arrive one after another when it first shows: each child rises a little while it fades in, delayed by
/// <see cref="Motion.EntranceDelay"/>, so a page builds up instead of appearing at once. Works on a panel (its children) and on an items
/// control (its item containers); it plays once, and nothing happens when Windows has animations switched off.
/// </summary>
public static class Stagger
{
    /// <summary>Identifies the <c>Stagger.IsEnabled</c> attached property.</summary>
    public static readonly AttachedProperty<bool> IsEnabledProperty =
        AvaloniaProperty.RegisterAttached<Control, bool>("IsEnabled", typeof(Stagger));

    static Stagger() => IsEnabledProperty.Changed.AddClassHandler<Control>((element, e) => OnIsEnabledChanged(element, e.GetNewValue<bool>()));

    /// <summary>Gets whether the children of <paramref name="element"/> arrive in a stagger.</summary>
    /// <param name="element">A panel or an items control.</param>
    /// <returns>The value of the attached property.</returns>
    public static bool GetIsEnabled(AvaloniaObject element) => element.GetValue(IsEnabledProperty);

    /// <summary>Sets whether the children of <paramref name="element"/> arrive in a stagger.</summary>
    /// <param name="element">A panel or an items control.</param>
    /// <param name="value">Whether to stagger.</param>
    public static void SetIsEnabled(AvaloniaObject element, bool value) => element.SetValue(IsEnabledProperty, value);

    private static void OnIsEnabledChanged(Control element, bool enabled)
    {
        if (!enabled)
        {
            return;
        }

        void Play(object? sender, VisualTreeAttachmentEventArgs args)
        {
            element.AttachedToVisualTree -= Play;
            Dispatcher.UIThread.Post(() => Arrive(Children(element)), DispatcherPriority.Loaded);
        }

        if (element.IsAttachedToVisualTree())
        {
            Play(element, null!);
        }
        else
        {
            element.AttachedToVisualTree += Play;
        }
    }

    private static List<Control> Children(Control element) => element switch
    {
        Panel panel => [.. panel.Children],
        ItemsControl items => [.. items.GetRealizedContainers().OfType<Control>()],
        _ => [],
    };

    private static void Arrive(List<Control> children)
    {
        int index = 0;
        foreach (Control child in children.Where(child => child.IsVisible && IsIdentity(child.RenderTransform)))
        {
            Motion.Enter(child, Motion.FlyoutOffset, Motion.PageFloor, Motion.EntranceDelay(index++));
        }
    }

    private static bool IsIdentity(ITransform? transform) => transform is null || transform.Value.IsIdentity;
}
