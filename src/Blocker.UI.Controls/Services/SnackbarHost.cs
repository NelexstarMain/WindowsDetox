using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;

namespace Blocker.UI.Controls.Services;

/// <summary>
/// Shows transient notifications as quiet raised cards stacked at the bottom right of its parent. Each card disappears after its
/// timeout; the countdown holds while the pointer is over the card or keyboard focus is inside it. Place it as the last child of the
/// window's root grid.
/// </summary>
public sealed class SnackbarHost : StackPanel
{
    private const int MaxVisible = 4;

    private readonly List<Card> _cards = [];

    /// <summary>Initializes a new instance of the <see cref="SnackbarHost"/> class.</summary>
    public SnackbarHost()
    {
        Spacing = 8;
        HorizontalAlignment = HorizontalAlignment.Right;
        VerticalAlignment = VerticalAlignment.Bottom;
        Margin = new Thickness(24);
    }

    /// <summary>Shows a notification. Call on the UI thread.</summary>
    /// <param name="title">Title.</param>
    /// <param name="message">Message text.</param>
    /// <param name="severity">Severity; errors get a small marker dot.</param>
    /// <param name="timeout">Display time.</param>
    /// <param name="time">Clock of the countdown.</param>
    public void Show(string title, string message, NotificationSeverity severity, TimeSpan timeout, TimeProvider time)
    {
        Card? same = _cards.Find(c => c.Matches(title, message, severity));
        if (same is not null)
        {
            same.StartCountdown(time, timeout);
            return;
        }

        while (Children.Count >= MaxVisible)
        {
            Children.RemoveAt(0);
        }

        Card card = new(this, title, message, severity);
        _cards.Add(card);
        Children.Add(card.Root);
        card.Arrive();
        card.StartCountdown(time, timeout);
    }

    private CornerRadius Radius(string key, double fallback) =>
        this.TryFindResource(key, ActualThemeVariant, out object? value) && value is CornerRadius radius ? radius : new CornerRadius(fallback);

    private BoxShadows Shadow() =>
        this.TryFindResource("Blocker.Glass.Shadow", ActualThemeVariant, out object? value) && value is BoxShadows shadows ? shadows : default;

    private IBrush Brush(string key, string fallback) =>
        this.TryFindResource(key, ActualThemeVariant, out object? value) && value is IBrush brush ? brush : Avalonia.Media.Brush.Parse(fallback);

    private sealed class Card
    {
        private readonly SnackbarHost _host;
        private readonly TranslateTransform _shift = new();
        private PausableCountdown? _countdown;
        private readonly string _title;
        private readonly string _message;
        private readonly NotificationSeverity _severity;
        private bool _leaving;

        public Card(SnackbarHost host, string title, string message, NotificationSeverity severity)
        {
            _host = host;
            _title = title;
            _message = message;
            _severity = severity;
            Button close = new() { Theme = host.TryFindResource("Blocker.Snackbar.CloseButton", host.ActualThemeVariant, out object? theme) ? theme as ControlTheme : null, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(12, 0, 0, 0) };
            AutomationProperties.SetName(close, "Dismiss");
            close.Click += (_, _) => _ = LeaveAsync();

            Grid grid = new() { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto") };
            if (severity == NotificationSeverity.Error)
            {
                grid.Children.Add(new Ellipse
                {
                    Width = 7,
                    Height = 7,
                    Margin = new Thickness(0, 7, 10, 0),
                    VerticalAlignment = VerticalAlignment.Top,
                    Fill = host.Brush("Blocker.Text.Secondary", "#A1A1AA"),
                });
            }

            StackPanel text = new()
            {
                Children =
                {
                    new TextBlock { Text = title, FontSize = 14, FontWeight = FontWeight.SemiBold, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 4), Foreground = host.Brush("Blocker.Text.Primary", "#ECECEF") },
                    new TextBlock { Text = message, FontSize = 13, LineHeight = 19, TextWrapping = TextWrapping.Wrap, Foreground = host.Brush("Blocker.Text.Secondary", "#A1A1AA") },
                },
            };
            grid.Children.Add(text);
            grid.Children.Add(close);
            Grid.SetColumn(text, 1);
            Grid.SetColumn(close, 2);

            Root = new Border
            {
                MinWidth = 300,
                MaxWidth = 420,
                Padding = new Thickness(20, 14),
                HorizontalAlignment = HorizontalAlignment.Right,
                Background = host.Brush("Blocker.Bg.Raised", "#1C1C1F"),
                BorderBrush = host.Brush("Blocker.Glass.Stroke", "#29FFFFFF"),
                BorderThickness = new Thickness(1),
                CornerRadius = host.Radius("Blocker.Radius.Menu", 16),
                BoxShadow = host.Shadow(),
                RenderTransform = _shift,
                Child = grid,
            };
            AutomationProperties.SetName(Root, $"{title}. {message}");
            Root.PointerEntered += (_, _) => Hold();
            Root.PointerExited += (_, _) => Hold();
            Root.GotFocus += (_, _) => Hold();
            Root.LostFocus += (_, _) => Hold();
        }

        public Border Root { get; }

        public void Arrive()
        {
            _ = Motion.Animate(Root, Visual.OpacityProperty, 0, 1, Motion.Normal, hold: true);
            _ = Motion.Animate(_shift, TranslateTransform.XProperty, Motion.Enabled ? Motion.FlyoutOffset : 0, 0, Motion.Normal, hold: true);
        }

        public bool Matches(string title, string message, NotificationSeverity severity) =>
            !_leaving && _title == title && _message == message && _severity == severity;

        public void StartCountdown(TimeProvider time, TimeSpan timeout)
        {
            _countdown?.Dispose();
            _countdown = new PausableCountdown(time, timeout, () => Dispatcher.UIThread.Post(() => _ = LeaveAsync()));
            Hold();
        }

        private void Hold()
        {
            if (_countdown is { } countdown)
            {
                countdown.Paused = Root.IsPointerOver || Root.IsKeyboardFocusWithin;
            }
        }

        private async Task LeaveAsync()
        {
            if (_leaving)
            {
                return;
            }

            _leaving = true;
            _countdown?.Dispose();
            await Motion.Animate(Root, Visual.OpacityProperty, 1, 0, Motion.Exit, leaving: true, hold: true);
            _ = _host.Children.Remove(Root);
            _ = _host._cards.Remove(this);
        }
    }
}
