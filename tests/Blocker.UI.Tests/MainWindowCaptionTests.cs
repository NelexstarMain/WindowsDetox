using Avalonia.Controls;
using Avalonia.Controls.Chrome;
using Blocker.UI.Controls.Services;
using Blocker.UI.Services;
using Blocker.UI.ViewModels;
using Blocker.UI.Views;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

namespace Blocker.UI.Tests;

public sealed class MainWindowCaptionTests
{
    [Fact]
    public async Task Main_window_does_not_draw_its_title_over_the_sidebar_header()
    {
        bool titleIsDrawnInCaption = await HeadlessUi.RunAsync(() =>
        {
            FakeServiceConnection connection = new();
            FakeSnackbarService snackbar = new();
            PluginsViewModel plugins = new(connection, new FakeDialogService(), new FakeAppDialogs(), new FakeFileDialogs(), snackbar);
            ShellViewModel shell = new(connection, plugins, snackbar, new FakeTimeProvider());
            MainWindow window = new(shell, new UpdatesViewModel(connection, snackbar), new BlockerDialogService(),
                new BlockerSnackbarService(), new Navigator(), new DiPageProvider(new ServiceCollection().BuildServiceProvider()));

            bool drawnByThePlatform = window.WindowDecorations == WindowDecorations.Full;
            bool titleSelected = WindowDrawnDecorations.GetTitleBarDecorations(window).HasFlag(TitleBarDecorations.Title);
            return drawnByThePlatform && titleSelected && !string.IsNullOrEmpty(window.Title);
        });

        Assert.False(titleIsDrawnInCaption, "the caption would show the window title in the top-left corner, on top of the sidebar header");
    }
}
