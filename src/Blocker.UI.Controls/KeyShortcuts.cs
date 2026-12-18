using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;

namespace Blocker.UI.Controls;

/// <summary>
/// The Delete key: pressed inside a row (an item of a list, or an element marked <see cref="IsScopeProperty"/>), it clicks the row's
/// one delete button, exactly as a mouse click would.
/// </summary>
public static class KeyShortcuts
{
    /// <summary>Marks a button that removes the row it sits in.</summary>
    public static readonly AttachedProperty<bool> IsDeleteButtonProperty =
        AvaloniaProperty.RegisterAttached<Control, bool>("IsDeleteButton", typeof(KeyShortcuts));

    /// <summary>Marks a row that is not an item of a list; Delete looks for its delete button only inside it.</summary>
    public static readonly AttachedProperty<bool> IsScopeProperty =
        AvaloniaProperty.RegisterAttached<Control, bool>("IsScope", typeof(KeyShortcuts));

    /// <summary>Gets whether <paramref name="element"/> is a delete button.</summary>
    /// <param name="element">The element.</param>
    /// <returns><see langword="true"/> for a delete button.</returns>
    public static bool GetIsDeleteButton(AvaloniaObject element) => element.GetValue(IsDeleteButtonProperty);

    /// <summary>Sets whether <paramref name="element"/> is a delete button.</summary>
    /// <param name="element">The element.</param>
    /// <param name="value">Whether it is one.</param>
    public static void SetIsDeleteButton(AvaloniaObject element, bool value) => element.SetValue(IsDeleteButtonProperty, value);

    /// <summary>Gets whether <paramref name="element"/> is a row for the Delete key.</summary>
    /// <param name="element">The element.</param>
    /// <returns><see langword="true"/> for a row.</returns>
    public static bool GetIsScope(AvaloniaObject element) => element.GetValue(IsScopeProperty);

    /// <summary>Sets whether <paramref name="element"/> is a row for the Delete key.</summary>
    /// <param name="element">The element.</param>
    /// <param name="value">Whether it is one.</param>
    public static void SetIsScope(AvaloniaObject element, bool value) => element.SetValue(IsScopeProperty, value);

    /// <summary>Lets every window of the app answer the Delete key.</summary>
    public static void Register() =>
        InputElement.KeyDownEvent.AddClassHandler<Window>(OnKeyDown, RoutingStrategies.Bubble);

    /// <summary>Clicks the delete button of the row that holds <paramref name="focused"/>.</summary>
    /// <param name="focused">The element with keyboard focus.</param>
    /// <returns><see langword="true"/> when a delete button was clicked.</returns>
    public static bool TryDelete(object? focused)
    {
        if (focused is TextBox or NumericUpDown or AutoCompleteBox or ComboBox { IsEditable: true })
        {
            return false;
        }

        for (StyledElement? element = focused as StyledElement; element is not null; element = Parent(element))
        {
            if (element is Button button && GetIsDeleteButton(button))
            {
                return Click(button);
            }

            if (IsRow(element))
            {
                List<Button> buttons = element is Visual root ? [.. DeleteButtonsIn(root)] : [];
                return buttons.Count == 1 && Click(buttons[0]);
            }
        }

        return false;
    }

    private static void OnKeyDown(Window window, KeyEventArgs e)
    {
        if (!e.Handled && e.Key == Key.Delete && e.KeyModifiers == KeyModifiers.None
            && TryDelete(TopLevel.GetTopLevel(window)?.FocusManager?.GetFocusedElement()))
        {
            e.Handled = true;
        }
    }

    private static bool IsRow(StyledElement element) =>
        GetIsScope(element) || (element is Control control && ItemsControl.ItemsControlFromItemContainer(control) is not null);

    private static StyledElement? Parent(StyledElement element) =>
        element is TopLevel ? null : (element as Visual)?.GetVisualParent() as StyledElement ?? element.Parent;

    private static IEnumerable<Button> DeleteButtonsIn(Visual root)
    {
        foreach (Visual child in root.GetVisualChildren())
        {
            if (child is Button button && GetIsDeleteButton(button))
            {
                yield return button;
                continue;
            }

            foreach (Button nested in DeleteButtonsIn(child))
            {
                yield return nested;
            }
        }
    }

    private static bool IsShown(Button button) => button.IsEffectivelyVisible;

    private static bool Click(Button button)
    {
        if (!button.IsEffectivelyEnabled || !IsShown(button))
        {
            return false;
        }

        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent, button));
        if (button.Command is { } command && command.CanExecute(button.CommandParameter))
        {
            command.Execute(button.CommandParameter);
        }

        return true;
    }
}
