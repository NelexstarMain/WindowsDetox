using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Platform;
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
        viewModel.CloseRequested += (_, _) => Close();
        viewModel.PropertyChanged += OnViewModelPropertyChanged;
        Opened += (_, _) =>
        {
            PlaceInCorner();
            _ = Motion.Animate(this, OpacityProperty, 0, 1, Motion.Normal, hold: true);
            Motion.Enter(Card);
        };
        Details.PropertyChanged += (_, e) =>
        {
            if (e.Property == IsVisibleProperty && e.NewValue is true)
            {
                Motion.Enter(Details, Motion.FlyoutOffset);
            }
        };
        Card.PointerEntered += (_, _) => viewModel.IsPointerOver = true;
        Card.PointerExited += (_, _) => viewModel.IsPointerOver = false;
    }

    private void PlaceInCorner()
    {
        Screen? screen = Screens.Primary ?? Screens.ScreenFromWindow(this);
        if (screen is null)
        {
            return;
        }

        PixelRect area = screen.WorkingArea;
        double scaling = screen.Scaling;
        Position = new PixelPoint(
            area.Right - (int)Math.Round((Width + ScreenMargin) * scaling),
            area.Bottom - (int)Math.Round((Height + ScreenMargin) * scaling));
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
        var shift = (TranslateTransform)Tab.RenderTransform!;
        if (!leaving)
        {
            Tab.IsVisible = true;
        }

        Task slide = Motion.Animate(shift, TranslateTransform.XProperty, shift.X, TabWidth - revealed, duration, leaving, hold: true);
        if (leaving)
        {
            _ = HideTabWhenGone(slide);
        }
    }

    private async Task HideTabWhenGone(Task slide)
    {
        await slide;
        if (!_viewModel.IsRevealed)
        {
            Tab.IsVisible = false;
        }
    }

    private void OnHeaderClicked(object? sender, PointerReleasedEventArgs e)
    {
        if (e.InitialPressMouseButton != MouseButton.Left || _viewModel.IsExpanded)
        {
            return;
        }

        _viewModel.ExpandCommand.Execute(null);
        Activate();
    }
}
