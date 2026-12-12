using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace Blocker.UI.Controls;

/// <summary>
/// Lets the panels of a container arrive one after another when it first shows: each child rises a little while it fades in, delayed by
/// <see cref="Motion.EntranceDelay"/>, so a page builds up instead of appearing at once. Works on a panel (its children) and on an items
/// control (its item containers); it plays once, and nothing happens when Windows has animations switched off.
/// </summary>
public static class Stagger
{
    /// <summary>Identifies the <c>Stagger.IsEnabled</c> attached property.</summary>
    public static readonly DependencyProperty IsEnabledProperty = DependencyProperty.RegisterAttached(
        "IsEnabled", typeof(bool), typeof(Stagger), new PropertyMetadata(false, OnIsEnabledChanged));

    /// <summary>Gets whether the children of <paramref name="element"/> arrive in a stagger.</summary>
    /// <param name="element">A panel or an items control.</param>
    /// <returns>The value of the attached property.</returns>
    public static bool GetIsEnabled(DependencyObject element) => (bool)element.GetValue(IsEnabledProperty);

    /// <summary>Sets whether the children of <paramref name="element"/> arrive in a stagger.</summary>
    /// <param name="element">A panel or an items control.</param>
    /// <param name="value">Whether to stagger.</param>
    public static void SetIsEnabled(DependencyObject element, bool value) => element.SetValue(IsEnabledProperty, value);

    private static void OnIsEnabledChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not FrameworkElement element || e.NewValue is not true)
        {
            return;
        }

        void Play(object sender, RoutedEventArgs args)
        {
            element.Loaded -= Play;
            _ = element.Dispatcher.BeginInvoke(() => Arrive(Children(element)), DispatcherPriority.Loaded);
        }

        if (element.IsLoaded)
        {
            Play(element, new RoutedEventArgs());
        }
        else
        {
            element.Loaded += Play;
        }
    }

    private static List<UIElement> Children(FrameworkElement element) => element switch
    {
        Panel panel => [.. panel.Children.Cast<UIElement>()],
        ItemsControl items => [.. Enumerable.Range(0, items.Items.Count).Select(items.ItemContainerGenerator.ContainerFromIndex).OfType<UIElement>()],
        _ => [],
    };

    private static void Arrive(List<UIElement> children)
    {
        int index = 0;
        foreach (UIElement child in children.Where(child => child.Visibility == Visibility.Visible && child.RenderTransform.IsIdentity()))
        {
            Motion.Enter(child, Motion.FlyoutOffset, Motion.PageFloor, Motion.EntranceDelay(index++));
        }
    }

    private static bool IsIdentity(this Transform transform) => transform == Transform.Identity || transform.Value.IsIdentity;
}
