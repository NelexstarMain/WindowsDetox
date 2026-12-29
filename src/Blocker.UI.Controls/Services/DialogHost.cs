using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;

namespace Blocker.UI.Controls.Services;

/// <summary>The button that closed a dialog.</summary>
public enum DialogResult
{
    /// <summary>Dismissed without a button (Escape on a dialog that has no close button, or cancellation).</summary>
    None,

    /// <summary>The primary (default) button.</summary>
    Primary,

    /// <summary>The secondary button.</summary>
    Secondary,

    /// <summary>The close or cancel button, or Escape.</summary>
    Close,
}

/// <summary>
/// The overlay that shows in-app dialogs: place it as the last child of the window's root grid so it covers the content. A dialog is a
/// dimmed scrim and one raised card with a title, content and a footer of capsule buttons. The card surfaces from below on a soft spring
/// with its parts following one another; it leaves faster, sinking back when dismissed and lifting away when confirmed. Escape closes
/// it and keyboard focus stays inside. One dialog shows at a time.
/// </summary>
public sealed class DialogHost : Panel
{
    private const double SurfaceRise = 28;
    private const double SurfaceScale = 0.95;
    private const double SinkDepth = 18;
    private const double SinkScale = 0.97;
    private const double LiftHeight = 12;
    private const double LiftedScale = 1.02;
    private const double PartRise = 10;
    private static readonly TimeSpan PartDelay = TimeSpan.FromMilliseconds(40);
    private const double CardMaxWidth = 540;
    private const double CardMargin = 32;

    private readonly SemaphoreSlim _queue = new(1, 1);
    private Presentation? _current;
    private Border? _scrim;
    private int _waiting;

    /// <summary>Initializes a new instance of the <see cref="DialogHost"/> class.</summary>
    public DialogHost() => AddHandler(KeyDownEvent, OnKeyDown, Avalonia.Interactivity.RoutingStrategies.Tunnel);

    /// <summary>Gets whether a dialog is showing.</summary>
    public bool IsOpen => _current is not null;

    /// <summary>Shows a dialog and waits for the button the user chose. Dialogs shown meanwhile wait their turn. Call on the UI thread.</summary>
    /// <param name="content">The body: a string, or any control (a view bound to its own model).</param>
    /// <param name="title">Title shown above the body.</param>
    /// <param name="primaryText">Text of the primary button; empty for none.</param>
    /// <param name="closeText">Text of the close button; empty for none.</param>
    /// <param name="cancellationToken">Closes the dialog with <see cref="DialogResult.None"/> when cancelled.</param>
    /// <param name="secondaryText">Text of the secondary button; empty for none.</param>
    /// <returns>The chosen button.</returns>
    public async Task<DialogResult> ShowAsync(
        object? content,
        string title,
        string primaryText = "",
        string closeText = "",
        CancellationToken cancellationToken = default,
        string secondaryText = "")
    {
        _waiting++;
        try
        {
            if (_current is { Leaving: true } && _scrim is { } scrim)
            {
                DimIn(scrim);
            }

            await _queue.WaitAsync(cancellationToken);
        }
        finally
        {
            _waiting--;
        }

        try
        {
            return await PresentAsync(content, title, primaryText, secondaryText, closeText, cancellationToken);
        }
        finally
        {
            _ = _queue.Release();
        }
    }

    /// <summary>Closes the dialog that is showing, if any.</summary>
    /// <param name="result">The result its <see cref="ShowAsync"/> returns.</param>
    public void Close(DialogResult result = DialogResult.None) => _current?.Complete(result);

