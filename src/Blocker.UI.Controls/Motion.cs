using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Blocker.UI.Controls;

/// <summary>
/// The motion language of the app: a few durations, three easing curves and some limits. Every animation uses these instead of its own
/// numbers, so the interface moves consistently: quick fades for hover and press, a long-tailed ease-out for effects (opacity, colour),
/// the Expressive spring for spatial change (position, scale, size, shape) with one overshoot of at most four percent, an ease-in for
/// things that leave and an ease-in-out for a view that turns in place. When Windows has animations switched off every
/// duration collapses to zero. The same durations exist as <c>Blocker.Motion.*</c> resources for XAML storyboards.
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
    public static readonly DependencyProperty BusyProperty = DependencyProperty.RegisterAttached(
        "Busy", typeof(bool), typeof(Motion), new PropertyMetadata(false, OnBusyChanged));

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

    /// <summary>
    /// Gets whether Windows allows animations (Settings, Accessibility, Visual effects, Animation effects) and the app is not shown
    /// over Remote Desktop, where frames arrive late and motion only delays the user.
    /// </summary>
    public static bool Enabled => SystemParameters.ClientAreaAnimation && !SystemParameters.IsRemoteSession;

    /// <summary>How long the child at <paramref name="index"/> waits before it arrives; later children share the capped delay.</summary>
    /// <param name="index">Zero-based position among the siblings.</param>
    /// <returns>The delay, never more than <see cref="StaggerCap"/>.</returns>
    public static TimeSpan StaggerDelay(int index) => TimeSpan.FromTicks(Math.Min(StaggerStep.Ticks * Math.Max(index, 0), StaggerCap.Ticks));

    /// <summary>How much longer a skeleton shown for <paramref name="shownFor"/> must stay.</summary>
    /// <param name="shownFor">Time it has been visible.</param>
    /// <returns>The remaining time, zero once <see cref="SkeletonMinimum"/> has passed.</returns>
    public static TimeSpan SkeletonHold(TimeSpan shownFor) => TimeSpan.FromTicks(Math.Max(SkeletonMinimum.Ticks - shownFor.Ticks, 0));

    /// <summary>How long the child at <paramref name="index"/> waits before its entrance; the ninth and later share the eighth's delay.</summary>
    /// <param name="index">Zero-based position among the siblings.</param>
    /// <returns>The delay.</returns>
    public static TimeSpan EntranceDelay(int index) => EntranceStep * Math.Clamp(index, 0, EntranceStaggerLimit - 1);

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

    /// <summary>Creates a double animation with the app's easing; durations are scaled by <see cref="Scaled"/>.</summary>
    /// <param name="from">Start value.</param>
    /// <param name="to">End value.</param>
    /// <param name="duration">One of the shared durations.</param>
    /// <param name="leaving">Whether the element is leaving (ease-in) rather than arriving or moving (ease-out).</param>
    /// <param name="hold">Whether the end value stays after the animation instead of falling back to the base value.</param>
    /// <returns>The animation.</returns>
    public static DoubleAnimation Animate(double from, double to, TimeSpan duration, bool leaving = false, bool hold = false) => new(from, to, Scaled(duration))
    {
        EasingFunction = leaving ? new CubicEase { EasingMode = EasingMode.EaseIn } : new QuinticEase { EasingMode = EasingMode.EaseOut },
        FillBehavior = hold ? FillBehavior.HoldEnd : FillBehavior.Stop,
    };

    /// <summary>Creates a double animation for a spatial property (translate, scale, size) that moves with the <see cref="Spring"/>.</summary>
    /// <param name="from">Start value.</param>
    /// <param name="to">End value.</param>
    /// <param name="duration">One of the shared durations.</param>
    /// <param name="hold">Whether the end value stays after the animation instead of falling back to the base value.</param>
    /// <returns>The animation.</returns>
    public static DoubleAnimation Sprung(double from, double to, TimeSpan duration, bool hold = false) => new(from, to, Scaled(duration))
    {
        EasingFunction = new SpringEase(),
        FillBehavior = hold ? FillBehavior.HoldEnd : FillBehavior.Stop,
    };

    /// <summary>
    /// Lets an element arrive: it fades in while rising <paramref name="rise"/> DIPs into place over <see cref="Entrance"/>. Replaces the
    /// element's render transform; nothing happens when Windows has animations switched off.
    /// </summary>
    /// <param name="element">A page, panel or freshly loaded content.</param>
    /// <param name="rise">Distance it travels upwards; <see cref="ContentOffset"/> by default.</param>
    /// <param name="fromOpacity">Opacity it starts from; fully transparent by default.</param>
    /// <param name="delay">Wait before it starts; the element shows <paramref name="fromOpacity"/> meanwhile.</param>
    public static void Enter(UIElement element, double rise = ContentOffset, double fromOpacity = 0, TimeSpan delay = default)
    {
        if (!Enabled)
        {
            return;
        }

        var shift = new TranslateTransform();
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
    public static void Rise(UIElement element, TranslateTransform shift, double rise, double fromOpacity, TimeSpan delay)
    {
        if (!Enabled)
        {
            return;
        }

        shift.Y = delay > TimeSpan.Zero ? rise : 0;
        DoubleAnimation fade = Animate(fromOpacity, 1, Entrance, hold: true);
        DoubleAnimation lift = Sprung(rise, 0, Entrance, hold: true);
        fade.BeginTime = delay;
        lift.BeginTime = delay;
        object restingOpacity = element.ReadLocalValue(UIElement.OpacityProperty);
        fade.Completed += (_, _) =>
        {
            element.BeginAnimation(UIElement.OpacityProperty, null);
            RestoreOpacity(element, restingOpacity);
            shift.BeginAnimation(TranslateTransform.YProperty, null);
            shift.Y = 0;
        };
        if (delay > TimeSpan.Zero)
        {
            element.Opacity = fromOpacity;
        }

        element.BeginAnimation(UIElement.OpacityProperty, fade);
        shift.BeginAnimation(TranslateTransform.YProperty, lift);
    }

    // The waiting opacity of a delayed arrival is a local value; once the element has arrived it gets back the value it had before.
    private static void RestoreOpacity(UIElement element, object restingOpacity)
    {
        if (restingOpacity == DependencyProperty.UnsetValue)
        {
            element.ClearValue(UIElement.OpacityProperty);
        }
        else
        {
            element.SetValue(UIElement.OpacityProperty, restingOpacity);
        }
    }

    /// <summary>Lets a page arrive at once: it rises into place from <see cref="PageFloor"/>.</summary>
    /// <param name="page">The page that was just navigated to.</param>
    public static void EnterPage(UIElement page) => Enter(page, ContentOffset, PageFloor);

    /// <summary>Lets the children of a container arrive one after another, each delayed by <see cref="StaggerDelay"/>.</summary>
    /// <param name="children">The siblings, in reading order.</param>
    /// <param name="rise">Distance each travels upwards.</param>
    /// <param name="fromOpacity">Opacity each waits and starts at; <see cref="PageFloor"/> by default so a page never shows an empty frame.</param>
    public static void EnterStaggered(IReadOnlyList<UIElement> children, double rise = ContentOffset, double fromOpacity = PageFloor)
    {
        for (int i = 0; i < children.Count; i++)
        {
            Enter(children[i], rise, fromOpacity, StaggerDelay(i));
        }
    }

    /// <summary>Gets whether <paramref name="element"/> shows as busy.</summary>
    /// <param name="element">The element.</param>
    /// <returns>The value of the attached property.</returns>
    public static bool GetBusy(DependencyObject element) => (bool)element.GetValue(BusyProperty);

    /// <summary>Sets whether <paramref name="element"/> shows as busy.</summary>
    /// <param name="element">The element.</param>
    /// <param name="value">Whether it is being refreshed.</param>
    public static void SetBusy(DependencyObject element, bool value) => element.SetValue(BusyProperty, value);

    private static void OnBusyChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not UIElement element)
        {
            return;
        }

        if ((bool)e.NewValue)
        {
            element.BeginAnimation(UIElement.OpacityProperty, Animate(element.Opacity, BusyOpacity, Normal, hold: true));
        }
        else if (Enabled)
        {
            element.BeginAnimation(UIElement.OpacityProperty, Animate(element.Opacity, 1, Normal));
        }
        else
        {
            element.BeginAnimation(UIElement.OpacityProperty, null);
        }
    }

    /// <summary>
    /// Writes the shared timings into the <c>Blocker.Motion.*</c> resources of a dictionary tree (zero when Windows has animations
    /// switched off). Call once at startup, before any page that uses them is created.
    /// </summary>
    /// <param name="resources">The application resources.</param>
    public static void Apply(ResourceDictionary resources)
    {
        Dictionary<string, TimeSpan> durations = new()
        {
            ["Fast"] = Fast,
            ["Normal"] = Normal,
            ["Emphasis"] = Emphasis,
            ["Exit"] = Exit,
            ["Press"] = Press,
        };
        foreach ((string name, TimeSpan duration) in durations)
        {
            Set(resources, ResourcePrefix + name, new Duration(Scaled(duration)));
        }

        Set(resources, ResourcePrefix + "TickDelay", Scaled(TickDelay));
        Set(resources, ResourcePrefix + "PanelOffset", Enabled ? PanelOffset : 0d);
        Set(resources, ResourcePrefix + "FlyoutOffset", Enabled ? FlyoutOffset : 0d);
        Set(resources, ResourcePrefix + "ContentOffset", Enabled ? ContentOffset : 0d);
        Set(resources, ResourcePrefix + "PressScale", Enabled ? PressScale : 1d);
        Set(resources, ResourcePrefix + "DialogScale", Enabled ? DialogScale : 1d);
        Set(resources, ResourcePrefix + "MenuUnfoldScale", Enabled ? MenuUnfoldScale : 1d);
    }

    private static void Set(ResourceDictionary resources, string key, object value)
    {
        if (resources.Contains(key))
        {
            resources[key] = value;
        }

        foreach (ResourceDictionary merged in resources.MergedDictionaries)
        {
            Set(merged, key, value);
        }
    }
}
