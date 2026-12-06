using Blocker.Contracts;
using Blocker.UI.Sdk;
using Blocker.UI.Services;
using Blocker.UI.ViewModels;
using Microsoft.Extensions.Time.Testing;

namespace Blocker.UI.Tests;

public sealed class PluginNavigationTests
{
    private readonly FakeServiceConnection _connection = new();
    private readonly FakeTimeProvider _time = new();

    private static GetContributionsResponse Pages(params (string Plugin, string Id)[] pages) =>
        new(UiSlot.Page, [.. pages.Select(p => new UiContributionDto(p.Plugin, p.Id, p.Id, UiJson.Serialize(Ui.Page(p.Id)), null))]);

    private ShellViewModel CreateShell(params (string Plugin, string Id)[] pages)
    {
        _connection.On<GetContributionsRequest, GetContributionsResponse>(IpcMethods.UiGetContributions, _ => Pages(pages));
        PluginsViewModel plugins = new(_connection, new FakeDialogService(), new FakeAppDialogs(), new FakeFileDialogs(), new FakeSnackbarService());
        return new ShellViewModel(_connection, plugins, new FakeSnackbarService(), _time);
    }

    [Fact]
    public void A_plugin_opens_its_first_page()
    {
        ShellViewModel shell = CreateShell(("goals", "page-a"), ("insights", "page-b"), ("insights", "page-c"));

        ContributionViewModel? page = shell.FindPluginPage("insights");

        Assert.Equal("insights/page-b", page?.Key);
    }

    [Fact]
    public void A_render_request_of_the_open_plugin_page_reloads_the_pages()
    {
        ShellViewModel shell = CreateShell(("forest", "page"), ("goals", "page-a"));
        shell.CurrentPluginPage = shell.FindPluginPage("forest");
        int before = _connection.CallCount(IpcMethods.UiGetContributions);

        _connection.PushRender("forest", "page");

        Assert.Equal(before + 1, _connection.CallCount(IpcMethods.UiGetContributions));
    }

    [Fact]
    public void Render_requests_of_pages_that_are_not_open_are_ignored()
    {
        ShellViewModel shell = CreateShell(("forest", "page"), ("goals", "page-a"));
        shell.CurrentPluginPage = shell.FindPluginPage("goals");
        int before = _connection.CallCount(IpcMethods.UiGetContributions);

        _connection.PushRender("forest", "page");
        _connection.PushRender("goals", "widget");

        Assert.Equal(before, _connection.CallCount(IpcMethods.UiGetContributions));
    }

    [Fact]
    public void A_plugin_without_a_page_has_none_to_open()
    {
        ShellViewModel shell = CreateShell(("goals", "page-a"));

        Assert.Null(shell.FindPluginPage("insights"));
        Assert.Null(shell.FindPluginPage("GOALS"));
    }

    [Fact]
    public void Pages_load_once_the_plugin_host_answers_after_the_ui_connected()
    {
        int calls = 0;
        _connection.On<GetContributionsRequest, GetContributionsResponse>(
            IpcMethods.UiGetContributions,
            _ => ++calls < 3 ? new GetContributionsResponse(UiSlot.Page, []) : Pages(("goals", "page-a")));
        PluginsViewModel plugins = new(_connection, new FakeDialogService(), new FakeAppDialogs(), new FakeFileDialogs(), new FakeSnackbarService());
        ShellViewModel shell = new(_connection, plugins, new FakeSnackbarService(), _time);
        Assert.Empty(shell.PluginPages);

        // Without a synchronization context the delay continuation (and the refresh after it) runs inside Advance.
        _time.Advance(TimeSpan.FromSeconds(1));
        Assert.Empty(shell.PluginPages);
        _time.Advance(TimeSpan.FromSeconds(2));

        Assert.Equal("goals/page-a", Assert.Single(shell.PluginPages).Key);
        Assert.Equal(3, calls);
    }

    private void AdvanceOneSecondAtATime(TimeSpan duration)
    {
        for (TimeSpan done = TimeSpan.Zero; done < duration; done += TimeSpan.FromSeconds(1))
        {
            _time.Advance(TimeSpan.FromSeconds(1));
        }
    }

    [Fact]
    public void Plugin_pages_pick_up_a_plugin_replaced_after_the_startup_retries()
    {
        string pageTitle = "Old page";
        _connection.On<GetContributionsRequest, GetContributionsResponse>(
            IpcMethods.UiGetContributions,
            _ => new GetContributionsResponse(UiSlot.Page, [new UiContributionDto("goals", "page-a", "Goals", UiJson.Serialize(Ui.Page(pageTitle)), null)]));
        PluginsViewModel plugins = new(_connection, new FakeDialogService(), new FakeAppDialogs(), new FakeFileDialogs(), new FakeSnackbarService());
        ShellViewModel shell = new(_connection, plugins, new FakeSnackbarService(), _time);
        AdvanceOneSecondAtATime(TimeSpan.FromMinutes(2));
        Assert.Equal(UiJson.Serialize(Ui.Page("Old page")), UiJson.Serialize(shell.FindPluginPage("goals")!.Node));
        pageTitle = "New page";

        AdvanceOneSecondAtATime(TimeSpan.FromMinutes(5));

        Assert.Equal(UiJson.Serialize(Ui.Page("New page")), UiJson.Serialize(shell.FindPluginPage("goals")!.Node));
    }

    [Fact]
    public void The_navigator_forwards_plugin_page_requests_to_the_shell()
    {
        Navigator navigator = new();
        List<string> requested = [];
        navigator.PluginPageRequested += (_, pluginId) => requested.Add(pluginId);

        navigator.GoToPluginPage("goals");
        navigator.GoTo(AppPage.Plugins);

        Assert.Equal(["goals"], requested);
    }
}
