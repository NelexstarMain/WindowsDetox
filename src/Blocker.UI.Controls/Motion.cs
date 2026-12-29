using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Media;

namespace Blocker.UI.Controls;

/// <summary>
/// The motion language of the app: a few durations, three easing curves and some limits. Every animation uses these instead of its own
/// numbers, so the interface moves consistently: quick fades for hover and press, a long-tailed ease-out for effects (opacity, colour),
/// the Expressive spring for spatial change (position, scale, size, shape) with one overshoot of at most four percent, an ease-in for
/// things that leave and an ease-in-out for a view that turns in place. When Windows has animations switched off every
/// duration collapses to zero. The same durations exist as <c>Blocker.Motion.*</c> resources for XAML transitions.
/// </summary>
public static class Motion
{
    /// <summary>Hover and press feedback, the lift of a dragged widget.</summary>
    public static readonly TimeSpan Fast = TimeSpan.FromMilliseconds(120);

    /// <summary>Layout changes (reflow, resize snaps) and small appearing elements.</summary>
    public static readonly TimeSpan Normal = TimeSpan.FromMilliseconds(180);

    /// <summary>A panel or page entering.</summary>
    public static readonly TimeSpan Emphasis = TimeSpan.FromMilliseconds(240);

    /// <summary>Anything leaving; shorter than it took to enter.</summary>
    public static readonly TimeSpan Exit = TimeSpan.FromMilliseconds(160);

    /// <summary>A scene turning in place by a quarter (Forest's turn buttons).</summary>
    public static readonly TimeSpan Turn = TimeSpan.FromMilliseconds(320);

    /// <summary>A page, panel or dialog arriving with the spring.</summary>
    public static readonly TimeSpan Entrance = TimeSpan.FromMilliseconds(280);

    /// <summary>Delay between two neighbouring panels or widgets arriving.</summary>
    public static readonly TimeSpan EntranceStep = TimeSpan.FromMilliseconds(30);

    /// <summary>Most children of one container that are staggered; later ones arrive with the last.</summary>
    public const int EntranceStaggerLimit = 8;

    /// <summary>Scale a pressed button sinks to.</summary>
    public const double PressScale = 0.96;

    /// <summary>Scale a dialog grows from while it fades in.</summary>
    public const double DialogGrowScale = 0.92;

    /// <summary>Height scale a menu or popup unfolds from.</summary>
    public const double MenuUnfoldScale = 0.9;

    /// <summary>Peak of the spring in progress units: the largest value it reaches before settling at one.</summary>
    public const double SpringPeak = 1.037;

    /// <summary>Scale a dialog card grows from while it fades in.</summary>
    public const double DialogScale = 0.96;

    /// <summary>Distance in DIPs a page or freshly loaded plugin content rises while it fades in.</summary>
    public const double ContentOffset = 16;

    /// <summary>Opacity content dims to while it is being refreshed (<see cref="BusyProperty"/>).</summary>
    public const double BusyOpacity = 0.45;

    /// <summary>
    /// Identifies the <c>Motion.Busy</c> attached property: while it is <see langword="true"/> the element dims to
    /// <see cref="BusyOpacity"/>; when it turns <see langword="false"/> the element fades back in without moving, so content
    /// that was just reloaded (a fresh app scan) settles instead of popping in; the rise belongs to the first arrival only.
    /// </summary>
    public static readonly AttachedProperty<bool> BusyProperty =
        AvaloniaProperty.RegisterAttached<Control, bool>("Busy", typeof(Motion));

    /// <summary>Opacity an incoming page starts from, so a page change never shows an empty frame.</summary>
    public const double PageFloor = 0.3;

    /// <summary>Delay between two neighbouring children arriving.</summary>
    public static readonly TimeSpan StaggerStep = TimeSpan.FromMilliseconds(28);

    /// <summary>Largest total delay a child arrives with.</summary>
    public static readonly TimeSpan StaggerCap = StaggerStep * 7;

    /// <summary>Shortest time a loading skeleton stays on screen, so it never flashes.</summary>
    public static readonly TimeSpan SkeletonMinimum = TimeSpan.FromMilliseconds(250);

    /// <summary>Largest scale a lifted widget grows to.</summary>
    public const double LiftScale = 1.03;

