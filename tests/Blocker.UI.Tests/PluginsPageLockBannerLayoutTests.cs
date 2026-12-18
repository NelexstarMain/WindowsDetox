using Avalonia;
using Avalonia.Controls;
using Avalonia.VisualTree;
using Blocker.UI.ViewModels;
using Blocker.UI.Views;

namespace Blocker.UI.Tests;

public sealed class PluginsPageLockBannerLayoutTests
{
    [Theory]
    [InlineData(900)]
    [InlineData(1100)]
    [InlineData(1280)]
    public async Task Lock_banner_text_stays_inside_the_page_while_a_session_runs(double windowWidth)
    {
        double pageWidth = windowWidth - 240;
        (Rect text, Rect banner) = await HeadlessUi.RunAsync(() =>
        {
            FakeServiceConnection connection = new();
            connection.On<Blocker.Contracts.ListPluginsResponse>(Blocker.Contracts.IpcMethods.PluginsList, () => new Blocker.Contracts.ListPluginsResponse([]));
            PluginsViewModel viewModel = new(connection, new FakeDialogService(), new FakeAppDialogs(), new FakeFileDialogs(), new FakeSnackbarService());
            connection.Push(Snapshots.Active(TimeSpan.FromMinutes(30)));
            PluginsPage page = new(viewModel);

            HeadlessUi.Layout(page, pageWidth, 700);

            TextBlock message = page.GetVisualDescendants().OfType<TextBlock>().Single(t => t.Text == viewModel.LockMessage);
            Control bannerControl = message.GetVisualAncestors().OfType<Border>().First();
            return (BoundsIn(page, message), BoundsIn(page, bannerControl));
        });

        Assert.True(text.Right <= pageWidth, $"Lock banner text {text} runs past the page width {pageWidth}; banner {banner}");
    }

    private static Rect BoundsIn(Visual root, Control control) =>
        new(control.TranslatePoint(default, root) ?? default, control.Bounds.Size);
}