    private static Control BodyOf(object? content) => content switch
    {
        Control control => control,
        string text => new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, LineHeight = 20 },
        _ => new ContentControl { Content = content },
    };

    private async Task<DialogResult> PresentAsync(object? content, string title, string primaryText, string secondaryText, string closeText, CancellationToken cancellationToken)
    {
        IInputElement? previousFocus = TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement();
        Presentation presentation = new(this, content, title, primaryText, secondaryText, closeText);
        _current = presentation;
        using CancellationTokenRegistration registration = cancellationToken.Register(() => Dispatcher.UIThread.Post(() => presentation.Complete(DialogResult.None)));
        if (_scrim is null)
        {
            _scrim = new Border { Background = presentation.ScrimBrush(), Opacity = 0 };
            Children.Add(_scrim);
        }

        DimIn(_scrim);
        Children.Add(presentation.Card);
        presentation.Arrive();
        Dispatcher.UIThread.Post(presentation.FocusFirst, DispatcherPriority.Loaded);
        DialogResult result = await presentation.Result;
        await LeaveAsync(presentation, result);
        Children.Remove(presentation.Card);
        if (_waiting == 0 && _scrim is not null)
        {
            Motion.Stop(_scrim, OpacityProperty);
            Children.Remove(_scrim);
            _scrim = null;
        }

        _current = null;
        previousFocus?.Focus();
        return result;
    }

    private static void DimIn(Border scrim)
    {
        scrim.IsHitTestVisible = true;
        _ = Motion.Animate(scrim, OpacityProperty, scrim.Opacity, 1, Motion.Normal, hold: true);
    }

    private async Task LeaveAsync(Presentation presentation, DialogResult result)
    {
        if (!Motion.Enabled || _scrim is not { } scrim)
        {
            return;
        }

        presentation.Leaving = true;
        presentation.Card.IsHitTestVisible = false;
        scrim.IsHitTestVisible = false;
        if (_waiting == 0)
        {
            _ = Motion.Animate(scrim, OpacityProperty, scrim.Opacity, 0, Motion.Exit, leaving: true, hold: true);
        }

        await presentation.DepartAsync(result == DialogResult.Primary);
    }

    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape && _current is { } presentation)
        {
            presentation.Complete(presentation.HasCloseButton ? DialogResult.Close : DialogResult.None);
            e.Handled = true;
        }
    }

    private sealed class Presentation
    {
        private readonly DialogHost _host;
        private readonly TaskCompletionSource<DialogResult> _result = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly ScaleTransform _scale = new();
        private readonly TranslateTransform _shift = new();
        private readonly List<Control> _parts = [];
        private readonly Button? _primary;
        private readonly Button? _close;

        public Presentation(DialogHost host, object? content, string title, string primaryText, string secondaryText, string closeText)
        {
            _host = host;
            Button? secondary = null;
            if (!string.IsNullOrEmpty(closeText))
            {
                _close = FooterButton(closeText, "Blocker.Dialog.CancelButton", DialogResult.Close);
            }

            if (!string.IsNullOrEmpty(secondaryText))
            {
                secondary = FooterButton(secondaryText, "Blocker.Dialog.Button", DialogResult.Secondary);
            }

            if (!string.IsNullOrEmpty(primaryText))
            {
                _primary = FooterButton(primaryText, "Blocker.Dialog.PrimaryButton", DialogResult.Primary);
                _primary.IsDefault = true;
            }
            else if (_close is not null)
            {
                _close.Theme = Theme("Blocker.Dialog.PrimaryButton");
            }

            Card = BuildCard(content, title, [_close, secondary, _primary]);
        }

        public Control Card { get; }

        public bool Leaving { get; set; }

        public IBrush ScrimBrush() => Brush("Blocker.Scrim", "#B3000000");

        public bool HasCloseButton => _close is not null;

        public Task<DialogResult> Result => _result.Task;

        public void Complete(DialogResult result) => _result.TrySetResult(result);

        public void FocusFirst()
        {
            Control? target = _primary ?? _close;
            if (target is not null)
            {
                _ = target.Focus();
            }
            else
            {
                _ = Card.Focus();
            }
        }

        public void Arrive()
        {
            _ = Motion.Animate(Card, Visual.OpacityProperty, 0, 1, Motion.Normal, hold: true);
            _shift.Y = SurfaceRise;
            _scale.ScaleX = _scale.ScaleY = SurfaceScale;
            _ = Motion.Follow(_shift, TranslateTransform.YProperty, 0, MotionSpring.Fluid);
            _ = Motion.Follow(_scale, ScaleTransform.ScaleXProperty, 1, MotionSpring.Fluid);
            _ = Motion.Follow(_scale, ScaleTransform.ScaleYProperty, 1, MotionSpring.Fluid);
            for (int i = 0; i < _parts.Count; i++)
            {
                Motion.Enter(_parts[i], PartRise, delay: PartDelay * (i + 1));
            }
        }

        public Task DepartAsync(bool confirmed)
        {
            double rise = confirmed ? -LiftHeight : SinkDepth;
            double size = confirmed ? LiftedScale : SinkScale;
            return Task.WhenAll(
                Motion.Animate(Card, Visual.OpacityProperty, Card.Opacity, 0, Motion.Exit, leaving: true, hold: true),
                Motion.Animate(_shift, TranslateTransform.YProperty, _shift.Y, rise, Motion.Exit, leaving: true, hold: true),
                Motion.Animate(_scale, ScaleTransform.ScaleXProperty, _scale.ScaleX, size, Motion.Exit, leaving: true, hold: true),
                Motion.Animate(_scale, ScaleTransform.ScaleYProperty, _scale.ScaleY, size, Motion.Exit, leaving: true, hold: true));
        }

        private IBrush Brush(string key, string fallback) =>
            _host.TryFindResource(key, _host.ActualThemeVariant, out object? value) && value is IBrush brush ? brush : Avalonia.Media.Brush.Parse(fallback);

        private CornerRadius Radius(string key, double fallback) =>
            _host.TryFindResource(key, _host.ActualThemeVariant, out object? value) && value is CornerRadius radius ? radius : new CornerRadius(fallback);

        private BoxShadows Shadow() =>
            _host.TryFindResource("Blocker.Shadow.Float", _host.ActualThemeVariant, out object? value) && value is BoxShadows shadows ? shadows : default;

        private ControlTheme? Theme(string key) =>
            _host.TryFindResource(key, _host.ActualThemeVariant, out object? value) ? value as ControlTheme : null;

        private Button FooterButton(string text, string themeKey, DialogResult result)
        {
            Button button = new() { Content = text, Theme = Theme(themeKey) };
            button.Click += (_, _) => Complete(result);
            return button;
        }

        private Border BuildCard(object? content, string title, IEnumerable<Button?> buttons)
        {
            TextBlock heading = new()
            {
                Text = title,
                FontSize = 22,
                FontWeight = FontWeight.SemiBold,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 16),
                Foreground = Brush("Blocker.Text.Primary", "#ECECEF"),
            };
            if (_host.TryFindResource("Blocker.Font.Display", _host.ActualThemeVariant, out object? font) && font is FontFamily family)
            {
                heading.FontFamily = family;
            }

            ContentControl body = new()
            {
                Content = BodyOf(content),
                FontSize = 14,
                Foreground = Brush("Blocker.Text.Secondary", "#A1A1AA"),
            };
            ScrollViewer scroll = new()
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Padding = new Thickness(24, 24, 24, 0),
                Content = new StackPanel { Children = { heading, body } },
            };

            Button[] footerButtons = [.. buttons.OfType<Button>()];
            StackPanel footerRow = new() { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            footerRow.Children.AddRange(footerButtons);
            Border footer = new()
            {
                Padding = new Thickness(24),
                IsVisible = footerButtons.Length > 0,
                Child = footerRow,
            };

            _parts.AddRange([heading, body, footer]);
            Grid layout = new() { RowDefinitions = new RowDefinitions("*,Auto") };
            layout.Children.Add(scroll);
            layout.Children.Add(footer);
            Grid.SetRow(footer, 1);

            Border card = new()
            {
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(CardMargin),
                MinWidth = 360,
                MaxWidth = CardMaxWidth,
                Background = Brush("Blocker.Bg.Raised", "#1C1C1F"),
                BorderBrush = Brush("Blocker.Glass.Rim", "#29FFFFFF"),
                BorderThickness = new Thickness(1),
                CornerRadius = Radius("Blocker.Radius.Dialog", 28),
                BoxShadow = Shadow(),
                RenderTransformOrigin = RelativePoint.Center,
                RenderTransform = new TransformGroup { Children = { _scale, _shift } },
                Child = layout,
                Focusable = true,
            };
            Glass.SetMaterial(card, GlassMaterial.Paper);
            KeyboardNavigation.SetTabNavigation(card, KeyboardNavigationMode.Cycle);
            AutomationProperties.SetName(card, title);
            return card;
        }
    }
}
