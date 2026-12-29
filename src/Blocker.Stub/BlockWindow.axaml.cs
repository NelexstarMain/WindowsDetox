using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Platform;
using Avalonia.Threading;
using Blocker.UI.Controls;

namespace Blocker.Stub;

/// <summary>The block notice window: placement and movement (the eclipse, the ring, sinking away); all behaviour lives in <see cref="BlockScreenViewModel"/>.</summary>
internal sealed partial class BlockWindow : Window
{
    private const double Depth = 20;

    private static readonly TimeSpan Surfacing = TimeSpan.FromMilliseconds(420);
    private static readonly TimeSpan SinkDelay = TimeSpan.FromMilliseconds(70);
    private static readonly TimeSpan Sinking = TimeSpan.FromMilliseconds(140);
    private static readonly TimeSpan LongestLeave = TimeSpan.FromSeconds(2);

    private readonly BlockScreenViewModel _viewModel;
    private bool _leaving;
    private bool _gone;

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
            Arrive();
        };
        Disc.PointerEntered += (_, _) => viewModel.IsPointerOver = true;
        Disc.PointerExited += (_, _) => viewModel.IsPointerOver = false;
        Disc.Tapped += (_, _) => viewModel.CloseCommand.Execute(null);
    }

    private TranslateTransform Lift => (TranslateTransform)Disc.RenderTransform!;

    /// <inheritdoc />
    protected override void OnClosing(WindowClosingEventArgs e)
    {
        base.OnClosing(e);
        bool mustObey = e.CloseReason is WindowCloseReason.ApplicationShutdown or WindowCloseReason.OSShutdown;
        if (e.Cancel || _gone || mustObey || !Motion.Enabled)
        {
            return;
        }

        e.Cancel = true;
        if (!_leaving)
        {
            _leaving = true;
            _ = SinkAsync();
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

    private void Arrive()
    {
        _ = Motion.Animate(Disc, OpacityProperty, 0, 1, Motion.Normal, hold: true);
        _ = Motion.Sprung(Lift, TranslateTransform.YProperty, Depth, 0, Surfacing, hold: true);
        _ = Disc.EclipseAsync();
    }

    private async Task SinkAsync()
    {
        Disc.IsHitTestVisible = false;
        Disc.ShowRing(false);
        Disc.Cover(Motion.Exit);
        _ = Motion.Animate(Lift, TranslateTransform.YProperty, Lift.Y, Depth, Sinking, leaving: true, hold: true, delay: SinkDelay);
        _ = DispatcherTimer.RunOnce(Leave, LongestLeave);
        await Motion.Animate(Disc, OpacityProperty, Disc.Opacity, 0, Sinking, leaving: true, hold: true, delay: SinkDelay);
        Leave();
    }

    private void Leave()
    {
        if (!_gone)
        {
            _gone = true;
            Close();
        }
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(BlockScreenViewModel.IsPointerOver) && !_leaving)
        {
            Disc.ShowRing(_viewModel is { IsPointerOver: true, ShareLeft: not null });
        }
    }
}
