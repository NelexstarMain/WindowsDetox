using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Blocker.UI.Controls;

namespace Blocker.UI.Behaviors;

/// <summary>
/// Shows and hides an element the way the lake does: bound instead of <c>IsVisible</c>, it lets the element surface (a short rise and a
/// fade with one small bob) and sink before it goes. A change of mind halfway bends the movement. Elements that are not on screen yet,
/// and every element when Windows has animations switched off, change at once.
/// </summary>
internal static class Surfacing
{
    public const double Depth = 10;

    public static readonly AttachedProperty<bool?> IsShownProperty =
        AvaloniaProperty.RegisterAttached<Control, bool?>("IsShown", typeof(Surfacing));

    /// <summary>Whether leaving is animated; off where the next element must take the place at once, as with alternatives in a stack.</summary>
    public static readonly AttachedProperty<bool> SinksProperty =
        AvaloniaProperty.RegisterAttached<Control, bool>("Sinks", typeof(Surfacing), true);

    private static readonly AttachedProperty<State?> StateProperty =
        AvaloniaProperty.RegisterAttached<Control, State?>("State", typeof(Surfacing));

    static Surfacing() => IsShownProperty.Changed.AddClassHandler<Control>((element, e) => Set(element, e.GetNewValue<bool?>() ?? true));

    public static bool? GetIsShown(Control element) => element.GetValue(IsShownProperty);

    public static void SetIsShown(Control element, bool? value) => element.SetValue(IsShownProperty, value);

    public static bool GetSinks(Control element) => element.GetValue(SinksProperty);

    public static void SetSinks(Control element, bool value) => element.SetValue(SinksProperty, value);

    private static void Set(Control element, bool shown)
    {
        State state = element.GetValue(StateProperty) ?? new State(element);
        element.SetValue(StateProperty, state);
        state.Hiding = !shown;
        if (!Motion.Enabled || !element.IsLoaded || (!shown && (!GetSinks(element) || !element.IsEffectivelyVisible)))
        {
            state.Rest(shown);
        }
        else if (shown)
        {
            state.Surface();
        }
        else if (element.IsVisible)
        {
            state.Sink();
        }
    }

    // The fade is a property of its own, so that hiding once it is over happens on the frame clock and never on another thread.
    private sealed class State(Control element) : AvaloniaObject
    {
        private static readonly StyledProperty<double> LevelProperty = AvaloniaProperty.Register<State, double>("Level", 1);

        private readonly double _opacity = element.Opacity;
        private readonly bool _hitTest = element.IsHitTestVisible;
        private readonly TranslateTransform _shift = new();

        public bool Hiding { get; set; }

        public void Surface()
        {
            element.IsHitTestVisible = _hitTest;
            element.RenderTransform = _shift;
            if (!element.IsVisible)
            {
                Motion.Stop(_shift, TranslateTransform.YProperty);
                _shift.Y = Depth;
                Motion.Stop(this, LevelProperty);
                SetValue(LevelProperty, 0);
                element.Opacity = 0;
                element.IsVisible = true;
            }

            _ = Motion.Animate(this, LevelProperty, GetValue(LevelProperty), 1, Motion.Emphasis, hold: true);
            _ = Motion.Follow(_shift, TranslateTransform.YProperty, 0, MotionSpring.Water);
        }

        public void Sink()
        {
            element.IsHitTestVisible = false;
            element.RenderTransform = _shift;
            _ = Motion.Follow(_shift, TranslateTransform.YProperty, Depth, MotionSpring.Snappy);
            _ = Motion.Animate(this, LevelProperty, GetValue(LevelProperty), 0, Motion.Exit, leaving: true, hold: true);
        }

        public void Rest(bool shown)
        {
            Hiding = false;
            Motion.Stop(this, LevelProperty);
            Motion.Stop(_shift, TranslateTransform.YProperty);
            _shift.Y = 0;
            SetValue(LevelProperty, 1);
            element.Opacity = _opacity;
            element.IsHitTestVisible = _hitTest;
            element.IsVisible = shown;
        }

        protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
        {
            base.OnPropertyChanged(change);
            if (change.Property != LevelProperty)
            {
                return;
            }

            double level = GetValue(LevelProperty);
            element.Opacity = _opacity * level;
            if (Hiding && level == 0)
            {
                Rest(shown: false);
            }
        }
    }
}
