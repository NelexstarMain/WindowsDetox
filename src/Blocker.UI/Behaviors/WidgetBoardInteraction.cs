using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Blocker.UI.ViewModels;
using Blocker.UI.Views;

namespace Blocker.UI.Behaviors;

/// <summary>
/// Pointer handling of the dashboard widget board, attached to the <see cref="ItemsControl"/> that hosts a <see cref="WidgetGridPanel"/>:
/// a tap opens the widget's plugin; a long press (or any press in edit mode) lifts a widget so it can be dragged to a new place, with
/// the others reflowing live; the resize handle drags the widget's span in whole cells. Esc cancels a gesture. The board view model
/// decides everything that is saved; this class only translates pointer movement into its calls.
/// </summary>
internal static class WidgetBoardInteraction
{
    /// <summary>Identifies the <c>Board</c> attached property.</summary>
    public static readonly AttachedProperty<WidgetBoardViewModel?> BoardProperty =
        AvaloniaProperty.RegisterAttached<Control, WidgetBoardViewModel?>("Board", typeof(WidgetBoardInteraction));

    /// <summary>Identifies the <c>IsResizeHandle</c> attached property.</summary>
    public static readonly AttachedProperty<bool> IsResizeHandleProperty =
        AvaloniaProperty.RegisterAttached<Control, bool>("IsResizeHandle", typeof(WidgetBoardInteraction));

    private static readonly AttachedProperty<Controller?> ControllerProperty =
        AvaloniaProperty.RegisterAttached<Control, Controller?>("Controller", typeof(WidgetBoardInteraction));

    static WidgetBoardInteraction() => BoardProperty.Changed.AddClassHandler<ItemsControl>(OnBoardChanged);

    /// <summary>Gets the board the element's widgets belong to.</summary>
    /// <param name="element">The items control.</param>
    /// <returns>The board, if set.</returns>
    public static WidgetBoardViewModel? GetBoard(AvaloniaObject element) => element.GetValue(BoardProperty);

    /// <summary>Sets the board the element's widgets belong to.</summary>
    /// <param name="element">The items control.</param>
    /// <param name="value">The board.</param>
    public static void SetBoard(AvaloniaObject element, WidgetBoardViewModel? value) => element.SetValue(BoardProperty, value);

    /// <summary>Gets whether the element is a widget's resize handle.</summary>
    /// <param name="element">The element.</param>
    /// <returns><see langword="true"/> for a resize handle.</returns>
    public static bool GetIsResizeHandle(AvaloniaObject element) => element.GetValue(IsResizeHandleProperty);

    /// <summary>Marks the element as a widget's resize handle.</summary>
    /// <param name="element">The element.</param>
    /// <param name="value">Whether it is a resize handle.</param>
    public static void SetIsResizeHandle(AvaloniaObject element, bool value) => element.SetValue(IsResizeHandleProperty, value);

    private static void OnBoardChanged(ItemsControl items, AvaloniaPropertyChangedEventArgs e)
    {
        Controller controller = items.GetValue(ControllerProperty) ?? new Controller(items);
        items.SetValue(ControllerProperty, controller);
        controller.Board = (WidgetBoardViewModel?)e.NewValue;
    }

    private static WidgetItemViewModel? ItemOf(Control container) =>
        (container as ContentPresenter)?.Content as WidgetItemViewModel ?? container.DataContext as WidgetItemViewModel;

    private sealed class Controller
    {
        private const double ScrollEdge = 40;
        private const double ScrollStep = 14;
        private const double DragDistance = 4;
        private static readonly TimeSpan LongPress = TimeSpan.FromMilliseconds(450);

        private readonly ItemsControl _items;
        private readonly DispatcherTimer _longPress;
        private Mode _mode;
        private WidgetGridPanel? _panel;
        private Control? _container;
        private WidgetItemViewModel? _item;
        private IPointer? _pointer;
        private Point _start;
        private Point _last;
        private Window? _window;
        private ScrollViewer? _scroll;

        private readonly DragReorder _reorder = new();

        // Resize: spans are measured from where the widget started, so a widget that moves while it grows cannot oscillate.
        private Point _origin;
        private Vector _handleOffset;
        private int _startCols;
        private int _startRows;
        private bool _resized;

