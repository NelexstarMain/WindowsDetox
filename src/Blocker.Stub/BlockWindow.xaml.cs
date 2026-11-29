using System.ComponentModel;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Blocker.Stub;

/// <summary>The block notice window: placement, the fade-in and the slide of the message tab; all behaviour lives in <see cref="BlockScreenViewModel"/>.</summary>
internal sealed partial class BlockWindow : Window
{
    private const double ScreenMargin = 16;
    private const double TabWidth = 300;

    private static readonly Duration SlideDuration = new(TimeSpan.FromMilliseconds(260));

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
        Loaded += (_, _) => BeginAnimation(OpacityProperty, new DoubleAnimation(1, TimeSpan.FromMilliseconds(180)));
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
        IEasingFunction ease = new CubicEase { EasingMode = revealed > 0 ? EasingMode.EaseOut : EasingMode.EaseIn };
        TabClip.BeginAnimation(WidthProperty, new DoubleAnimation(revealed, SlideDuration) { EasingFunction = ease });
        ((TranslateTransform)Tab.RenderTransform).BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(TabWidth - revealed, SlideDuration) { EasingFunction = ease });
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
