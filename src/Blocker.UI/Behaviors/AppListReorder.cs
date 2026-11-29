using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Blocker.UI.ViewModels;
using Blocker.UI.Views;

namespace Blocker.UI.Behaviors;

/// <summary>
/// Lets the user drag the apps of the App limits list into a new order, attached to the <see cref="ListBox"/>. A press that moves a few
/// pixels starts the drag; every row the pointer passes takes the dragged app's place through <see cref="AppLimitsViewModel.MoveApp"/>,
/// which also saves the order. A plain click still selects.
/// </summary>
internal static class AppListReorder
{
    /// <summary>Identifies the <c>ViewModel</c> attached property.</summary>
    public static readonly DependencyProperty ViewModelProperty = DependencyProperty.RegisterAttached(
        "ViewModel", typeof(AppLimitsViewModel), typeof(AppListReorder), new PropertyMetadata(null, OnViewModelChanged));

    private static readonly DependencyProperty ControllerProperty = DependencyProperty.RegisterAttached(
        "Controller", typeof(Controller), typeof(AppListReorder), new PropertyMetadata(null));

    /// <summary>Gets the view model whose apps the list shows.</summary>
    /// <param name="element">The list.</param>
    /// <returns>The view model, if set.</returns>
    public static AppLimitsViewModel? GetViewModel(DependencyObject element) => (AppLimitsViewModel?)element.GetValue(ViewModelProperty);

    /// <summary>Sets the view model whose apps the list shows.</summary>
    /// <param name="element">The list.</param>
    /// <param name="value">The view model.</param>
    public static void SetViewModel(DependencyObject element, AppLimitsViewModel? value) => element.SetValue(ViewModelProperty, value);

    private static void OnViewModelChanged(DependencyObject sender, DependencyPropertyChangedEventArgs e)
    {
        if (sender is not ListBox list)
        {
            return;
        }

        Controller controller = (Controller?)list.GetValue(ControllerProperty) ?? new Controller(list);
        list.SetValue(ControllerProperty, controller);
        controller.ViewModel = (AppLimitsViewModel?)e.NewValue;
    }

    private sealed class Controller
    {
        private readonly ListBox _list;
        private readonly DragReorder _reorder = new();
        private AppLimitItemViewModel? _pressed;
        private AppLimitItemViewModel? _dragged;
        private Point _start;

        public Controller(ListBox list)
        {
            _list = list;
            list.PreviewMouseLeftButtonDown += OnMouseDown;
            list.PreviewMouseMove += OnMouseMove;
            list.PreviewDragOver += OnDragOver;
        }

        public AppLimitsViewModel? ViewModel { get; set; }

        private AppLimitItemViewModel? ItemAt(object source) =>
            source is DependencyObject element && ItemsControl.ContainerFromElement(_list, element) is ListBoxItem container
                ? _list.ItemContainerGenerator.ItemFromContainer(container) as AppLimitItemViewModel
                : null;

        private void OnMouseDown(object sender, MouseButtonEventArgs e)
        {
            _pressed = ItemAt(e.OriginalSource);
            _start = e.GetPosition(_list);
        }

        private void OnMouseMove(object sender, MouseEventArgs e)
        {
            if (_pressed is not { } item || e.LeftButton != MouseButtonState.Pressed)
            {
                _pressed = null;
                return;
            }

            Vector moved = e.GetPosition(_list) - _start;
            if (Math.Abs(moved.X) < SystemParameters.MinimumHorizontalDragDistance && Math.Abs(moved.Y) < SystemParameters.MinimumVerticalDragDistance)
            {
                return;
            }

            _pressed = null;
            _dragged = item;
            _reorder.Begin(_start.X, _start.Y);
            try
            {
                DragDrop.DoDragDrop(_list, new DataObject(typeof(AppLimitItemViewModel), item), DragDropEffects.Move);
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

            AppLimitItemViewModel? over = ItemAt(e.OriginalSource);
            Point point = e.GetPosition(_list);
            int target = _reorder.TargetIndex(_list.Items.IndexOf(dragged), over is null ? -1 : _list.Items.IndexOf(over), point.X, point.Y);
            if (target >= 0 && _list.Items[target] is AppLimitItemViewModel other && other.HasRule == dragged.HasRule)
            {
                viewModel.MoveApp(dragged, other);
                _reorder.Swapped(point.X, point.Y);
            }
        }
    }
}
