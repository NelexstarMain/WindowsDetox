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
/// a tap opens the widget's plugin; a long press (or any press in edit mode) lifts a widget so it can be dragged to any cell, with
/// the widgets in its way moving aside live; the resize handle stretches the widget smoothly and snaps it to whole cells on release.
/// Esc cancels a gesture. The board view model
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

        public WidgetBoardViewModel? Board { get; set; }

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
                        BeginDrag(_start);
                        Drag(pointer);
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
            GridSlot? dropped = mode switch
            {
                Mode.Dragging => panel!.EndDrag(),
                Mode.Resizing => panel!.EndResize(),
                _ => null,
            };
            Finish();
            switch (mode)
            {
                case Mode.Pressed when tap && item is not null:
                    board?.OpenCommand.Execute(item);
                    break;
                case Mode.Dragging when item is not null && dropped is { } cell:
                    board?.Move(item, cell.Column, cell.Row);
                    break;
                case Mode.Resizing when item is not null && dropped is { } size:
                    board?.Resize(item, size.ColumnSpan, size.RowSpan);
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
        }

        private void Drag(Point pointer) => _panel?.MoveDrag(pointer);

        private void BeginResize()
        {
            if (_panel is null || _container is null || !_panel.BeginResize(_container, _start))
            {
                Finish();
                return;
            }

            _mode = Mode.Resizing;
        }

        private void Resize(Point pointer) => _panel?.MoveResize(pointer);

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

            (Mode mode, WidgetGridPanel? panel) = (_mode, _panel);
            Finish();
            if (mode == Mode.Dragging)
            {
                panel?.CancelDrag();
            }
            else if (mode == Mode.Resizing)
            {
                panel?.CancelResize();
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
