using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;

namespace Blocker.UI.Controls.Notices;

/// <summary>
/// Several notices together, anchored at the bottom right. The newest lies in front; older ones peek out behind it like a deck. A notice
/// that counts down keeps a place of its own below the deck, so nothing ever covers the time left. While the pointer or keyboard focus is inside, the deck fans out into a column and every notice waits to be read.
/// </summary>
public sealed class NoticeDeck : Panel
{
    /// <summary>Width of every notice.</summary>
    public const double CardWidth = NoticeCard.WidestCard;

    private const int PileDepth = 3;
    private const int Capacity = 8;
    private const double Gap = 8;
    private const double Peek = 10;
    private const double Shrink = 0.05;

    private readonly List<Slot> _slots = [];
    private double _room = double.PositiveInfinity;
    private double _reach;

    /// <summary>Initializes a new instance of the <see cref="NoticeDeck"/> class.</summary>
    public NoticeDeck()
    {
        HorizontalAlignment = HorizontalAlignment.Right;
        VerticalAlignment = VerticalAlignment.Bottom;
    }

    /// <summary>Raised when the last notice has left.</summary>
    public event EventHandler? Emptied;

    /// <summary>Gets the notices that are staying, oldest first.</summary>
    public IReadOnlyList<NoticeCard> Cards => [.. Staying().Select(slot => slot.Card)];

    private bool IsFanned => IsPointerOver || IsKeyboardFocusWithin;

    /// <summary>
    /// Puts a notice in front. One with the same title and message as a notice that is still here takes its place instead, with a new
    /// lifetime and a nudge. Call on the UI thread.
    /// </summary>
    /// <param name="notice">What it says.</param>
    /// <param name="time">Clock of its lifetime.</param>
    /// <returns>The card that shows it.</returns>
    public NoticeCard Show(Notice notice, TimeProvider time)
    {
        ArgumentNullException.ThrowIfNull(notice);
        NoticeCard card = new(notice, time);
        AutomationProperties.SetLiveSetting(card, AutomationLiveSetting.Polite);
        card.Finished += OnFinished;

        Slot? same = _slots.Find(slot => !slot.Leaving && slot.Card.Notice.Title == notice.Title && slot.Card.Notice.Message == notice.Message);
        if (same is not null)
        {
            same.Card.Finished -= OnFinished;
            same.Child = card;
            card.Rest();
            Update();
            same.Nudge();
            Ripple(same);
            return card;
        }

        Slot added = new(card);
        _slots.Add(added);
        Children.Add(added);
        Trim();
        Update();
        _ = card.ArriveAsync();
        Ripple(added);
        return card;
    }

    /// <inheritdoc />
    protected override Size MeasureOverride(Size availableSize)
    {
        _room = availableSize.Height;
        foreach (Control child in Children)
        {
            child.Measure(new Size(CardWidth, double.PositiveInfinity));
        }

        double extent = Plan().Where(place => place.Opacity > 0).Select(place => place.Top).DefaultIfEmpty().Max();
        _reach = IsFanned ? Math.Max(_reach, extent) : 0;
        return new Size(CardWidth, Math.Max(extent, _reach));
    }

    /// <inheritdoc />
    protected override Size ArrangeOverride(Size finalSize)
    {
        foreach (Control child in Children)
        {
            double height = child.DesiredSize.Height;
            child.Arrange(new Rect(0, finalSize.Height - height, finalSize.Width, height));
        }

        foreach (Place place in Plan())
        {
            place.Slot.MoveTo(place);
        }

        return finalSize;
    }

