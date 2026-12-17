using System.Windows.Input;
using Avalonia;
using Blocker.UI.Controls.Rendering;
using Blocker.UI.Sdk;
using Blocker.UI.ViewModels;

namespace Blocker.UI.Behaviors;

/// <summary>
/// Attached properties that turn <see cref="UiNodeView.ActionInvoked"/> into a command call, so plugin interactions reach view models
/// without code-behind. The command receives a <see cref="ContributionAction"/>.
/// </summary>
internal static class UiNodeActions
{
    /// <summary>Identifies the <c>Command</c> attached property.</summary>
    public static readonly AttachedProperty<ICommand?> CommandProperty =
        AvaloniaProperty.RegisterAttached<UiNodeView, ICommand?>("Command", typeof(UiNodeActions));

    /// <summary>Identifies the <c>Contribution</c> attached property.</summary>
    public static readonly AttachedProperty<ContributionViewModel?> ContributionProperty =
        AvaloniaProperty.RegisterAttached<UiNodeView, ContributionViewModel?>("Contribution", typeof(UiNodeActions));

    static UiNodeActions() => CommandProperty.Changed.AddClassHandler<UiNodeView>(OnCommandChanged);

    /// <summary>Gets the command that receives interactions.</summary>
    /// <param name="element">The view.</param>
    /// <returns>The command, if set.</returns>
    public static ICommand? GetCommand(AvaloniaObject element) => element.GetValue(CommandProperty);

    /// <summary>Sets the command that receives interactions.</summary>
    /// <param name="element">The view.</param>
    /// <param name="value">The command.</param>
    public static void SetCommand(AvaloniaObject element, ICommand? value) => element.SetValue(CommandProperty, value);

    /// <summary>Gets the contribution the view renders.</summary>
    /// <param name="element">The view.</param>
    /// <returns>The contribution, if set.</returns>
    public static ContributionViewModel? GetContribution(AvaloniaObject element) => element.GetValue(ContributionProperty);

    /// <summary>Sets the contribution the view renders.</summary>
    /// <param name="element">The view.</param>
    /// <param name="value">The contribution.</param>
    public static void SetContribution(AvaloniaObject element, ContributionViewModel? value) => element.SetValue(ContributionProperty, value);

    private static void OnCommandChanged(UiNodeView view, AvaloniaPropertyChangedEventArgs e)
    {
        view.ActionInvoked -= OnActionInvoked;
        if (e.NewValue is not null)
        {
            view.ActionInvoked += OnActionInvoked;
        }
    }

    private static void OnActionInvoked(object? sender, UiAction action)
    {
        if (sender is not UiNodeView view || GetCommand(view) is not { } command || GetContribution(view) is not { } contribution)
        {
            return;
        }

        ContributionAction parameter = new(contribution, action);
        if (command.CanExecute(parameter))
        {
            command.Execute(parameter);
        }
    }
}
