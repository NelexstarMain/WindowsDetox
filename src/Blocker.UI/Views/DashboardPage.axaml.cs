using System.ComponentModel;
using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Threading;
using Blocker.UI.Controls;
using Blocker.UI.ViewModels;

namespace Blocker.UI.Views;

/// <summary>
/// Session dashboard page; behaviour lives in <see cref="DashboardViewModel"/>. This file only does what needs the visual tree: the
/// hover-intent timing of the widget picker rail, placing its flyout level with the item it belongs to, keeping the picker's
/// parts out of the tab order while they are faded out and playing the <see cref="SessionCeremony"/> of the session card.
/// </summary>
internal sealed partial class DashboardPage : UserControl, IPageShortcuts
{
    private const double RailWidth = 84;
    private const double FlyoutGap = 8;
    private const double EdgeGap = 16;
    private const double PanelRise = 8;
    private const double PanelFloor = 0.7;
    private const string ShownClass = "shown";
    private static readonly TimeSpan UnseenStartLimit = TimeSpan.FromMinutes(2);
    private static readonly Stopwatch Clock = Stopwatch.StartNew();

    private readonly HoverIntent<WidgetPickerGroup> _hover = new(TimeSpan.FromMilliseconds(120), TimeSpan.FromMilliseconds(250));
    private readonly DispatcherTimer _hoverTimer = new(DispatcherPriority.Input) { Interval = TimeSpan.FromMilliseconds(30) };
    private readonly Presence _overlayPresence;
    private readonly Presence _flyoutPresence;
    private (bool Running, bool Paused) _session;
    private TimeSpan? _unseenStart;
    private Control? _anchor;
    private WidgetPickerViewModel? _watched;

    /// <summary>Creates the page.</summary>
    /// <param name="viewModel">Its view model.</param>
    public DashboardPage(DashboardViewModel viewModel)
    {
        ViewModel = viewModel;
        DataContext = viewModel;
        InitializeComponent();
        _overlayPresence = new Presence(PickerOverlay, Motion.Exit);
        _flyoutPresence = new Presence(PickerFlyout, Motion.Fast);
        _hoverTimer.Tick += OnHoverTick;
        PickerOverlay.DataContextChanged += (_, _) => Watch(PickerOverlay.DataContext as WidgetPickerViewModel);
        Watch(PickerOverlay.DataContext as WidgetPickerViewModel);
        BoardArea.SizeChanged += (_, _) => FitSessionCard();
        viewModel.Board.PropertyChanged += (_, _) => FitSessionCard();
        Ceremony.Changed += (_, _) => Mist.Pose = Dial.Pose = Ceremony.Pose;
        viewModel.PropertyChanged += OnSessionChanged;
        SyncSession();

        PickerOverlay.SizeChanged += (_, e) =>
        {
            PickerFlyout.MaxHeight = Math.Max(120, e.NewSize.Height - (2 * EdgeGap));
            PositionFlyout(animate: false);
        };
    }

    /// <summary>Gets the view model this page shows.</summary>
    public DashboardViewModel ViewModel { get; }

    /// <summary>Gets what the session card is playing.</summary>
    internal SessionCeremony Ceremony { get; } = new();

    private WidgetPickerViewModel? Picker => PickerOverlay.DataContext as WidgetPickerViewModel;

    /// <inheritdoc />
    public bool Run(AppShortcutKind kind) => kind switch
    {
        AppShortcutKind.StartSession => AppShortcuts.Execute(ViewModel.StartSessionCommand),
        AppShortcutKind.Refresh => AppShortcuts.Execute(ViewModel.RefreshWidgetsCommand),
        _ => false,
    };

    // The session card shares its row with a widget when the board is wide enough, and takes the full width when there is no board.
    private void FitSessionCard()
    {
        double width = BoardArea.Bounds.Width;
        SessionCard.Width = ViewModel.Board.HasAvailable ? WidgetGridLayout.LeadWidth(width) : width;
    }