    /// <summary>Distance in DIPs a side panel slides while it fades in or out.</summary>
    public const double PanelOffset = 20;

    /// <summary>Distance in DIPs a flyout slides while it fades in or out.</summary>
    public const double FlyoutOffset = 8;

    /// <summary>Opacity the dimmed backdrop of a panel fades to.</summary>
    public const double ScrimOpacity = 0.2;

    /// <summary>How long a control takes to sink when pressed; the release uses <see cref="Exit"/>.</summary>
    public static readonly TimeSpan Press = TimeSpan.FromMilliseconds(60);

    /// <summary>How long a checkbox tick waits for its box to fill before it draws.</summary>
    public static readonly TimeSpan TickDelay = TimeSpan.FromMilliseconds(60);

    private const string ResourcePrefix = "Blocker.Motion.";

    /// <summary>Gets or sets a value that replaces what Windows says about animations, for tests and the render tool; <see langword="null"/> asks Windows.</summary>
    public static bool? Override { get; set; }

    /// <summary>
    /// Gets whether Windows allows animations (Settings, Accessibility, Visual effects, Animation effects) and the app is not shown
    /// over Remote Desktop, where frames arrive late and motion only delays the user. Always <see langword="true"/> outside Windows.
    /// </summary>
    public static bool Enabled => Override ?? (!OperatingSystem.IsWindows() || (AnimationSettings.ClientAreaAnimation && !AnimationSettings.IsRemoteSession));

    /// <summary>The ease-out curve as an Avalonia easing, for transitions and animations; the same shape as <see cref="EaseOut(double)"/>.</summary>
    public static Easing OutEasing { get; } = new QuinticEaseOut();

    /// <summary>The ease-in curve as an Avalonia easing; the same shape as <see cref="EaseIn(double)"/>.</summary>
    public static Easing InEasing { get; } = new CubicEaseIn();

    /// <summary>The ease-in-out curve as an Avalonia easing; the same shape as <see cref="EaseInOut(double)"/>.</summary>
    public static Easing InOutEasing { get; } = new CubicEaseInOut();

    /// <summary>The Expressive spring as an Avalonia easing, for transitions and animations of spatial properties; the same shape as <see cref="Spring(double)"/>.</summary>
    public static Easing SpringEasing { get; } = new SpringEase();

    private static readonly ConditionalWeakTable<AvaloniaObject, Dictionary<AvaloniaProperty, Run>> Runs = new();

    static Motion() => BusyProperty.Changed.AddClassHandler<Control>((element, e) => OnBusyChanged(element, e.GetNewValue<bool>()));

    /// <summary>How long the child at <paramref name="index"/> waits before it arrives; later children share the capped delay.</summary>
    /// <param name="index">Zero-based position among the siblings.</param>
    /// <returns>The delay, never more than <see cref="StaggerCap"/>.</returns>
    public static TimeSpan StaggerDelay(int index) => TimeSpan.FromTicks(Math.Min(StaggerStep.Ticks * Math.Max(index, 0), StaggerCap.Ticks));

    /// <summary>How long the child at <paramref name="index"/> waits before its entrance; the ninth and later share the eighth's delay.</summary>
    /// <param name="index">Zero-based position among the siblings.</param>
    /// <returns>The delay.</returns>
    public static TimeSpan EntranceDelay(int index) => EntranceStep * Math.Clamp(index, 0, EntranceStaggerLimit - 1);

    /// <summary>How much longer a skeleton shown for <paramref name="shownFor"/> must stay.</summary>
    /// <param name="shownFor">Time it has been visible.</param>
    /// <returns>The remaining time, zero once <see cref="SkeletonMinimum"/> has passed.</returns>
    public static TimeSpan SkeletonHold(TimeSpan shownFor) => TimeSpan.FromTicks(Math.Max(SkeletonMinimum.Ticks - shownFor.Ticks, 0));

    /// <summary>Gets a duration, or zero when animations are switched off.</summary>
    /// <param name="duration">The duration.</param>
    /// <returns><paramref name="duration"/> or <see cref="TimeSpan.Zero"/>.</returns>
    public static TimeSpan Scaled(TimeSpan duration) => Enabled ? duration : TimeSpan.Zero;

