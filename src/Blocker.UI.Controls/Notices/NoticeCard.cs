using System.Globalization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Blocker.UI.Controls.Rendering;
using Blocker.UI.Controls.Services;

namespace Blocker.UI.Controls.Notices;

/// <summary>
/// One notice: a pane of glass with a moon that wanes until the notice leaves. The deck decides where it lies. It surfaces from a lake
/// whose waterline lies just below it and sinks back into it; while it moves it draws up to <see cref="Bleed"/> DIPs outside its bounds.
/// </summary>
public sealed class NoticeCard : Decorator
{
    /// <summary>Space around the card that its movement needs to be seen whole.</summary>
    public const double Bleed = 40;

    /// <summary>Widest it gets; in a narrower place it takes the width it is given.</summary>
    public const double WidestCard = 380;

    private const int MoonSteps = 120;
    private const double Inset = 14;

    private static readonly MotionSpring Surfacing = new(0.36, 0.7);
    private static readonly MotionSpring Sinking = new(0.3, 1);
    private static readonly TimeSpan SinkTime = TimeSpan.FromMilliseconds(200);
    private static readonly TimeSpan CountdownStep = TimeSpan.FromMilliseconds(100);

    private static readonly StyledProperty<double> SurfaceProperty = AvaloniaProperty.Register<NoticeCard, double>("Surface", 1);
    private static readonly StyledProperty<BoxShadows> FloatProperty = AvaloniaProperty.Register<NoticeCard, BoxShadows>("Float");

    private readonly TimeProvider _time;
    private readonly TranslateTransform _shift = new();
    private readonly TranslateTransform _moonShift = new();
    private readonly TranslateTransform _textShift = new();
    private readonly NoticeWater _water = new();
    private readonly NoticeHalo _halo = new() { Center = new Point(Inset + (MoonPhase.Extent / 2), Inset + (MoonPhase.Extent / 2)) };
    private readonly MoonPhase _moon;
    private readonly StackPanel _text;
    private readonly RollingText? _countdownText;
    private readonly Border _shadow;
    private readonly Border _pane;
    private readonly Panel _aboveWater;
    private readonly Panel _scene;
    private PausableCountdown? _countdown;
    private ITimer? _wane;
    private Task? _leaving;
    private bool _finished;
    private bool _isHeld;

    static NoticeCard()
    {
        SurfaceProperty.Changed.AddClassHandler<NoticeCard>((card, _) => card.Float());
        FloatProperty.Changed.AddClassHandler<NoticeCard>((card, _) => card.CastShadow());
        IsPointerOverProperty.Changed.AddClassHandler<NoticeCard>((card, _) => card.Hold());
        IsKeyboardFocusWithinProperty.Changed.AddClassHandler<NoticeCard>((card, _) => card.Hold());
    }

