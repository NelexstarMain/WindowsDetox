using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;

namespace Blocker.UI.Controls;

/// <summary>
/// Text for numbers that change: each digit that differs slides by about a quarter of its height (at least <see cref="RollDistance"/>) while it cross-fades with its
/// replacement, up when the number grows and down when it shrinks, the rightmost first; digits that stay do not move and characters are
/// matched from the right. A value that changes about once a second ticks over half the distance. Every character is a text block
/// drawn with <see cref="TextStyle"/>. Long text is shown as one trimmed text block. Without animations, or while not shown, the text just changes.
/// </summary>
public sealed class RollingText : Decorator
{
    /// <summary>The least a changed digit travels, in DIPs.</summary>
    public const double RollDistance = 8;

    /// <summary>Longest text that is split into rolling characters.</summary>
    public const int LongestRolling = 12;

    /// <summary>Identifies the <see cref="Text"/> styled property.</summary>
    public static readonly StyledProperty<string> TextProperty =
        AvaloniaProperty.Register<RollingText, string>(nameof(Text), string.Empty);

    /// <summary>Identifies the <see cref="TextStyle"/> styled property.</summary>
    public static readonly StyledProperty<ControlTheme?> TextStyleProperty =
        AvaloniaProperty.Register<RollingText, ControlTheme?>(nameof(TextStyle));

    private static readonly TimeSpan Stagger = TimeSpan.FromMilliseconds(35);
    private static readonly TimeSpan TickingWithin = TimeSpan.FromSeconds(1.5);

    private readonly StackPanel _row = new() { Orientation = Orientation.Horizontal };

    private string _shown = string.Empty;
    private string? _queued;
    private TimeSpan? _rolledAt;
    private int _direction = 1;

    /// <summary>Initializes a new instance of the <see cref="RollingText"/> class.</summary>
    public RollingText()
    {
        Child = _row;
        Loaded += (_, _) => Settle();
    }

    static RollingText()
    {
        TextProperty.Changed.AddClassHandler<RollingText>((text, e) => text.Replace(e.GetNewValue<string>() ?? string.Empty));
        TextStyleProperty.Changed.AddClassHandler<RollingText>((text, _) => text.Rebuild(text._shown));
    }

    /// <summary>Gets or sets the text to show.</summary>
    public string Text
    {
        get => GetValue(TextProperty);
        set => SetValue(TextProperty, value);
    }

    /// <summary>Gets or sets the theme of the text block of each character; it targets <see cref="TextBlock"/>.</summary>
    public ControlTheme? TextStyle
    {
        get => GetValue(TextStyleProperty);
        set => SetValue(TextStyleProperty, value);
    }

    /// <summary>Gets the indexes of the characters that differ between two strings of the same length where a digit is involved; empty when the lengths differ.</summary>
    /// <param name="previous">The text that was shown.</param>
    /// <param name="current">The text that replaces it.</param>
    /// <returns>The indexes that roll.</returns>
    public static IReadOnlyList<int> ChangedDigits(string previous, string current)
    {
        ArgumentNullException.ThrowIfNull(previous);
        ArgumentNullException.ThrowIfNull(current);
        return previous.Length != current.Length
            ? []
            : [.. Enumerable.Range(0, current.Length).Where(i => previous[i] != current[i] && (char.IsDigit(previous[i]) || char.IsDigit(current[i])))];
    }

    /// <summary>Which way the digits travel: 1 when the number in the text grows, -1 when it shrinks.</summary>
    /// <param name="previous">The text that was shown.</param>
    /// <param name="current">The text that replaces it.</param>
    /// <returns>1 or -1.</returns>
    public static int Direction(string previous, string current)
    {
        ArgumentNullException.ThrowIfNull(previous);
        ArgumentNullException.ThrowIfNull(current);
        string before = new([.. previous.Where(char.IsDigit)]);
        string after = new([.. current.Where(char.IsDigit)]);
        int width = Math.Max(before.Length, after.Length);
        return string.CompareOrdinal(after.PadLeft(width, '0'), before.PadLeft(width, '0')) < 0 ? -1 : 1;
    }

    /// <inheritdoc />
    protected override AutomationPeer OnCreateAutomationPeer() => new RollingTextPeer(this);

    private static void Snap(Grid cell)
    {
        while (cell.Children.Count > 1)
        {
            cell.Children.RemoveAt(0);
        }

        Control last = cell.Children[0];
        Motion.Stop(last, Visual.OpacityProperty);
        last.ClearValue(Visual.OpacityProperty);
        last.RenderTransform = null;
    }

    private TextBlock NewBlock(string text)
    {
        TextBlock block = new() { Text = text };
        if (TextStyle is { } theme)
        {
            block.Theme = theme;
        }

        return block;
    }

