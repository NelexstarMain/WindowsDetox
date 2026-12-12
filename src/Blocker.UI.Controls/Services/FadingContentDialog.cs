using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Wpf.Ui;
using Wpf.Ui.Controls;

namespace Blocker.UI.Controls.Services;

/// <summary>
/// A content dialog that leaves the way it arrived: the scrim and the card fade out while the card shrinks a little
/// (<see cref="Motion.Exit"/>, ease-in), and only then is the dialog removed from its host and its result delivered.
/// </summary>
public sealed class FadingContentDialog : ContentDialog
{
    private const double ExitScale = 0.98;

    private bool _leaving;

    /// <summary>Initializes a new instance of the <see cref="FadingContentDialog"/> class.</summary>
    /// <param name="host">The host the dialog is shown in.</param>
    public FadingContentDialog(ContentDialogHost host)
        : base(host)
    {
        DefaultStyleKey = typeof(ContentDialog);
        SetResourceReference(StyleProperty, typeof(ContentDialog));
        Loaded += (_, _) => Grow();
    }

    /// <summary>Creates a dialog with the texts of <paramref name="options"/>, ready to show in the host of <paramref name="service"/>.</summary>
    /// <param name="service">The service whose host shows the dialog.</param>
    /// <param name="options">Title, content and button texts.</param>
    /// <returns>The dialog.</returns>
    public static FadingContentDialog Create(IContentDialogService service, SimpleContentDialogCreateOptions options) => new(service.GetDialogHostEx()!)
    {
        Title = options.Title,
        Content = options.Content,
        PrimaryButtonText = options.PrimaryButtonText,
        SecondaryButtonText = options.SecondaryButtonText,
        CloseButtonText = options.CloseButtonText,
    };

    /// <summary>Shows a dialog with the texts of <paramref name="options"/> and waits for the button the user chose.</summary>
    /// <param name="service">The service whose host shows the dialog.</param>
    /// <param name="options">Title, content and button texts.</param>
    /// <param name="cancellationToken">Closes the dialog when cancelled.</param>
    /// <returns>The chosen button.</returns>
    public static Task<ContentDialogResult> ShowAsync(IContentDialogService service, SimpleContentDialogCreateOptions options, CancellationToken cancellationToken) =>
        service.ShowAsync(Create(service, options), cancellationToken);

    private void Grow()
    {
        if (!Motion.Enabled
            || Template.FindName("CardScale", this) is not ScaleTransform scale
            || Template.FindName("CardShift", this) is not TranslateTransform shift)
        {
            return;
        }

        scale.BeginAnimation(ScaleTransform.ScaleXProperty, Motion.Sprung(Motion.DialogGrowScale, 1, Motion.Entrance));
        scale.BeginAnimation(ScaleTransform.ScaleYProperty, Motion.Sprung(Motion.DialogGrowScale, 1, Motion.Entrance));
        shift.BeginAnimation(TranslateTransform.YProperty, Motion.Sprung(Motion.FlyoutOffset, 0, Motion.Entrance));
    }

    /// <inheritdoc />
    public override void Hide(ContentDialogResult result = ContentDialogResult.None)
    {
        if (_leaving)
        {
            return;
        }

        if (!Motion.Enabled || !IsLoaded
            || Template.FindName("Scrim", this) is not UIElement scrim
            || Template.FindName("Card", this) is not UIElement card
            || Template.FindName("CardScale", this) is not ScaleTransform scale)
        {
            base.Hide(result);
            return;
        }

        _leaving = true;
        IsHitTestVisible = false;
        DoubleAnimation fade = Motion.Animate(1, 0, Motion.Exit, leaving: true, hold: true);
        fade.Completed += (_, _) => base.Hide(result);
        scrim.BeginAnimation(OpacityProperty, Motion.Animate(1, 0, Motion.Exit, leaving: true, hold: true));
        scale.BeginAnimation(ScaleTransform.ScaleXProperty, Motion.Animate(1, ExitScale, Motion.Exit, leaving: true, hold: true));
        scale.BeginAnimation(ScaleTransform.ScaleYProperty, Motion.Animate(1, ExitScale, Motion.Exit, leaving: true, hold: true));
        card.BeginAnimation(OpacityProperty, fade);
    }
}