        public Controller(ItemsControl items)
        {
            _items = items;
            _longPress = new DispatcherTimer(LongPress, DispatcherPriority.Input, OnLongPress) { IsEnabled = false };
            items.AddHandler(InputElement.PointerPressedEvent, OnDown, RoutingStrategies.Tunnel);
            items.AddHandler(InputElement.PointerMovedEvent, OnMove, RoutingStrategies.Tunnel);
            items.AddHandler(InputElement.PointerReleasedEvent, OnUp, RoutingStrategies.Tunnel);
            items.PointerCaptureLost += OnLostCapture;
            items.DetachedFromVisualTree += (_, _) => Cancel();
        }

        private enum Mode
        {
            Idle,
            Pressed,
            Dragging,
            Resizing,
        }

        private WidgetBoardViewModel? _board;

        public WidgetBoardViewModel? Board
        {
            get => _board;
            set
            {
                if (_board is not null)
                {
                    _board.PropertyChanged -= OnBoardPropertyChanged;
                }

                _board = value;
                if (_board is not null)
                {
                    _board.PropertyChanged += OnBoardPropertyChanged;
                }
            }
        }

        private void OnBoardPropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(WidgetBoardViewModel.IsEditing) && _board?.IsEditing == true)
            {
                _items.GetVisualDescendants().OfType<WidgetGridPanel>().FirstOrDefault()?.Wave();
            }
        }

        private void OnDown(object? sender, PointerPressedEventArgs e)
        {
            if (_mode != Mode.Idle || !e.GetCurrentPoint(_items).Properties.IsLeftButtonPressed
                || Board is not { } board || _items.GetVisualDescendants().OfType<WidgetGridPanel>().FirstOrDefault() is not { } panel)
            {
                return;
            }

            bool handle = false;
            bool interactive = false;
            Control? container = null;
            WidgetItemViewModel? item = null;
            for (Visual? d = e.Source as Visual; d is not null && d != panel; d = d.GetVisualParent())
            {
                handle |= d is Control marked && GetIsResizeHandle(marked);
                interactive |= d is Button or TextBox or SelectingItemsControl or ScrollBar or Thumb;
                if (d.GetVisualParent() == panel && d is Control element && ItemOf(element) is { } found)
                {
                    (container, item) = (element, found);
                }
            }

            // Controls inside a widget (toggles, the remove button) keep their clicks; the resize handle only exists in edit mode.
            if (container is null || item is null || (handle ? !board.IsEditing : interactive))
            {
                return;
            }

            (_panel, _container, _item, _pointer) = (panel, container, item, e.Pointer);
            _start = _last = e.GetPosition(panel);
            if (handle)
            {
                BeginResize();
            }
            else
            {
                _mode = Mode.Pressed;
                if (!board.IsEditing)
                {
                    _longPress.Start();
                }
            }

            if (_mode == Mode.Idle)
            {
                return;
            }

            ListenToWindow();
            e.Pointer.Capture(_items);
            e.Handled = true;
        }

        private void OnLongPress(object? sender, EventArgs e)
        {
            _longPress.Stop();
            if (_mode == Mode.Pressed && Board is { } board && _panel is not null)
            {
                board.IsEditing = true;
                BeginDrag(_last);
            }
        }

        private void OnMove(object? sender, PointerEventArgs e)
        {
            if (_mode == Mode.Idle || _panel is null)
            {
                return;
            }

            if (!e.GetCurrentPoint(_items).Properties.IsLeftButtonPressed)
            {
                // The release happened where this control could not see it (another window, a dialog): treat it as a cancel.
                Cancel();
                return;
            }

            Point pointer = _last = e.GetPosition(_panel);
            switch (_mode)
            {
                case Mode.Pressed when Math.Abs(pointer.X - _start.X) > DragDistance || Math.Abs(pointer.Y - _start.Y) > DragDistance:
                    if (Board?.IsEditing == true)
                    {
                        BeginDrag(pointer);
                    }
                    else
                    {
                        Finish();
                    }

                    break;
                case Mode.Dragging:
                    Drag(pointer);
                    AutoScroll(e);
                    break;
                case Mode.Resizing:
                    Resize(pointer);
                    AutoScroll(e);
                    break;
            }
        }

        private void OnUp(object? sender, PointerReleasedEventArgs e)
        {
            if (_mode == Mode.Idle)
            {
                return;
            }

            (Mode mode, WidgetItemViewModel? item, WidgetBoardViewModel? board, WidgetGridPanel? panel, bool tap) =
                (_mode, _item, Board, _panel, _longPress.IsEnabled);
            int index = mode == Mode.Dragging ? panel!.EndDrag() : -1;
            Finish();
            switch (mode)
            {
                case Mode.Pressed when tap && item is not null:
                    board?.OpenCommand.Execute(item);
                    break;
                case Mode.Dragging when item is not null:
                    board?.Move(item, index);
                    break;
                case Mode.Resizing when _resized:
                    board?.Commit();
                    break;
            }

            e.Handled = true;
        }

        private void OnLostCapture(object? sender, PointerCaptureLostEventArgs e)
        {
            if (_mode != Mode.Idle)
            {
                Cancel();
            }
        }

        private void OnKey(object? sender, KeyEventArgs e)
        {
            if (e.Key == Key.Escape && _mode != Mode.Idle)
            {
                Cancel();
                e.Handled = true;
            }
        }

        private void BeginDrag(Point pointer)
        {
            _longPress.Stop();
            if (_panel is null || _container is null || !_panel.BeginDrag(_container, pointer))
            {
                Finish();
                return;
            }

            _mode = Mode.Dragging;
            _reorder.Begin(pointer.X, pointer.Y);
        }

        private void Drag(Point pointer)
        {
            if (_panel is not { } panel)
            {
                return;
            }

            panel.MoveDrag(pointer);
            Control? target = panel.ChildAt(pointer);
            int to = _reorder.TargetIndex(panel.DragIndex, target is null ? -1 : panel.IndexOfChild(target), pointer.X, pointer.Y);
            if (to >= 0 && panel.MoveDragTo(to))
            {
                _reorder.Swapped(pointer.X, pointer.Y);
            }
        }

        private void BeginResize()
        {
            if (_panel is null || _container is null || _item is null || _panel.SlotOf(_container) is not { } slot)
            {
                Finish();
                return;
            }

            _mode = Mode.Resizing;
            _origin = slot.TopLeft;
            _handleOffset = new Vector(slot.Right - _start.X, slot.Bottom - _start.Y);
            (_startCols, _startRows, _resized) = (_item.Cols, _item.Rows, false);
        }

        private void Resize(Point pointer)
        {
            if (_panel is not { } panel || _item is not { } item || Board is not { } board)
            {
                return;
            }

            (int cols, int rows) = WidgetGridLayout.SnapSpan(
                pointer.X + _handleOffset.X - _origin.X,
                pointer.Y + _handleOffset.Y - _origin.Y,
                panel.CellWidth,
                panel.Columns);
            _resized |= board.Resize(item, cols, rows, commit: false);
        }

        private void AutoScroll(PointerEventArgs e)
        {
            _scroll ??= _items.FindAncestorOfType<ScrollViewer>();
            if (_scroll is null)
            {
                return;
            }

            double y = e.GetPosition(_scroll).Y;
            if (y < ScrollEdge)
            {
                _scroll.Offset = new Vector(_scroll.Offset.X, Math.Max(0, _scroll.Offset.Y - ScrollStep));
            }
            else if (y > _scroll.Bounds.Height - ScrollEdge)
            {
                _scroll.Offset = new Vector(_scroll.Offset.X, _scroll.Offset.Y + ScrollStep);
            }
        }

        // Esc and losing the foreground (Alt+Tab, a dialog) abandon any gesture, including a long press that has not fired yet.
        private void ListenToWindow()
        {
            _window = TopLevel.GetTopLevel(_items) as Window;
            if (_window is not null)
            {
                _window.AddHandler(InputElement.KeyDownEvent, OnKey, RoutingStrategies.Tunnel);
                _window.Deactivated += OnDeactivated;
            }
        }

        private void OnDeactivated(object? sender, EventArgs e) => Cancel();

        /// <summary>Abandons the gesture: a drag goes back to where it started, a resize to its original span.</summary>
        private void Cancel()
        {
            if (_mode == Mode.Idle)
            {
                return;
            }

            (Mode mode, WidgetItemViewModel? item, WidgetGridPanel? panel) = (_mode, _item, _panel);
            Finish();
            if (mode == Mode.Dragging)
            {
                panel?.CancelDrag();
            }
            else if (mode == Mode.Resizing && item is not null)
            {
                Board?.Resize(item, _startCols, _startRows, commit: false);
            }
        }

        private void Finish()
        {
            _longPress.Stop();
            if (_window is not null)
            {
                _window.RemoveHandler(InputElement.KeyDownEvent, OnKey);
                _window.Deactivated -= OnDeactivated;
                _window = null;
            }

            _mode = Mode.Idle;
            IPointer? pointer = _pointer;
            (_panel, _container, _item, _pointer) = (null, null, null, null);
            if (pointer?.Captured == _items)
            {
                pointer.Capture(null);
            }
        }
    }
}
