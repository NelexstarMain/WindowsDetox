using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace Blocker.UI.Controls;

/// <summary>
/// The Delete key: pressed inside a row (an item of a list, or an element marked <see cref="IsScopeProperty"/>), it clicks the row's
/// one delete button, exactly as a mouse click would.
/// </summary>
public static class KeyShortcuts
{
    /// <summary>Marks a button that removes the row it sits in.</summary>
    public static readonly DependencyProperty IsDeleteButtonProperty = DependencyProperty.RegisterAttached(
        "IsDeleteButton", typeof(bool), typeof(KeyShortcuts), new PropertyMetadata(false));

    /// <summary>Marks a row that is not an item of a list; Delete looks for its delete button only inside it.</summary>
    public static readonly DependencyProperty IsScopeProperty = DependencyProperty.RegisterAttached(
        "IsScope", typeof(bool), typeof(KeyShortcuts), new PropertyMetadata(false));

    /// <summary>Gets whether <paramref name="element"/> is a delete button.</summary>
    /// <param name="element">The element.</param>
    /// <returns><see langword="true"/> for a delete button.</returns>
    public static bool GetIsDeleteButton(DependencyObject element) => (bool)element.GetValue(IsDeleteButtonProperty);

    /// <summary>Sets whether <paramref name="element"/> is a delete button.</summary>
    /// <param name="element">The element.</param>
    /// <param name="value">Whether it is one.</param>
    public static void SetIsDeleteButton(DependencyObject element, bool value) => element.SetValue(IsDeleteButtonProperty, value);

    /// <summary>Gets whether <paramref name="element"/> is a row for the Delete key.</summary>
    /// <param name="element">The element.</param>
    /// <returns><see langword="true"/> for a row.</returns>
    public static bool GetIsScope(DependencyObject element) => (bool)element.GetValue(IsScopeProperty);

    /// <summary>Sets whether <paramref name="element"/> is a row for the Delete key.</summary>
    /// <param name="element">The element.</param>
    /// <param name="value">Whether it is one.</param>
    public static void SetIsScope(DependencyObject element, bool value) => element.SetValue(IsScopeProperty, value);

    /// <summary>Lets every window of the app answer the Delete key.</summary>
    public static void Register() =>
        EventManager.RegisterClassHandler(typeof(Window), Keyboard.KeyDownEvent, new KeyEventHandler(OnKeyDown));

    /// <summary>Clicks the delete button of the row that holds <paramref name="focused"/>.</summary>
    /// <param name="focused">The element with keyboard focus.</param>
    /// <returns><see langword="true"/> when a delete button was clicked.</returns>
    public static bool TryDelete(DependencyObject? focused)
    {
        if (focused is TextBoxBase or PasswordBox or ComboBox { IsEditable: true })
        {
            return false;
        }

        for (DependencyObject? element = focused; element is not null; element = Parent(element))
        {
            if (element is ButtonBase button && GetIsDeleteButton(button))
            {
                return Click(button);
            }

            if (IsRow(element))
            {
                List<ButtonBase> buttons = [.. DeleteButtonsIn(element)];
                return buttons.Count == 1 && Click(buttons[0]);
            }
        }

        return false;
    }

    private static void OnKeyDown(object sender, KeyEventArgs e)
    {
        if (!e.Handled && e.Key == Key.Delete && Keyboard.Modifiers == ModifierKeys.None && TryDelete(Keyboard.FocusedElement as DependencyObject))
        {
            e.Handled = true;
        }
    }

    private static bool IsRow(DependencyObject element) =>
        GetIsScope(element) || ItemsControl.ItemsControlFromItemContainer(element) is not null;

    private static DependencyObject? Parent(DependencyObject element) =>
        (element is Visual ? VisualTreeHelper.GetParent(element) : null) ?? LogicalTreeHelper.GetParent(element);

    private static IEnumerable<ButtonBase> DeleteButtonsIn(DependencyObject root)
    {
        int count = root is Visual ? VisualTreeHelper.GetChildrenCount(root) : 0;
        for (int i = 0; i < count; i++)
        {
            DependencyObject child = VisualTreeHelper.GetChild(root, i);
            if (child is ButtonBase button && GetIsDeleteButton(button))
            {
                yield return button;
                continue;
            }

            foreach (ButtonBase nested in DeleteButtonsIn(child))
            {
                yield return nested;
            }
        }
    }

    private static bool IsShown(DependencyObject element)
    {
        for (DependencyObject? current = element; current is not null; current = Parent(current))
        {
            if (current is UIElement { Visibility: not Visibility.Visible })
            {
                return false;
            }
        }

        return true;
    }

    private static bool Click(ButtonBase button)
    {
        if (!button.IsEnabled || !IsShown(button))
        {
            return false;
        }

        button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent, button));
        if (button.Command is { } command && command.CanExecute(button.CommandParameter))
        {
            command.Execute(button.CommandParameter);
        }

        return true;
    }
}