    /// <summary>Quintic ease-out: a quick start and a long, soft landing. Used for everything that appears or moves.</summary>
    /// <param name="t">Linear progress from 0 to 1.</param>
    /// <returns>Eased progress from 0 to 1.</returns>
    public static double EaseOut(double t)
    {
        double rest = 1 - Math.Clamp(t, 0, 1);
        return 1 - (rest * rest * rest * rest * rest);
    }

    /// <summary>
    /// The Expressive spring: a decelerating curve that overshoots once by under four percent and settles exactly at one. Used for
    /// everything spatial (translate, scale, size, shape).
    /// </summary>
    /// <param name="t">Linear progress from 0 to 1.</param>
    /// <returns>Sprung progress, reaching <see cref="SpringPeak"/> at most.</returns>
    public static double Spring(double t)
    {
        double behind = Math.Clamp(t, 0, 1) - 1;
        return 1 + (2 * behind * behind * behind) + (behind * behind);
    }

    /// <summary>Cubic ease-in-out: gentle start and stop. Used for a view that turns in place.</summary>
    /// <param name="t">Linear progress from 0 to 1.</param>
    /// <returns>Eased progress from 0 to 1.</returns>
    public static double EaseInOut(double t)
    {
        double clamped = Math.Clamp(t, 0, 1);
        return clamped < 0.5 ? 4 * clamped * clamped * clamped : 1 - (Math.Pow(2 - (2 * clamped), 3) / 2);
    }

    /// <summary>Cubic ease-in: gentle start, fast finish. Used for everything that leaves.</summary>
    /// <param name="t">Linear progress from 0 to 1.</param>
    /// <returns>Eased progress from 0 to 1.</returns>
    public static double EaseIn(double t)
    {
        double clamped = Math.Clamp(t, 0, 1);
        return clamped * clamped * clamped;
    }

    /// <summary>
    /// Drives a double property from <paramref name="from"/> to <paramref name="to"/> with the app's easing, like the WPF
    /// <c>BeginAnimation</c> it replaces: a new animation of the same property cancels the one running; durations are scaled by
    /// <see cref="Scaled"/> and the final value is applied at once when animations are switched off. Call on the UI thread.
    /// </summary>
    /// <param name="target">The element or transform whose property is animated.</param>
    /// <param name="property">The property to animate.</param>
    /// <param name="from">Start value, applied immediately.</param>
    /// <param name="to">End value.</param>
    /// <param name="duration">One of the shared durations.</param>
    /// <param name="leaving">Whether the element is leaving (ease-in) rather than arriving or moving (ease-out).</param>
    /// <param name="hold">Whether the end value stays afterwards instead of the property returning to the value it had before.</param>
    /// <param name="delay">Wait before the motion starts; <paramref name="from"/> shows meanwhile.</param>
    /// <returns>A task that completes when the animation ended or was replaced by another.</returns>
    public static Task Animate(
        AvaloniaObject target,
        AvaloniaProperty<double> property,
        double from,
        double to,
        TimeSpan duration,
        bool leaving = false,
        bool hold = false,
        TimeSpan delay = default) =>
        Tween(target, property, from, to, duration, leaving ? EaseIn : EaseOut, hold, delay);

    /// <summary>
    /// Drives a double property of a spatial change (translate, scale, size) from <paramref name="from"/> to <paramref name="to"/> with the
    /// <see cref="Spring"/>; otherwise like <see cref="Animate"/>.
    /// </summary>
    /// <param name="target">The element or transform whose property is animated.</param>
    /// <param name="property">The property to animate.</param>
    /// <param name="from">Start value, applied immediately.</param>
    /// <param name="to">End value.</param>
    /// <param name="duration">One of the shared durations.</param>
    /// <param name="hold">Whether the end value stays afterwards instead of the property returning to the value it had before.</param>
    /// <param name="delay">Wait before the motion starts; <paramref name="from"/> shows meanwhile.</param>
    /// <returns>A task that completes when the animation ended or was replaced by another.</returns>
    public static Task Sprung(
        AvaloniaObject target,
        AvaloniaProperty<double> property,
        double from,
        double to,
        TimeSpan duration,
        bool hold = false,
        TimeSpan delay = default) =>
        Tween(target, property, from, to, duration, Spring, hold, delay);