    /// <inheritdoc />
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        if (_session.Running)
        {
            Ceremony.Play(_unseenStart is { } at && MotionFrames.Now - at < UnseenStartLimit ? SessionAct.Start : SessionAct.Open);
        }

        _unseenStart = null;
    }

    /// <inheritdoc />
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        Ceremony.Play(_session.Running ? SessionAct.Running : SessionAct.Idle);
    }

    private void OnSessionChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(DashboardViewModel.IsIdle))
        {
            SyncSession();
        }
    }

    private void SyncSession()
    {
        (bool Running, bool Paused) before = _session;
        _session = (ViewModel.IsSessionRunning, ViewModel.IsPassActive);
        if (_session == before)
        {
            return;
        }

        bool started = _session.Running && !before.Running;
        bool resumedApp = ViewModel.IsDisconnected;
        if (TopLevel.GetTopLevel(this) is null)
        {
            _unseenStart = !_session.Running ? null : started && !resumedApp ? MotionFrames.Now : _unseenStart;
            Ceremony.Play(_session.Running ? SessionAct.Running : SessionAct.Idle);
            return;
        }

        SessionAct act = started ? (resumedApp ? SessionAct.Open : SessionAct.Start)
            : !_session.Running ? SessionAct.End
            : _session.Paused ? SessionAct.Pause : SessionAct.Resume;
        Ceremony.Play(act);
        if (act is SessionAct.Start or SessionAct.End)
        {
            Motion.Enter(_session.Running ? RunningPanel : IdlePanel, PanelRise, PanelFloor);
        }
        else if (act == SessionAct.Pause)
        {
            Motion.Enter(PassPanel, PanelRise, PanelFloor);
        }
    }

    private void Watch(WidgetPickerViewModel? picker)
    {
        if (ReferenceEquals(_watched, picker))
        {
            return;
        }

        if (_watched is not null)
        {
            _watched.PropertyChanged -= OnPickerChanged;
        }

        _watched = picker;
        if (picker is not null)
        {
            picker.PropertyChanged += OnPickerChanged;
            SyncPresence(picker);
        }
    }

    private void OnPickerChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (sender is WidgetPickerViewModel picker && e.PropertyName is nameof(WidgetPickerViewModel.IsOpen) or nameof(WidgetPickerViewModel.HasFlyout))
        {
            SyncPresence(picker);
        }
    }

    private void SyncPresence(WidgetPickerViewModel picker)
    {
        bool wasOpen = PickerOverlay.IsVisible;
        _overlayPresence.Set(picker.IsOpen);
        _flyoutPresence.Set(picker.HasFlyout);
        if (picker.IsOpen && !wasOpen)
        {
            Dispatcher.UIThread.Post(() => PickerClose.Focus(), DispatcherPriority.Input);
        }
        else if (!picker.IsOpen)
        {
            _hoverTimer.Stop();
            _hover.Force(null);
        }
    }

    private void OnScrimPressed(object? sender, PointerPressedEventArgs e) => Picker?.CloseCommand.Execute(null);

    private void OnRailItemEnter(object? sender, PointerEventArgs e) => PointAt(sender as Control);

    private void OnRailItemLeave(object? sender, PointerEventArgs e) => PointAt(null);

    private void OnFlyoutEnter(object? sender, PointerEventArgs e) => PointAt(null, keepFlyout: true);

    private void OnFlyoutLeave(object? sender, PointerEventArgs e) => PointAt(null);

    private void OnFlyoutSizeChanged(object? sender, SizeChangedEventArgs e) => PositionFlyout(animate: false);

    // Keyboard focus (and a click, which also focuses the item) shows the flyout at once.
    private void OnRailItemFocus(object? sender, FocusChangedEventArgs e)
    {
        if (sender is Control { DataContext: WidgetPickerGroup group } item && Picker is { } picker)
        {
            _anchor = item;
            _hover.Force(group);
            bool follow = picker.HasFlyout;
            picker.HoveredGroup = group;
            PositionFlyout(follow);
        }
    }

    // The pointer is over a rail item, over the flyout (which keeps the plugin it shows), or over neither.
    private void PointAt(Control? item, bool keepFlyout = false)
    {
        if (item is not null)
        {
            _anchor = item;
        }

        WidgetPickerGroup? group = item?.DataContext as WidgetPickerGroup ?? (keepFlyout ? Picker?.FlyoutGroup : null);
        _hover.Point(group, Clock.Elapsed);
        if (_hover.IsPending)
        {
            _hoverTimer.Start();
        }
    }

    private void OnHoverTick(object? sender, EventArgs e)
    {
        if (_hover.Update(Clock.Elapsed) && Picker is { } picker)
        {
            bool follow = picker.HasFlyout && _hover.Current is not null;
            picker.HoveredGroup = _hover.Current;
            if (_hover.Current is not null)
            {
                PositionFlyout(follow);
            }
        }

        if (!_hover.IsPending)
        {
            _hoverTimer.Stop();
        }
    }

    /// <summary>Places the flyout left of the rail with its top at the hovered item, kept inside the page; slides there when it already shows.</summary>
    private void PositionFlyout(bool animate)
    {
        if (_anchor is not { IsLoaded: true } anchor || PickerOverlay.Bounds.Height <= 0 || anchor.TranslatePoint(new Point(0, 0), PickerOverlay) is not { } origin)
        {
            return;
        }

        double room = Math.Max(EdgeGap, PickerOverlay.Bounds.Height - PickerFlyout.Bounds.Height - EdgeGap);
        Thickness target = new(0, Math.Clamp(origin.Y, EdgeGap, room), RailWidth + FlyoutGap, 0);
        if (target == PickerFlyout.Margin)
        {
            return;
        }

        TranslateTransform shift = PickerFlyout.RenderTransform as TranslateTransform ?? new TranslateTransform();
        PickerFlyout.RenderTransform = shift;
        double glide = PickerFlyout.Margin.Top + shift.Y - target.Top;
        PickerFlyout.Margin = target;
        if (animate && Motion.Enabled)
        {
            _ = Motion.Animate(shift, TranslateTransform.YProperty, glide, 0, Motion.Fast);
        }
        else
        {
            Motion.Stop(shift, TranslateTransform.YProperty);
            shift.Y = 0;
        }
    }

    /// <summary>
    /// Shows an element for the fade in (it takes the <c>shown</c> class one frame after it becomes visible so its transitions run) and hides it
    /// again, taking it out of layout and the tab order, once the fade out has finished.
    /// </summary>
    private sealed class Presence
    {
        private readonly Control _element;
        private readonly TimeSpan _hold;
        private readonly DispatcherTimer _hide;

        public Presence(Control element, TimeSpan hold)
        {
            _element = element;
            _hold = hold;
            _hide = new DispatcherTimer(DispatcherPriority.Input);
            _hide.Tick += (_, _) =>
            {
                _hide.Stop();
                _element.IsVisible = false;
            };
        }

        public void Set(bool shown)
        {
            _hide.Stop();
            if (shown)
            {
                bool appearing = !_element.IsVisible;
                _element.IsVisible = true;
                if (appearing && Motion.Enabled)
                {
                    Dispatcher.UIThread.Post(() => _element.Classes.Set(ShownClass, true), DispatcherPriority.Render);
                }
                else
                {
                    _element.Classes.Set(ShownClass, true);
                }

                return;
            }

            _element.Classes.Set(ShownClass, false);
            if (_element.IsVisible)
            {
                _hide.Interval = Motion.Scaled(_hold) + TimeSpan.FromMilliseconds(16);
                _hide.Start();
            }
        }
    }
}