    private void Replace(string text)
    {
        if (!IsLoaded || !IsEffectivelyVisible)
        {
            _queued = text;
            if (_row.Children.Count == 0)
            {
                Rebuild(text);
            }

            return;
        }

        _queued = null;
        Roll(text);
    }

    private void Settle()
    {
        if (_queued is { } text)
        {
            _queued = null;
            Roll(text);
        }
    }

    private void Roll(string text)
    {
        if (!Motion.Enabled || text.Length > LongestRolling || _shown.Length > LongestRolling || _shown.Length == 0 || _row.Children.Count != _shown.Length
            || !_shown.Any(char.IsDigit) || !text.Any(char.IsDigit))
        {
            Rebuild(text);
            return;
        }

        bool ticking = _rolledAt is { } before && MotionFrames.Now - before < TickingWithin;
        _rolledAt = MotionFrames.Now;

        int direction = Direction(_shown, text);
        _direction = ticking && _shown.Length == 2 && Math.Abs(Number(text) - Number(_shown)) > 30 ? _direction : direction;

        int added = text.Length - _shown.Length;
        for (; added < 0; added++)
        {
            _row.Children.RemoveAt(0);
        }

        for (int i = 0; i < added; i++)
        {
            Grid empty = new();
            empty.Children.Add(NewBlock(string.Empty));
            _row.Children.Insert(i, empty);
        }

        int order = 0;
        for (int i = text.Length - 1; i >= 0; i--)
        {
            Grid cell = (Grid)_row.Children[i];
            TextBlock shown = (TextBlock)cell.Children[^1];
            string glyph = text[i].ToString();
            if (shown.Text == glyph)
            {
                continue;
            }

            (double offset, double opacity) = ((shown.RenderTransform as TranslateTransform)?.Y ?? 0, shown.Opacity);
            Snap(cell);
            if (char.IsDigit(text[i]) || (shown.Text is [var old] && char.IsDigit(old)))
            {
                Swap(cell, shown, glyph, offset, opacity, ticking, ticking ? TimeSpan.Zero : Stagger * order++);
            }
            else
            {
                shown.Text = glyph;
            }
        }

        _shown = text;
    }

    private static int Number(string text) => int.TryParse(text, out int number) ? number : 0;

    private void Swap(Grid cell, TextBlock outgoing, string glyph, double offset, double opacity, bool ticking, TimeSpan delay)
    {
        double travel = Math.Max(RollDistance, outgoing.FontSize * 0.24);
        double distance = _direction * (ticking ? travel / 2 : travel);
        Func<double, double> ease = ticking ? Motion.EaseOut : Motion.Spring;
        TimeSpan duration = ticking ? Motion.Normal : Motion.Emphasis;
        TextBlock incoming = NewBlock(glyph);
        TranslateTransform arrive = new(0, distance);
        TranslateTransform leave = new(0, offset);
        incoming.RenderTransform = arrive;
        incoming.Opacity = 0;
        outgoing.RenderTransform = leave;
        cell.Children.Add(incoming);

        Task fadeOut = Motion.Animate(outgoing, Visual.OpacityProperty, opacity, 0, Motion.Fast, hold: true, delay: delay);
        _ = fadeOut.ContinueWith(
            _ =>
            {
                if (cell.Children.Contains(outgoing) && outgoing.Opacity == 0)
                {
                    cell.Children.Remove(outgoing);
                }
            },
            TaskScheduler.FromCurrentSynchronizationContext());
        _ = Motion.Tween(leave, TranslateTransform.YProperty, offset, -distance, duration, ease, hold: true, delay: delay);
        _ = Motion.Animate(incoming, Visual.OpacityProperty, 0, 1, Motion.Normal, hold: true, delay: delay);
        _ = Motion.Tween(arrive, TranslateTransform.YProperty, distance, 0, duration, ease, hold: true, delay: delay);
    }

    private void Rebuild(string text)
    {
        _row.Children.Clear();
        _shown = text;
        if (text.Length > LongestRolling)
        {
            TextBlock whole = NewBlock(text);
            whole.TextTrimming = TextTrimming.CharacterEllipsis;
            whole.TextWrapping = TextWrapping.NoWrap;
            _row.Children.Add(whole);
            return;
        }

        foreach (char glyph in text)
        {
            Grid cell = new();
            cell.Children.Add(NewBlock(glyph.ToString()));
            _row.Children.Add(cell);
        }
    }

    private sealed class RollingTextPeer(RollingText owner) : ControlAutomationPeer(owner)
    {
        protected override string GetClassNameCore() => nameof(RollingText);

        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Text;

        protected override string? GetNameCore() => ((RollingText)Owner).Text;
    }
}