    /// <summary>Drives a double property along a curve of the caller's own; otherwise like <see cref="Animate"/>.</summary>
    /// <param name="target">The element or transform whose property is animated.</param>
    /// <param name="property">The property to animate.</param>
    /// <param name="from">Start value, applied immediately.</param>
    /// <param name="to">End value.</param>
    /// <param name="duration">How long it takes.</param>
    /// <param name="ease">Maps linear progress from 0 to 1 to eased progress.</param>
    /// <param name="hold">Whether the end value stays afterwards instead of the property returning to the value it had before.</param>
    /// <param name="delay">Wait before the motion starts; <paramref name="from"/> shows meanwhile.</param>
    /// <returns>A task that completes when the animation ended or was replaced by another.</returns>
    public static Task Tween(
        AvaloniaObject target,
        AvaloniaProperty<double> property,
        double from,
        double to,
        TimeSpan duration,
        Func<double, double> ease,
        bool hold = false,
        TimeSpan delay = default)
    {
        ArgumentNullException.ThrowIfNull(ease);
        Dictionary<AvaloniaProperty, Run> runs = Runs.GetOrCreateValue(target);
        Run? previous = runs.GetValueOrDefault(property);
        previous?.Cancel();
        Run run = new(previous?.RestingValue ?? Capture(target, property));
        runs[property] = run;
        if (!Enabled)
        {
            Finish(target, property, to, hold, run);
            runs.Remove(property);
            return Task.CompletedTask;
        }

        target.SetValue(property, from);
        return Drive(target, property, run, from, to, Scaled(duration), delay, ease, hold);
    }

    /// <summary>
    /// Lets a double property swing to <paramref name="to"/> like a spring, from wherever it is and at the speed it already has. Call it
    /// again at any moment to change the goal; the movement bends towards it instead of starting over. The end value stays.
    /// </summary>
    /// <param name="target">The element or transform whose property is animated.</param>
    /// <param name="property">The property to animate.</param>
    /// <param name="to">The goal.</param>
    /// <param name="spring">How it moves, one of the shared springs.</param>
    /// <returns>A task that completes when it rests or was replaced by another animation.</returns>
    public static Task Follow(AvaloniaObject target, AvaloniaProperty<double> property, double to, MotionSpring spring)
    {
        Dictionary<AvaloniaProperty, Run> runs = Runs.GetOrCreateValue(target);
        Run? previous = runs.GetValueOrDefault(property);
        if (previous?.Goal == to)
        {
            return previous.Done;
        }

        previous?.Cancel();
        double offset = (double)target.GetValue(property)! - to;
        double velocity = previous?.Velocity ?? 0;
        double tolerance = Math.Max(Math.Abs(offset) * 0.001, 0.0005);
        double rest = spring.RestTime(offset, velocity, tolerance);
        if (!Enabled || rest <= 0)
        {
            _ = runs.Remove(property);
            target.SetValue(property, to);
            return Task.CompletedTask;
        }

        Run run = new(new Resting(true, to)) { Goal = to, Velocity = velocity };
        runs[property] = run;
        TimeSpan started = MotionFrames.Now;
        run.Start(now =>
        {
            double seconds = (now - started).TotalSeconds;
            if (seconds >= rest)
            {
                _ = runs.Remove(property);
                target.SetValue(property, to);
                return true;
            }

            (double left, run.Velocity) = spring.At(offset, velocity, seconds);
            target.SetValue(property, to + left);
            return false;
        });
        return run.Done;
    }

    /// <summary>Stops the animation running on <paramref name="property"/>, if any, leaving the value where it is.</summary>
    /// <param name="target">The animated element or transform.</param>
    /// <param name="property">The animated property.</param>
    public static void Stop(AvaloniaObject target, AvaloniaProperty property)
    {
        if (Runs.TryGetValue(target, out Dictionary<AvaloniaProperty, Run>? runs) && runs.Remove(property, out Run? run))
        {
            run.Cancel();
        }
    }

