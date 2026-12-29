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
/// dimmed scrim and one raised card with a title, content and a footer of capsule buttons. It arrives with a fade and a small grow
/// and leaves the way it came (<see cref="Motion.Exit"/>); Escape closes it and keyboard focus stays inside. One dialog shows at a time.
/// </summary>
public sealed class DialogHost : Panel
{
    private const double ExitScale = 0.98;
    private const double CardMaxWidth = 540;
    private const double CardMargin = 32;

    private readonly SemaphoreSlim _queue = new(1, 1);
    private Presentation? _current;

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
        await _queue.WaitAsync(cancellationToken);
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
        Children.Add(presentation.Scrim);
        Children.Add(presentation.Card);
        presentation.Arrive();
        Dispatcher.UIThread.Post(presentation.FocusFirst, DispatcherPriority.Loaded);
        DialogResult result = await presentation.Result;
        await presentation.LeaveAsync();
        Children.Remove(presentation.Scrim);
        Children.Remove(presentation.Card);
        _current = null;
        previousFocus?.Focus();
        return result;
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
        private readonly Button? _primary;
        private readonly Button? _close;
        private bool _leaving;

        public Presentation(DialogHost host, object? content, string title, string primaryText, string secondaryText, string closeText)
        {
            _host = host;
            Scrim = new Border { Background = Brush("Blocker.Scrim", "#B3000000") };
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

        public Control Scrim { get; }

        public Control Card { get; }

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
            _ = Motion.Animate(Scrim, Visual.OpacityProperty, 0, 1, Motion.Normal, hold: true);
            _ = Motion.Animate(Card, Visual.OpacityProperty, 0, 1, Motion.Emphasis, hold: true);
            double dialogScale = Motion.Enabled ? Motion.DialogGrowScale : 1;
            _ = Motion.Sprung(_scale, ScaleTransform.ScaleXProperty, dialogScale, 1, Motion.Entrance, hold: true);
            _ = Motion.Sprung(_scale, ScaleTransform.ScaleYProperty, dialogScale, 1, Motion.Entrance, hold: true);
            _ = Motion.Sprung(_shift, TranslateTransform.YProperty, Motion.Enabled ? Motion.FlyoutOffset : 0, 0, Motion.Entrance, hold: true);
        }

        public async Task LeaveAsync()
        {
            if (!Motion.Enabled || _leaving)
            {
                return;
            }

            _leaving = true;
            Card.IsHitTestVisible = false;
            Scrim.IsHitTestVisible = false;
            await Task.WhenAll(
                Motion.Animate(Scrim, Visual.OpacityProperty, 1, 0, Motion.Exit, leaving: true, hold: true),
                Motion.Animate(Card, Visual.OpacityProperty, 1, 0, Motion.Exit, leaving: true, hold: true),
                Motion.Animate(_scale, ScaleTransform.ScaleXProperty, 1, ExitScale, Motion.Exit, leaving: true, hold: true),
                Motion.Animate(_scale, ScaleTransform.ScaleYProperty, 1, ExitScale, Motion.Exit, leaving: true, hold: true));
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
