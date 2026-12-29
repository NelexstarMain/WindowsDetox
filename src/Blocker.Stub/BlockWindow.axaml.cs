using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Platform;
using Avalonia.Threading;
using Blocker.UI.Controls;

namespace Blocker.Stub;

/// <summary>The block notice window: placement and movement (the eclipse, the drawer, folding away); all behaviour lives in <see cref="BlockScreenViewModel"/>.</summary>
internal sealed partial class BlockWindow : Window
{
    private const double Depth = 26;

    private static readonly MotionSpring SlideOut = new(0.5, 0.82);
    private static readonly MotionSpring FoldBack = new(0.3, 1);
    private static readonly TimeSpan Surfacing = TimeSpan.FromMilliseconds(420);
    private static readonly TimeSpan SinkDelay = TimeSpan.FromMilliseconds(70);
    private static readonly TimeSpan Sinking = TimeSpan.FromMilliseconds(140);
    private static readonly TimeSpan LongestFold = TimeSpan.FromSeconds(2);

    private readonly BlockScreenViewModel _viewModel;
    private bool _leaving;
    private bool _folded;

    /// <summary>Creates the window.</summary>
    /// <param name="viewModel">Its view model.</param>
    public BlockWindow(BlockScreenViewModel viewModel)
    {
        _viewModel = viewModel;
        DataContext = viewModel;
        InitializeComponent();
        Drawer.Parts = [Words, ExitButton, CloseButton, ConfirmButton, CancelButton];
        Drawer.PropertyChanged += OnDrawerPropertyChanged;
        viewModel.CloseRequested += (_, _) => Close();
        viewModel.PropertyChanged += OnViewModelPropertyChanged;
        Opened += (_, _) =>
        {
            PlaceInCorner();
            _ = ArriveAsync();
        };
        Strip.PointerEntered += (_, _) => viewModel.IsPointerOver = true;
        Strip.PointerExited += (_, _) => viewModel.IsPointerOver = false;
    }

    private TranslateTransform Lift => (TranslateTransform)Strip.RenderTransform!;

    /// <inheritdoc />
    protected override void OnClosing(WindowClosingEventArgs e)
    {
        base.OnClosing(e);
        bool mustObey = e.CloseReason is WindowCloseReason.ApplicationShutdown or WindowCloseReason.OSShutdown;
        if (e.Cancel || _folded || mustObey || !Motion.Enabled)
        {
            return;
        }

        e.Cancel = true;
        if (!_leaving)
        {
            _leaving = true;
            _ = FoldAwayAsync();
        }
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
            area.Right - (int)Math.Round(Width * scaling),
            area.Bottom - (int)Math.Round(Height * scaling));
    }

    private async Task ArriveAsync()
    {
        _ = Motion.Animate(Strip, OpacityProperty, 0, 1, Motion.Normal, hold: true);
        _ = Motion.Sprung(Lift, TranslateTransform.YProperty, Depth, 0, Surfacing, hold: true);
        await Disc.EclipseAsync();
        if (!_leaving)
        {
            _viewModel.Announce();
        }
    }

    private async Task FoldAwayAsync()
    {
        Strip.IsHitTestVisible = false;
        _ = Motion.Animate(Drawer, GlassDrawer.OpenProperty, Drawer.Open, 0, Motion.Exit, leaving: true, hold: true);
        Disc.Cover(Motion.Exit);
        _ = Motion.Animate(Lift, TranslateTransform.YProperty, Lift.Y, Depth, Sinking, leaving: true, hold: true, delay: SinkDelay);
        _ = DispatcherTimer.RunOnce(Leave, LongestFold);
        await Motion.Animate(Strip, OpacityProperty, Strip.Opacity, 0, Sinking, leaving: true, hold: true, delay: SinkDelay);
        Leave();
    }

    private void Leave()
    {
        if (!_folded)
        {
            _folded = true;
            Close();
        }
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (_leaving)
        {
            return;
        }

        switch (e.PropertyName)
        {
            case nameof(BlockScreenViewModel.IsRevealed):
                _ = Motion.Follow(Drawer, GlassDrawer.OpenProperty, _viewModel.IsRevealed ? 1 : 0, _viewModel.IsRevealed ? SlideOut : FoldBack);
                Disc.Look(_viewModel.IsPointerOver || _viewModel.IsConfirming);
                break;
            case nameof(BlockScreenViewModel.IsConfirming):
                _ = _viewModel.IsConfirming ? CrossFadeAsync(Question, Face) : CrossFadeAsync(Face, Question);
                break;
        }
    }

    private void OnDrawerPropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property == IsPointerOverProperty || e.Property == IsKeyboardFocusWithinProperty)
        {
            double shown = Drawer.IsPointerOver || Drawer.IsKeyboardFocusWithin ? 1 : 0;
            _ = Motion.Animate(Actions, OpacityProperty, Actions.Opacity, shown, Motion.Normal, hold: true);
        }
    }

    private static async Task CrossFadeAsync(Control show, Control hide)
    {
        show.IsVisible = true;
        show.IsHitTestVisible = true;
        hide.IsHitTestVisible = false;
        _ = Motion.Animate(show, OpacityProperty, show.Opacity, 1, Motion.Emphasis, hold: true);
        await Motion.Animate(hide, OpacityProperty, hide.Opacity, 0, Motion.Fast, hold: true);
        if (!hide.IsHitTestVisible)
        {
            hide.IsVisible = false;
        }
    }
}