    /// <summary>
    /// Lets an element arrive: it fades in while rising <paramref name="rise"/> DIPs into place over <see cref="Entrance"/>. Replaces the
    /// element's render transform; nothing happens when animations are switched off.
    /// </summary>
    /// <param name="element">A page, panel or freshly loaded content.</param>
    /// <param name="rise">Distance it travels upwards; <see cref="ContentOffset"/> by default.</param>
    /// <param name="fromOpacity">Opacity it starts from; fully transparent by default.</param>
    /// <param name="delay">Wait before it starts; the element shows <paramref name="fromOpacity"/> meanwhile.</param>
    public static void Enter(Control element, double rise = ContentOffset, double fromOpacity = 0, TimeSpan delay = default)
    {
        if (!Enabled)
        {
            return;
        }

        TranslateTransform shift = new();
        element.RenderTransform = shift;
        Rise(element, shift, rise, fromOpacity, delay);
    }

    /// <summary>
    /// Lets an element arrive using a translation it already owns (a widget in the grid keeps its own transforms): it fades in from
    /// <paramref name="fromOpacity"/> while <paramref name="shift"/> sprung from <paramref name="rise"/> DIPs below to rest.
    /// </summary>
    /// <param name="element">The arriving element.</param>
    /// <param name="shift">The translation of the element's render transform.</param>
    /// <param name="rise">Distance it travels upwards.</param>
    /// <param name="fromOpacity">Opacity it starts from.</param>
    /// <param name="delay">Wait before it starts; the element shows <paramref name="fromOpacity"/> meanwhile.</param>
    public static void Rise(Control element, TranslateTransform shift, double rise, double fromOpacity, TimeSpan delay)
    {
        if (!Enabled)
        {
            return;
        }

        shift.Y = delay > TimeSpan.Zero ? rise : 0;
        _ = Animate(element, Visual.OpacityProperty, fromOpacity, 1, Entrance, delay: delay);
        _ = Sprung(shift, TranslateTransform.YProperty, rise, 0, Entrance, hold: true, delay: delay);
    }

    /// <summary>Lets a page arrive at once: it rises into place from <see cref="PageFloor"/>.</summary>
    /// <param name="page">The page that was just navigated to.</param>
    public static void EnterPage(Control page) => Enter(page, ContentOffset, PageFloor);

    /// <summary>Lets the children of a container arrive one after another, each delayed by <see cref="StaggerDelay"/>.</summary>
    /// <param name="children">The siblings, in reading order.</param>
    /// <param name="rise">Distance each travels upwards.</param>
    /// <param name="fromOpacity">Opacity each waits and starts at; <see cref="PageFloor"/> by default so a page never shows an empty frame.</param>
    public static void EnterStaggered(IReadOnlyList<Control> children, double rise = ContentOffset, double fromOpacity = PageFloor)
    {
        for (int i = 0; i < children.Count; i++)
        {
            Enter(children[i], rise, fromOpacity, StaggerDelay(i));
        }
    }

    /// <summary>Gets whether <paramref name="element"/> shows as busy.</summary>
    /// <param name="element">The element.</param>
    /// <returns>The value of the attached property.</returns>
    public static bool GetBusy(AvaloniaObject element) => element.GetValue(BusyProperty);

    /// <summary>Sets whether <paramref name="element"/> shows as busy.</summary>
    /// <param name="element">The element.</param>
    /// <param name="value">Whether it is being refreshed.</param>
    public static void SetBusy(AvaloniaObject element, bool value) => element.SetValue(BusyProperty, value);

    /// <summary>
    /// Writes the shared timings into the <c>Blocker.Motion.*</c> resources of <paramref name="resources"/> (zero when animations are
    /// switched off). Call once at startup, before any page that uses them is created.
    /// </summary>
    /// <param name="resources">The application resources.</param>
    public static void Apply(IResourceDictionary resources)
    {
        Dictionary<string, TimeSpan> durations = new()
        {
            ["Fast"] = Fast,
            ["Normal"] = Normal,
            ["Emphasis"] = Emphasis,
            ["Exit"] = Exit,
            ["Press"] = Press,
            ["TickDelay"] = TickDelay,
        };
        foreach ((string name, TimeSpan duration) in durations)
        {
            resources[ResourcePrefix + name] = Scaled(duration);
        }

        resources[ResourcePrefix + "PanelOffset"] = Enabled ? PanelOffset : 0d;
        resources[ResourcePrefix + "FlyoutOffset"] = Enabled ? FlyoutOffset : 0d;
        resources[ResourcePrefix + "ContentOffset"] = Enabled ? ContentOffset : 0d;
        resources[ResourcePrefix + "PressScale"] = Enabled ? PressScale : 1d;
        resources[ResourcePrefix + "DialogScale"] = Enabled ? DialogScale : 1d;
        resources[ResourcePrefix + "MenuUnfoldScale"] = Enabled ? MenuUnfoldScale : 1d;
    }

