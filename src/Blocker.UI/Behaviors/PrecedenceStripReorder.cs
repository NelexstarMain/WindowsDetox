using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Blocker.UI.ViewModels;
using Blocker.UI.Views;

namespace Blocker.UI.Behaviors;

/// <summary>
/// Lets the user drag the steps of the precedence strip into a new order, attached to the <see cref="ItemsControl"/> that shows them.
/// A press that moves a few pixels starts the drag; every step the pointer passes takes the dragged step's place through
/// <see cref="AppLimitsViewModel.MovePrecedence"/>.
/// </summary>
internal static class PrecedenceStripReorder
{
    /// <summary>Identifies the <c>ViewModel</c> attached property.</summary>
    public static readonly DependencyProperty ViewModelProperty = DependencyProperty.RegisterAttached(
        "ViewModel", typeof(AppLimitsViewModel), typeof(PrecedenceStripReorder), new PropertyMetadata(null, OnViewModelChanged));

    private static readonly DependencyProperty ControllerProperty = DependencyProperty.RegisterAttached(
        "Controller", typeof(Controller), typeof(PrecedenceStripReorder), new PropertyMetadata(null));

    /// <summary>Gets the view model whose precedence the strip shows.</summary>
    /// <param name="element">The strip.</param>
    /// <returns>The view model, if set.</returns>
    public static AppLimitsViewModel? GetViewModel(DependencyObject element) => (AppLimitsViewModel?)element.GetValue(ViewModelProperty);

    /// <summary>Sets the view model whose precedence the strip shows.</summary>
    /// <param name="element">The strip.</param>
    /// <param name="value">The view model.</param>
    public static void SetViewModel(DependencyObject element, AppLimitsViewModel? value) => element.SetValue(ViewModelProperty, value);

    private static void OnViewModelChanged(DependencyObject sender, DependencyPropertyChangedEventArgs e)
    {
        if (sender is not ItemsControl strip)
        {
            return;
        }

        Controller controller = (Controller?)strip.GetValue(ControllerProperty) ?? new Controller(strip);
        strip.SetValue(ControllerProperty, controller);
        controller.ViewModel = (AppLimitsViewModel?)e.NewValue;
    }

    private sealed class Controller
    {
        private readonly ItemsControl _strip;
        private readonly DragReorder _reorder = new();
        private PrecedenceStepViewModel? _pressed;
        private PrecedenceStepViewModel? _dragged;
        private Point _start;

        public Controller(ItemsControl strip)
        {
            _strip = strip;
            strip.AllowDrop = true;
            strip.PreviewMouseLeftButtonDown += OnMouseDown;
            strip.PreviewMouseMove += OnMouseMove;
            strip.PreviewDragOver += OnDragOver;
        }

        public AppLimitsViewModel? ViewModel { get; set; }

        private PrecedenceStepViewModel? StepAt(object source) =>
            source is DependencyObject element && ItemsControl.ContainerFromElement(_strip, element) is { } container
                ? _strip.ItemContainerGenerator.ItemFromContainer(container) as PrecedenceStepViewModel
                : null;

        private void OnMouseDown(object sender, MouseButtonEventArgs e)
        {
            _pressed = StepAt(e.OriginalSource);
            _start = e.GetPosition(_strip);
        }

        private void OnMouseMove(object sender, MouseEventArgs e)
        {
            if (_pressed is not { } step || e.LeftButton != MouseButtonState.Pressed)
            {
                _pressed = null;
                return;
            }

            Vector moved = e.GetPosition(_strip) - _start;
            if (Math.Abs(moved.X) < SystemParameters.MinimumHorizontalDragDistance && Math.Abs(moved.Y) < SystemParameters.MinimumVerticalDragDistance)
            {
                return;
            }

            _pressed = null;
            _dragged = step;
            _reorder.Begin(_start.X, _start.Y);
            try
            {
                DragDrop.DoDragDrop(_strip, new DataObject(typeof(PrecedenceStepViewModel), step), DragDropEffects.Move);
            }
            finally
            {
                _dragged = null;
            }
        }

        private void OnDragOver(object sender, DragEventArgs e)
        {
            e.Effects = _dragged is null ? DragDropEffects.None : DragDropEffects.Move;
            e.Handled = true;
            if (_dragged is not { } dragged || ViewModel is not { } viewModel)
            {
                return;
            }

            PrecedenceStepViewModel? over = StepAt(e.OriginalSource);
            Point point = e.GetPosition(_strip);
            int target = _reorder.TargetIndex(_strip.Items.IndexOf(dragged), over is null ? -1 : _strip.Items.IndexOf(over), point.X, point.Y);
            if (target >= 0 && _strip.Items[target] is PrecedenceStepViewModel other)
            {
                viewModel.MovePrecedence(dragged, other);
                _reorder.Swapped(point.X, point.Y);
            }
        }
    }
}
