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

    /// <summary>Identifies the <see cref="Text"/> styled property.</summary>
    public static readonly StyledProperty<string> TextProperty =
        AvaloniaProperty.Register<RollingText, string>(nameof(Text), string.Empty);

    /// <summary>Identifies the <see cref="TextStyle"/> styled property.</summary>
    public static readonly StyledProperty<ControlTheme?> TextStyleProperty =
        AvaloniaProperty.Register<RollingText, ControlTheme?>(nameof(TextStyle));

    private readonly StackPanel _row = new() { Orientation = Orientation.Horizontal };

    private string _shown = string.Empty;
    private string? _queued;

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
        IReadOnlyList<int> changed = ChangedDigits(_shown, text);
        if (!Motion.Enabled || changed.Count == 0 || _row.Children.Count != text.Length)
        {
            Rebuild(text);
            return;
        }

        for (int i = 0; i < text.Length; i++)
        {
            Grid cell = (Grid)_row.Children[i];
            Snap(cell);
            TextBlock outgoing = (TextBlock)cell.Children[0];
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
        TranslateTransform rise = new(0, RollDistance);
        TranslateTransform leave = new();
        incoming.RenderTransform = rise;
        incoming.Opacity = 0;
        outgoing.RenderTransform = leave;
        cell.Children.Add(incoming);

        Task fadeOut = Motion.Animate(outgoing, Visual.OpacityProperty, 1, 0, Motion.Normal, hold: true);
        _ = fadeOut.ContinueWith(
            _ =>
            {
                if (cell.Children.Contains(outgoing) && outgoing.Opacity == 0)
                {
                    cell.Children.Remove(outgoing);
                }
            },
            TaskScheduler.FromCurrentSynchronizationContext());
        _ = Motion.Sprung(leave, TranslateTransform.YProperty, 0, -RollDistance, Motion.Normal, hold: true);
        _ = Motion.Animate(incoming, Visual.OpacityProperty, 0, 1, Motion.Normal, hold: true);
        _ = Motion.Sprung(rise, TranslateTransform.YProperty, RollDistance, 0, Motion.Normal, hold: true);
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