    /// <inheritdoc />
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == IsPointerOverProperty || change.Property == IsKeyboardFocusWithinProperty)
        {
            Update();
        }
    }

    private IEnumerable<Slot> Staying() => _slots.Where(slot => !slot.Leaving);

    private IEnumerable<Slot> FrontFirst() => Staying().Reverse().OrderByDescending(slot => slot.Card.Notice.ShowsCountdown);

    // Front first. Top is the distance from the bottom of the deck to the top edge of the card.
    private IEnumerable<Place> Plan()
    {
        bool fanned = IsFanned;
        double top = 0;
        double anchor = 0;
        int depth = 0;
        int behind = 0;
        bool open = true;
        foreach (Slot slot in FrontFirst())
        {
            double height = slot.DesiredSize.Height;
            double next = top + height + (depth > 0 ? Gap : 0);
            if (open || (fanned && behind == 0 && next <= _room - (Peek * (PileDepth - 1))))
            {
                top = next;
                anchor = height;
                yield return new Place(slot, depth, top, 1, 1, 1);
            }
            else
            {
                behind++;
                int step = Math.Min(behind, PileDepth - 1);
                double scale = 1 - (Shrink * step);
                yield return new Place(slot, depth, top + (Peek * step), scale, height > 0 ? Math.Min(scale, anchor / height) : scale, behind < PileDepth ? 1 : 0);
            }

            open = open && slot.Card.Notice.ShowsCountdown;
            depth++;
        }
    }

    private void Update()
    {
        bool fanned = IsFanned;
        Background = fanned ? Brushes.Transparent : null;
        Slot? front = Staying().LastOrDefault(slot => !slot.Card.Notice.ShowsCountdown);
        foreach (Slot slot in Staying())
        {
            bool countsDown = slot.Card.Notice.ShowsCountdown;
            slot.Card.IsHeld = !countsDown && (fanned || slot != front);
            slot.Card.IsHitTestVisible = fanned || countsDown || slot == front;
        }

        InvalidateMeasure();
        InvalidateArrange();
    }

    private void Trim()
    {
        while (Staying().Count() > Capacity && Staying().FirstOrDefault(slot => !slot.Card.Notice.ShowsCountdown) is { } oldest)
        {
            _ = RetireAsync(oldest);
        }
    }

    // The pile dips like a raft when something lands on the water next to it, one card after another.
    private void Ripple(Slot except)
    {
        int depth = 0;
        foreach (Slot slot in FrontFirst().Take(PileDepth))
        {
            if (slot != except)
            {
                slot.Dip(Motion.StaggerStep * depth);
            }

            depth++;
        }
    }

    private void OnFinished(object? sender, EventArgs e)
    {
        if (_slots.Find(slot => slot.Card == sender) is { } finished)
        {
            _ = RetireAsync(finished);
        }
    }

    private async Task RetireAsync(Slot slot)
    {
        if (slot.Leaving)
        {
            return;
        }

        slot.Leaving = true;
        slot.Card.Finished -= OnFinished;
        slot.IsHitTestVisible = false;
        Update();
        await slot.Card.LeaveAsync();
        _ = _slots.Remove(slot);
        _ = Children.Remove(slot);
        Update();
        if (_slots.Count == 0)
        {
            Emptied?.Invoke(this, EventArgs.Empty);
        }
    }

    private readonly record struct Place(Slot Slot, int Depth, double Top, double ScaleX, double ScaleY, double Opacity);

    // The deck moves this wrapper, so it never fights with the card's own arrival and departure.
    private sealed class Slot : Border
    {
        private readonly ScaleTransform _scale = new();
        private readonly ScaleTransform _pulse = new();
        private readonly TranslateTransform _shift = new();
        private readonly TranslateTransform _bob = new();
        private double _opacity;
        private bool _placed;

        public Slot(NoticeCard card)
        {
            Child = card;
            ZIndex = card.Notice.ShowsCountdown ? 1 : 0;
            Background = Brushes.Transparent;
            RenderTransformOrigin = new RelativePoint(0.5, 0, RelativeUnit.Relative);
            RenderTransform = new TransformGroup { Children = { _scale, _pulse, _shift, _bob } };
        }

        public NoticeCard Card => (NoticeCard)Child!;

        public bool Leaving { get; set; }

        public void MoveTo(Place place)
        {
            IsHitTestVisible = place.Opacity > 0;
            KeyboardNavigation.SetTabNavigation(this, place.Opacity > 0 ? KeyboardNavigationMode.Continue : KeyboardNavigationMode.None);
            double y = DesiredSize.Height - place.Top;
            if (!_placed)
            {
                _placed = true;
                _opacity = place.Opacity;
                (_shift.Y, _scale.ScaleX, _scale.ScaleY, Opacity) = (y, place.ScaleX, place.ScaleY, place.Opacity);
                return;
            }

            // Timed fades, not a spring: an opacity that swings past one draws garbage.
            if (_opacity != place.Opacity)
            {
                _opacity = place.Opacity;
                // A card going under the pile stays solid until it is nearly tucked in, so no text ghosts over the page.
                bool hiding = place.Opacity == 0;
                _ = Motion.Animate(this, OpacityProperty, Opacity, place.Opacity, hiding ? Motion.Exit : Motion.Fast, leaving: hiding, hold: true, delay: hiding ? Motion.Normal : default);
            }

            MotionSpring spring = place.Depth switch { 0 => MotionSpring.Snappy, 1 => MotionSpring.Fluid, _ => MotionSpring.Water };
            _ = Motion.Follow(_shift, TranslateTransform.YProperty, y, spring);
            _ = Motion.Follow(_scale, ScaleTransform.ScaleXProperty, place.ScaleX, spring);
            _ = Motion.Follow(_scale, ScaleTransform.ScaleYProperty, place.ScaleY, spring);
        }

        public void Dip(TimeSpan delay)
        {
            if (Motion.Enabled)
            {
                _ = Motion.Tween(_bob, TranslateTransform.YProperty, 0, 4, Motion.Entrance, Swell, delay: delay);
            }
        }

        public void Nudge()
        {
            if (Motion.Enabled)
            {
                _ = Motion.Tween(_pulse, ScaleTransform.ScaleXProperty, 1, 1.05, Motion.Entrance, Swell);
                _ = Motion.Tween(_pulse, ScaleTransform.ScaleYProperty, 1, 1.05, Motion.Entrance, Swell);
            }
        }

        // Out to the goal and back again.
        private static double Swell(double t) => Math.Sin(Math.PI * Math.Clamp(t, 0, 1));
    }
}
