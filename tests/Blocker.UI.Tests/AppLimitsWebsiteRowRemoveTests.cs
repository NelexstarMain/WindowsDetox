using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.VisualTree;
using Blocker.Contracts;
using Blocker.UI.Controls.Services;
using Blocker.UI.ViewModels;
using Blocker.UI.Views;
using Microsoft.Extensions.Time.Testing;

namespace Blocker.UI.Tests;

public sealed class AppLimitsWebsiteRowRemoveTests
{
    [Fact]
    public async Task Each_website_row_has_a_remove_button_that_removes_that_site()
    {
        FakeServiceConnection connection = new();
        List<SiteRuleDto> sites =
        [
            new("news.example.org", [new WeeklyRangeDto(0, 540, 1020)]),
            new("example.com", [new WeeklyRangeDto(0, 540, 1020)]),
        ];
        connection.On<ScanAppsResponse>(IpcMethods.AllowlistScanApps, () => new ScanAppsResponse([]));
        connection.On<AppRulesDto>(IpcMethods.AppRulesGet, () => new AppRulesDto([], sites));
        connection.On<AppRulesStatusResponse>(IpcMethods.AppRulesStatus, () => new AppRulesStatusResponse([]));
        connection.On<AppRulesDto, OperationResponse>(IpcMethods.AppRulesSet, request =>
        {
            sites = [.. request.Sites ?? []];
            return new OperationResponse(true, []);
        });
        AppLimitsViewModel vm = new(connection, new FakeSnackbarService(), new FakeDialogService(), new FakeTimeProvider());
        await vm.RefreshAsync(CancellationToken.None);
        vm.ModeIndex = AppLimitsViewModel.WebsitesMode;

        Button? remove = await HeadlessUi.RunAsync(() =>
        {
            AppLimitsPage page = new(vm);
            HeadlessUi.Layout(page);
            return page.GetVisualDescendants().OfType<Button>()
                .FirstOrDefault(b => b.IsEffectivelyVisible && AutomationProperties.GetName(b) == "Remove example.com");
        });

        Assert.True(remove is not null, "No button named 'Remove example.com' in the Websites list rows.");
        await HeadlessUi.RunAsync(() => remove!.Command!.Execute(remove.CommandParameter));
        Assert.Equal(["news.example.org"], sites.Select(s => s.Domain));
    }
}