    private static void OnBusyChanged(Control element, bool busy)
    {
        if (busy)
        {
            _ = Animate(element, Visual.OpacityProperty, element.Opacity, BusyOpacity, Normal, hold: true);
        }
        else if (Enabled)
        {
            _ = Animate(element, Visual.OpacityProperty, element.Opacity, 1, Normal, hold: true);
        }
        else
        {
            Stop(element, Visual.OpacityProperty);
            element.ClearValue(Visual.OpacityProperty);
        }
    }

    private static Resting Capture(AvaloniaObject target, AvaloniaProperty property) =>
        target.IsSet(property) ? new Resting(true, target.GetValue(property)) : new Resting(false, null);

    private static void Finish(AvaloniaObject target, AvaloniaProperty<double> property, double to, bool hold, Run run)
    {
        if (hold)
        {
            target.SetValue(property, to);
        }
        else if (run.RestingValue.IsSet)
        {
            target.SetValue(property, run.RestingValue.Value);
        }
        else
        {
            target.ClearValue(property);
        }
    }

    private static Task Drive(
        AvaloniaObject target,
        AvaloniaProperty<double> property,
        Run run,
        double from,
        double to,
        TimeSpan duration,
        TimeSpan delay,
        Func<double, double> ease,
        bool hold)
    {
        TimeSpan started = MotionFrames.Now;
        TimeSpan last = started;
        double value = from;
        run.Start(now =>
        {
            TimeSpan elapsed = now - started - delay;
            if (elapsed < TimeSpan.Zero)
            {
                last = now;
                return false;
            }

            double progress = duration <= TimeSpan.Zero ? 1 : Math.Min(elapsed / duration, 1);
            if (progress < 1)
            {
                double next = from + ((to - from) * ease(progress));
                run.Velocity = now > last ? (next - value) / (now - last).TotalSeconds : run.Velocity;
                (value, last) = (next, now);
                target.SetValue(property, next);
                return false;
            }

            if (Runs.TryGetValue(target, out Dictionary<AvaloniaProperty, Run>? runs) && runs.GetValueOrDefault(property) == run)
            {
                _ = runs.Remove(property);
            }

            Finish(target, property, to, hold, run);
            return true;
        });
        return run.Done;
    }

    private readonly record struct Resting(bool IsSet, object? Value);

    private sealed class Run(Resting resting)
    {
        private readonly TaskCompletionSource _done = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private Action<TimeSpan>? _step;

        public Resting RestingValue { get; } = resting;

        public double? Goal { get; init; }

        public double Velocity { get; set; }

        public Task Done => _done.Task;

        public void Start(Func<TimeSpan, bool> step)
        {
            _step = now =>
            {
                if (step(now))
                {
                    Cancel();
                }
            };
            MotionFrames.Add(_step);
        }

        public void Cancel()
        {
            if (_step is { } step)
            {
                MotionFrames.Remove(step);
            }

            _ = _done.TrySetResult();
        }
    }
}

internal static partial class AnimationSettings
{
    private const uint GetClientAreaAnimation = 0x1042;
    private const int RemoteSessionMetric = 0x1000;

    public static bool ClientAreaAnimation => SystemParametersInfo(GetClientAreaAnimation, 0, out int value, 0) == 0 || value != 0;

    public static bool IsRemoteSession => GetSystemMetrics(RemoteSessionMetric) != 0;

    [LibraryImport("user32.dll", EntryPoint = "SystemParametersInfoW")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int SystemParametersInfo(uint action, uint parameter, out int value, uint flags);

    [LibraryImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int GetSystemMetrics(int index);
}
