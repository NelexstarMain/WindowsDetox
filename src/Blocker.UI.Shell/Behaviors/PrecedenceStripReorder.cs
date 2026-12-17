using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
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
    private const double DragThreshold = 4;

    /// <summary>Identifies the <c>ViewModel</c> attached property.</summary>
    public static readonly AttachedProperty<AppLimitsViewModel?> ViewModelProperty =
        AvaloniaProperty.RegisterAttached<ItemsControl, AppLimitsViewModel?>("ViewModel", typeof(PrecedenceStripReorder));

    private static readonly AttachedProperty<Controller?> ControllerProperty =
        AvaloniaProperty.RegisterAttached<ItemsControl, Controller?>("Controller", typeof(PrecedenceStripReorder));

    private static readonly DataFormat<PrecedenceStepViewModel> StepFormat = DataFormat.CreateInProcessFormat<PrecedenceStepViewModel>("Blocker.PrecedenceStep");

    static PrecedenceStripReorder() => ViewModelProperty.Changed.AddClassHandler<ItemsControl>(OnViewModelChanged);

    /// <summary>Gets the view model whose precedence the strip shows.</summary>
    /// <param name="element">The strip.</param>
    /// <returns>The view model, if set.</returns>
    public static AppLimitsViewModel? GetViewModel(AvaloniaObject element) => element.GetValue(ViewModelProperty);

    /// <summary>Sets the view model whose precedence the strip shows.</summary>
    /// <param name="element">The strip.</param>
    /// <param name="value">The view model.</param>
    public static void SetViewModel(AvaloniaObject element, AppLimitsViewModel? value) => element.SetValue(ViewModelProperty, value);

    private static void OnViewModelChanged(ItemsControl strip, AvaloniaPropertyChangedEventArgs e)
    {
        Controller controller = strip.GetValue(ControllerProperty) ?? new Controller(strip);
        strip.SetValue(ControllerProperty, controller);
        controller.ViewModel = (AppLimitsViewModel?)e.NewValue;
    }

    private sealed class Controller
    {
        private readonly ItemsControl _strip;
        private readonly DragReorder _reorder = new();
        private PointerPressedEventArgs? _pressedArgs;
        private PrecedenceStepViewModel? _pressed;
        private PrecedenceStepViewModel? _dragged;
        private Point _start;

        public Controller(ItemsControl strip)
        {
            _strip = strip;
            DragDrop.SetAllowDrop(strip, true);
            strip.AddHandler(InputElement.PointerPressedEvent, OnPointerPressed, RoutingStrategies.Tunnel);
            strip.AddHandler(InputElement.PointerMovedEvent, OnPointerMoved, RoutingStrategies.Tunnel);
            strip.AddHandler(InputElement.PointerReleasedEvent, OnPointerReleased, RoutingStrategies.Tunnel);
            DragDrop.AddDragOverHandler(strip, OnDragOver);
        }

        public AppLimitsViewModel? ViewModel { get; set; }

        private static PrecedenceStepViewModel? StepAt(object? source) =>
            source is Visual visual
                ? visual.GetSelfAndVisualAncestors().OfType<StyledElement>().Select(element => element.DataContext).OfType<PrecedenceStepViewModel>().FirstOrDefault()
                : null;

        private void OnPointerPressed(object? sender, PointerPressedEventArgs e)
        {
            _pressed = e.GetCurrentPoint(_strip).Properties.IsLeftButtonPressed ? StepAt(e.Source) : null;
            _pressedArgs = e;
            _start = e.GetPosition(_strip);
        }

        private void OnPointerReleased(object? sender, PointerReleasedEventArgs e) => _pressed = null;

        private void OnPointerMoved(object? sender, PointerEventArgs e)
        {
            if (_pressed is not { } step || _pressedArgs is not { } pressedArgs || !e.GetCurrentPoint(_strip).Properties.IsLeftButtonPressed)
            {
                _pressed = null;
                return;
            }

            Vector moved = e.GetPosition(_strip) - _start;
            if (Math.Abs(moved.X) < DragThreshold && Math.Abs(moved.Y) < DragThreshold)
            {
                return;
            }

            _pressed = null;
            _ = DragAsync(pressedArgs, step);
        }

        private async Task DragAsync(PointerPressedEventArgs pressedArgs, PrecedenceStepViewModel step)
        {
            _dragged = step;
            _reorder.Begin(_start.X, _start.Y);
            DataTransfer transfer = new();
            transfer.Add(DataTransferItem.Create(StepFormat, step));
            try
            {
                await DragDrop.DoDragDropAsync(pressedArgs, transfer, DragDropEffects.Move);
            }
            finally
            {
                _dragged = null;
            }
        }

        private void OnDragOver(object? sender, DragEventArgs e)
        {
            e.DragEffects = _dragged is null ? DragDropEffects.None : DragDropEffects.Move;
            e.Handled = true;
            if (_dragged is not { } dragged || ViewModel is not { } viewModel)
            {
                return;
            }

            IList<PrecedenceStepViewModel> steps = _strip.Items.OfType<PrecedenceStepViewModel>().ToList();
            PrecedenceStepViewModel? over = StepAt(e.Source);
            Point point = e.GetPosition(_strip);
            int target = _reorder.TargetIndex(steps.IndexOf(dragged), over is null ? -1 : steps.IndexOf(over), point.X, point.Y);
            if (target >= 0 && target < steps.Count)
            {
                viewModel.MovePrecedence(dragged, steps[target]);
                _reorder.Swapped(point.X, point.Y);
            }
        }
    }
}
