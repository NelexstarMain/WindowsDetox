using System.ComponentModel;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Blocker.UI.Controls;

namespace Blocker.Stub;

/// <summary>The block notice window: placement, the fade-in and the slide of the message tab; all behaviour lives in <see cref="BlockScreenViewModel"/>.</summary>
internal sealed partial class BlockWindow : Window
{
    private const double ScreenMargin = 16;
    private const double TabWidth = 300;

    private readonly BlockScreenViewModel _viewModel;

    /// <summary>Creates the window.</summary>
    /// <param name="viewModel">Its view model.</param>
    public BlockWindow(BlockScreenViewModel viewModel)
    {
        _viewModel = viewModel;
        DataContext = viewModel;
        InitializeComponent();
        PlaceInCorner();
        viewModel.CloseRequested += (_, _) => Close();
        viewModel.PropertyChanged += OnViewModelPropertyChanged;
        Loaded += (_, _) =>
        {
            BeginAnimation(OpacityProperty, Motion.Animate(0, 1, Motion.Normal, hold: true));
            Motion.Enter(Card);
        };
        Details.IsVisibleChanged += (_, e) =>
        {
            if (e.NewValue is true)
            {
                Motion.Enter(Details, Motion.FlyoutOffset);
            }
        };
        Card.MouseEnter += (_, _) => viewModel.IsPointerOver = true;
        Card.MouseLeave += (_, _) => viewModel.IsPointerOver = false;
    }

    private void PlaceInCorner()
    {
        Rect area = SystemParameters.WorkArea;
        Left = area.Right - Width - ScreenMargin;
        Top = area.Bottom - Height - ScreenMargin;
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(BlockScreenViewModel.IsRevealed))
        {
            Slide(_viewModel.IsRevealed ? TabWidth : 0);
        }
    }

    private void Slide(double revealed)
    {
        bool leaving = revealed == 0;
        TimeSpan duration = leaving ? Motion.Exit : Motion.Emphasis;
        var shift = (TranslateTransform)Tab.RenderTransform;
        DoubleAnimation slide = Motion.Animate(shift.X, TabWidth - revealed, duration, leaving, hold: true);
        if (leaving)
        {
            slide.Completed += (_, _) =>
            {
                if (!_viewModel.IsRevealed)
                {
                    Tab.Visibility = Visibility.Collapsed;
                }
            };
        }
        else
        {
            Tab.Visibility = Visibility.Visible;
        }

        shift.BeginAnimation(TranslateTransform.XProperty, slide);
    }

    private void OnHeaderClicked(object sender, MouseButtonEventArgs e)
    {
        if (_viewModel.IsExpanded)
        {
            return;
        }

        _viewModel.ExpandCommand.Execute(null);
        Activate();
    }
}