    /// <summary>Initializes a new instance of the <see cref="NoticeCard"/> class.</summary>
    /// <param name="notice">What it says.</param>
    /// <param name="time">Clock of its lifetime.</param>
    public NoticeCard(Notice notice, TimeProvider time)
    {
        ArgumentNullException.ThrowIfNull(notice);
        ArgumentNullException.ThrowIfNull(time);
        Notice = notice;
        _time = time;
        MaxWidth = WidestCard;
        AutomationProperties.SetName(this, notice.Message.Length == 0 ? notice.Title : $"{notice.Title}. {notice.Message}");

        _moon = new MoonPhase { Severity = notice.Severity, VerticalAlignment = VerticalAlignment.Top, RenderTransform = _moonShift };
        TextBlock title = UiVisuals.Styled(new TextBlock { Text = notice.Title, FontWeight = FontWeight.SemiBold }, "Blocker.Text.Body");
        TextBlock message = UiVisuals.Styled(new TextBlock { Text = notice.Message, Margin = new Thickness(0, 2, 0, 0), IsVisible = notice.Message.Length > 0 }, "Blocker.Text.Subtitle");
        _text = new StackPanel { Margin = new Thickness(12, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, RenderTransform = _textShift, Children = { title, message } };
        Button close = UiVisuals.Styled(new Button { Focusable = true, Margin = new Thickness(10, -2, -2, 0), VerticalAlignment = VerticalAlignment.Top }, "Blocker.Snackbar.CloseButton");
        AutomationProperties.SetName(close, "Dismiss");
        close.Click += (_, _) => Dismiss();

        Grid row = new() { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto,Auto"), Margin = new Thickness(Inset), Children = { _moon, _text, close } };
        Grid.SetColumn(_text, 1);
        Grid.SetColumn(close, 3);
        if (notice.ShowsCountdown)
        {
            _countdownText = new RollingText { Text = Written(notice.Lifetime), Margin = new Thickness(12, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            UiVisuals.BindResource(_countdownText, RollingText.TextStyleProperty, "Blocker.Text.Code");
            AutomationProperties.SetName(_countdownText, "Time until blocking resumes");
            Grid.SetColumn(_countdownText, 2);
            row.Children.Add(_countdownText);
        }

        _pane = new Border { BorderThickness = new Thickness(1), ClipToBounds = true, Child = new Panel { Children = { _halo, row } } };
        _shadow = new Border { IsHitTestVisible = false, RenderTransform = _shift };
        UiVisuals.BindResource(_pane, Border.BackgroundProperty, "Blocker.Glass.Paper");
        UiVisuals.BindResource(_pane, Border.BorderBrushProperty, "Blocker.Glass.Rim");
        UiVisuals.BindResource(_pane, Border.CornerRadiusProperty, "Blocker.Radius.Menu");
        UiVisuals.BindResource(_shadow, Border.CornerRadiusProperty, "Blocker.Radius.Menu");
        UiVisuals.BindResource(this, FloatProperty, "Blocker.Shadow.Float");
        Glass.SetMaterial(_pane, GlassMaterial.Paper);

        _aboveWater = new Panel { Children = { new Panel { RenderTransform = _shift, Children = { _pane } } } };
        _scene = new Panel { Children = { _water, _shadow, _aboveWater } };
        Child = _scene;
    }

    /// <summary>Raised once on the UI thread when its time is over or the user dismissed it; the owner then calls <see cref="LeaveAsync"/>.</summary>
    public event EventHandler? Finished;

    /// <summary>Gets what it says.</summary>
    public Notice Notice { get; }

    /// <summary>Gets or sets whether its lifetime stands still, for example while the pointer is over the deck.</summary>
    public bool IsHeld
    {
        get => _isHeld;
        set
        {
            _isHeld = value;
            Hold();
        }
    }

    /// <summary>Plays its arrival and starts its lifetime; call it once after it was added to the visual tree.</summary>
    /// <returns>A task that completes when it rests.</returns>
    public Task ArriveAsync()
    {
        if (_countdown is not null || _finished || _leaving is not null)
        {
            return Task.CompletedTask;
        }

        Live();
        if (!Motion.Enabled)
        {
            return Task.CompletedTask;
        }

        UpdateLayout();
        _water.Reflect(_pane);
        SetValue(SurfaceProperty, 0);
        _ = Motion.Follow(this, SurfaceProperty, 1, Surfacing);
        _ = Motion.Tween(_water, NoticeWater.WakeProperty, 0, 1, TimeSpan.FromMilliseconds(460), t => t, hold: true);
        _ = Motion.Animate(_moon, OpacityProperty, 0, 1, Motion.Fast, hold: true, delay: TimeSpan.FromMilliseconds(90));
        _ = Motion.Sprung(_moonShift, TranslateTransform.YProperty, 22, 0, Motion.Turn, hold: true, delay: TimeSpan.FromMilliseconds(90));
        _ = Motion.Animate(_text, OpacityProperty, 0, 1, Motion.Emphasis, hold: true, delay: TimeSpan.FromMilliseconds(60));
        Task text = Motion.Sprung(_textShift, TranslateTransform.YProperty, 10, 0, Motion.Turn, hold: true, delay: TimeSpan.FromMilliseconds(130));
        Task light = Motion.Tween(_moon, MoonPhase.LightProperty, 0, 1, Motion.Entrance, Motion.EaseInOut, hold: true, delay: TimeSpan.FromMilliseconds(190));
        Task halo = Notice.IsMilestone
            ? Motion.Tween(_halo, NoticeHalo.ProgressProperty, 0, 1, TimeSpan.FromMilliseconds(800), t => 1 - ((1 - t) * (1 - t)), hold: true, delay: TimeSpan.FromMilliseconds(300))
            : Task.CompletedTask;
        return Task.WhenAll(text, light, halo);
    }

    // Starts the lifetime without an arrival, for a card that takes the place of an identical one.
    internal void Rest()
    {
        if (_countdown is null && !_finished && _leaving is null)
        {
            Live();
        }
    }

    /// <summary>Plays its departure, also when it is still arriving; the owner removes it afterwards.</summary>
    /// <returns>A task that completes when it can no longer be seen.</returns>
    public Task LeaveAsync() => _leaving ??= SinkAsync();

    /// <summary>Ends its life at once, as the close button does.</summary>
    public void Dismiss()
    {
        if (_finished || _leaving is not null)
        {
            return;
        }

        Die();
        Finished?.Invoke(this, EventArgs.Empty);
    }

    /// <inheritdoc />
    protected override Size MeasureOverride(Size availableSize)
    {
        Size size = base.MeasureOverride(availableSize);
        return double.IsFinite(availableSize.Width) ? size.WithWidth(availableSize.Width) : size;
    }

    private static string Written(TimeSpan left)
    {
        int seconds = (int)Math.Ceiling(left.TotalSeconds);
        return string.Create(CultureInfo.InvariantCulture, $"{seconds / 60}:{seconds % 60:00}");
    }

    private void Live()
    {
        TimeSpan step = Notice.ShowsCountdown
            ? CountdownStep
            : TimeSpan.FromMilliseconds(Math.Clamp(Notice.Lifetime.TotalMilliseconds / MoonSteps, 33, 500));
        _countdown = new PausableCountdown(_time, Notice.Lifetime, () => Dispatcher.UIThread.Post(Dismiss));
        _wane = _time.CreateTimer(_ => Dispatcher.UIThread.Post(Wane), null, step, step);
        Hold();
    }

    private void Die()
    {
        Wane();
        _finished = true;
        _countdown?.Dispose();
        _wane?.Dispose();
    }

    private void Hold()
    {
        if (_countdown is { } countdown && !_finished)
        {
            // A countdown tells the real time left, so nothing holds it.
            countdown.Paused = !Notice.ShowsCountdown && (IsHeld || IsPointerOver || IsKeyboardFocusWithin);
            Wane();
        }
    }

    private void Wane()
    {
        if (_countdown is not { } countdown || _finished)
        {
            return;
        }

        TimeSpan left = countdown.Remaining;
        _moon.Phase = left / Notice.Lifetime;
        if (_countdownText is not null)
        {
            _countdownText.Text = Written(left);
        }
    }

    private async Task SinkAsync()
    {
        Die();
        IsHitTestVisible = false;
        if (Motion.Enabled && GetValue(SurfaceProperty) == 1)
        {
            _water.Reflect(_pane);
        }

        _ = Motion.Follow(this, SurfaceProperty, 0, Sinking);
        _ = Motion.Animate(_moon, MoonPhase.LightProperty, _moon.Light, 0, Motion.Exit, hold: true);
        _ = Motion.Follow(_moonShift, TranslateTransform.YProperty, 16, Sinking);
        await Motion.Animate(_scene, OpacityProperty, _scene.Opacity, 0, SinkTime, leaving: true, hold: true);
        Motion.Stop(this, SurfaceProperty);
        _water.Reflect(null);
    }

    private void Float()
    {
        double surface = GetValue(SurfaceProperty);
        bool afloat = surface == 1;
        double line = Bounds.Height + NoticeWater.Gap;
        _shift.Y = (1 - surface) * line;
        _shadow.Opacity = Math.Clamp((surface - 0.6) / 0.4, 0, 1);
        _aboveWater.Clip = afloat ? null : new RectangleGeometry(new Rect(-Bleed, -Bleed, Bounds.Width + (2 * Bleed), line + Bleed));
        _water.Rise(surface);
        if (afloat)
        {
            _water.Reflect(null);
        }
    }

    private void CastShadow()
    {
        BoxShadow[] shadows = [.. GetValue(FloatProperty)];
        _pane.BoxShadow = Join(shadows.Where(shadow => shadow.IsInset));
        _shadow.BoxShadow = Join(shadows.Where(shadow => !shadow.IsInset));
    }

    private static BoxShadows Join(IEnumerable<BoxShadow> shadows)
    {
        BoxShadow[] all = [.. shadows];
        return all.Length == 0 ? default : new BoxShadows(all[0], all[1..]);
    }
}
