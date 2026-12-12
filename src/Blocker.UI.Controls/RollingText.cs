using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Blocker.UI.Controls;

/// <summary>
/// Text for numbers that change: when the text is replaced by one of the same length, each digit that differs slides up by
/// <see cref="RollDistance"/> while it cross-fades with its replacement; digits that stay do not move. Every character is a text block
/// drawn with <see cref="TextStyle"/>. Long text is shown as one trimmed text block. Without animations, or while not shown, the text just changes.
/// </summary>
public sealed class RollingText : Decorator
{
    /// <summary>How far a changed digit travels, in DIPs.</summary>
    public const double RollDistance = 8;

    /// <summary>Longest text that is split into rolling characters.</summary>
    public const int LongestRolling = 12;

    /// <summary>Identifies the <see cref="Text"/> dependency property.</summary>
    public static readonly DependencyProperty TextProperty = DependencyProperty.Register(
        nameof(Text), typeof(string), typeof(RollingText), new PropertyMetadata(string.Empty, (d, e) => ((RollingText)d).Replace((string)e.NewValue)));

    /// <summary>Identifies the <see cref="TextStyle"/> dependency property.</summary>
    public static readonly DependencyProperty TextStyleProperty = DependencyProperty.Register(
        nameof(TextStyle), typeof(Style), typeof(RollingText), new PropertyMetadata(null, (d, _) => ((RollingText)d).Rebuild(((RollingText)d)._shown)));

    private readonly StackPanel _row = new() { Orientation = Orientation.Horizontal };

    private string _shown = string.Empty;
    private string? _queued;

    /// <summary>Initializes a new instance of the <see cref="RollingText"/> class.</summary>
    public RollingText()
    {
        Child = _row;
        Loaded += (_, _) => Settle();
    }

    /// <summary>Gets or sets the text to show.</summary>
    public string Text
    {
        get => (string)GetValue(TextProperty);
        set => SetValue(TextProperty, value);
    }

    /// <summary>Gets or sets the style of the text block of each character; it targets <see cref="TextBlock"/>.</summary>
    public Style? TextStyle
    {
        get => (Style?)GetValue(TextStyleProperty);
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

    /// <inheritdoc />
    protected override AutomationPeer OnCreateAutomationPeer() => new RollingTextPeer(this);

    private TextBlock NewBlock(string text)
    {
        var block = new TextBlock { Text = text };
        if (TextStyle is { } style)
        {
            block.Style = style;
        }

        return block;
    }

    private void Replace(string text)
    {
        if (!IsLoaded || !IsVisible)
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
        IReadOnlyList<int> changed = ChangedDigits(_shown, text);
        if (!Motion.Enabled || changed.Count == 0 || _row.Children.Count != text.Length)
        {
            Rebuild(text);
            return;
        }

        for (int i = 0; i < text.Length; i++)
        {
            var cell = (Grid)_row.Children[i];
            Snap(cell);
            var outgoing = (TextBlock)cell.Children[0];
            if (outgoing.Text == text[i].ToString())
            {
                continue;
            }

            if (changed.Contains(i))
            {
                Swap(cell, outgoing, text[i].ToString());
            }
            else
            {
                outgoing.Text = text[i].ToString();
            }
        }

        _shown = text;
    }

    private void Swap(Grid cell, TextBlock outgoing, string glyph)
    {
        TextBlock incoming = NewBlock(glyph);
        var rise = new TranslateTransform(0, RollDistance);
        var leave = new TranslateTransform();
        incoming.RenderTransform = rise;
        incoming.Opacity = 0;
        outgoing.RenderTransform = leave;
        cell.Children.Add(incoming);

        DoubleAnimation fadeOut = Motion.Animate(1, 0, Motion.Normal, hold: true);
        fadeOut.Completed += (_, _) =>
        {
            if (cell.Children.Contains(outgoing))
            {
                cell.Children.Remove(outgoing);
            }
        };
        outgoing.BeginAnimation(OpacityProperty, fadeOut);
        leave.BeginAnimation(TranslateTransform.YProperty, Motion.Sprung(0, -RollDistance, Motion.Normal, hold: true));
        incoming.BeginAnimation(OpacityProperty, Motion.Animate(0, 1, Motion.Normal, hold: true));
        rise.BeginAnimation(TranslateTransform.YProperty, Motion.Sprung(RollDistance, 0, Motion.Normal, hold: true));
    }

    private static void Snap(Grid cell)
    {
        while (cell.Children.Count > 1)
        {
            cell.Children.RemoveAt(0);
        }

        UIElement last = cell.Children[0];
        last.BeginAnimation(OpacityProperty, null);
        last.Opacity = 1;
        last.RenderTransform = Transform.Identity;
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
            var cell = new Grid();
            cell.Children.Add(NewBlock(glyph.ToString()));
            _row.Children.Add(cell);
        }
    }

    private sealed class RollingTextPeer(RollingText owner) : FrameworkElementAutomationPeer(owner)
    {
        protected override string GetClassNameCore() => nameof(RollingText);

        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Text;

        protected override string GetNameCore() => ((RollingText)Owner).Text;
    }
}
