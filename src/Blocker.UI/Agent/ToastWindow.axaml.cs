using Avalonia;
using Avalonia.Controls;
using Blocker.UI.ViewModels;

namespace Blocker.UI.Agent;

/// <summary>A small always-on-top toast; bound to a <see cref="ToastViewModel"/>.</summary>
internal sealed partial class ToastWindow : Window
{
    private const int ScreenGap = 16;

    /// <summary>Creates the toast.</summary>
    /// <param name="viewModel">Its content and countdown.</param>
    public ToastWindow(ToastViewModel viewModel)
    {
        DataContext = viewModel;
        InitializeComponent();
    }

    /// <summary>Moves the toast to the bottom-right corner of the primary work area.</summary>
    public void PlaceBottomRight()
    {
        if (Screens.Primary is not { } screen)
        {
            return;
        }

        PixelRect area = screen.WorkingArea;
        PixelSize size = PixelSize.FromSize(FrameSize ?? Bounds.Size, screen.Scaling);
        Position = new PixelPoint(area.Right - size.Width - ScreenGap, area.Bottom - size.Height - ScreenGap);
    }
}
