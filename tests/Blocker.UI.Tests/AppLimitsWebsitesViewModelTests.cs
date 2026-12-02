using Blocker.Contracts;
using Blocker.UI.Controls.Services;
using Blocker.UI.Sdk;
using Blocker.UI.ViewModels;
using Microsoft.Extensions.Time.Testing;

namespace Blocker.UI.Tests;

[Trait("Category", "WindowsOnly")]
public sealed class AppLimitsWebsitesViewModelTests
{
    private static readonly AllowlistEntryDto Discord = new("Discord", @"C:\d.exe", "dd", null);
    private static readonly AppBudgetDto NoBudget = new(AppBudgetMode.None, 0, null, 0);

    private readonly FakeServiceConnection _connection = new();
    private readonly FakeDialogService _dialogs = new();
    private readonly FakeSnackbarService _snackbar = new();
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 11, 23, 10, 30, 0, TimeSpan.Zero));

    private List<AppRuleDto> _rules = [new(Discord, [new WeeklyRangeDto(0, 540, 1020)], NoBudget)];

    private List<SiteRuleDto> _sites =
    [
        new("news.example.org", [new WeeklyRangeDto(0, 540, 1020)]),
        new("example.com", [new WeeklyRangeDto(0, 0, 1440), new WeeklyRangeDto(1, 0, 1440)]),
    ];

    private List<AppRulesDto> _savedRules = [];
    private OperationResponse _setResponse = new(true, []);

    public AppLimitsWebsitesViewModelTests() => _time.SetLocalTimeZone(TimeZoneInfo.Utc);

    private static UiTimeGridEvent[] Blocks(AppLimitsViewModel vm) => [.. ((UiTimeGrid)vm.ScheduleNode!).Events];

    private static SiteLimitItemViewModel Site(AppLimitsViewModel vm, string domain) => vm.SiteItems.First(i => i.Domain == domain);

    private async Task<AppLimitsViewModel> CreateAsync(bool websites = true)
    {
        _connection.On<ScanAppsResponse>(IpcMethods.AllowlistScanApps, () => new ScanAppsResponse(
            [new InstalledAppDto("Discord", Discord.ExecutablePath, "dd", null, null, AppSourceDto.StartMenu)]));
        _connection.On<AppRulesDto>(IpcMethods.AppRulesGet, () => new AppRulesDto(_rules, _sites));
        _connection.On<AppRulesStatusResponse>(IpcMethods.AppRulesStatus, () => new AppRulesStatusResponse([]));
        _connection.On<AppRulesDto, OperationResponse>(IpcMethods.AppRulesSet, request =>
        {
            _savedRules.Add(request);
            if (_setResponse.Success)
            {
                (_rules, _sites) = ([.. request.Rules], [.. request.Sites ?? []]);
            }

            return _setResponse;
        });
        AppLimitsViewModel vm = new(_connection, _snackbar, _dialogs, _time);
        await vm.RefreshAsync(CancellationToken.None);
        if (websites)
        {
            vm.ModeIndex = AppLimitsViewModel.WebsitesMode;
        }

        return vm;
    }

    [Fact]
    public async Task The_websites_mode_lists_the_stored_websites_by_name()
    {
        AppLimitsViewModel vm = await CreateAsync();

        Assert.True(vm.IsWebsitesMode);
        Assert.Equal(["example.com", "news.example.org"], vm.SiteItems.Select(i => i.Domain));
        Assert.False(vm.HasNoSites);
        Assert.False(vm.HasEditing);
    }

    [Fact]
    public async Task Apps_stay_the_default_mode()
    {
        AppLimitsViewModel vm = await CreateAsync(websites: false);

        Assert.False(vm.IsWebsitesMode);
        Assert.Equal(AppLimitsViewModel.AppsMode, vm.ModeIndex);
    }

    [Fact]
    public async Task Selecting_a_website_opens_its_schedule_without_a_pool()
    {
        AppLimitsViewModel vm = await CreateAsync();

        vm.SelectedSite = Site(vm, "news.example.org");

        Assert.True(vm.HasEditing);
        Assert.Equal("news.example.org", vm.EditingSite!.Domain);
        Assert.Equal([new UiTimeGridEvent("block-0", 0, 540, 1020, "Blocked", "09:00\u201317:00", UiTone.Accent, false, true, true)], Blocks(vm));
        Assert.False(vm.IsDirty);
        Assert.Equal([new WeeklyRangeDto(0, 540, 1020)], vm.BuildSiteRule()!.BlockedRanges);
    }

    [Fact]
    public async Task A_valid_domain_is_added_as_a_draft_blocked_all_week_and_selected()
    {
        AppLimitsViewModel vm = await CreateAsync();

        vm.SiteText = "  Social.Example.NET ";
        vm.AddSiteCommand.Execute(null);

        SiteLimitItemViewModel added = Site(vm, "social.example.net");
        Assert.Same(added, vm.EditingSite);
        Assert.Equal(string.Empty, vm.SiteText);
        Assert.Null(vm.SiteMessage);
        Assert.Equal(7, Blocks(vm).Length);
        Assert.All(Blocks(vm), static b => Assert.Equal((0, 1440), (b.StartMinute, b.EndMinute)));
        Assert.True(vm.IsDirty);
        Assert.True(vm.SaveCommand.CanExecute(null));
        Assert.Empty(_savedRules);
    }

    [Theory]
    [InlineData("https://example.com")]
    [InlineData("example.com/path")]
    [InlineData("not a domain")]
    [InlineData("192.168.0.1")]
    public async Task Something_that_is_not_a_domain_is_not_added_and_says_why(string text)
    {
        AppLimitsViewModel vm = await CreateAsync();

        vm.SiteText = text;
        vm.AddSiteCommand.Execute(null);

        Assert.NotNull(vm.SiteMessage);
        Assert.Equal(2, vm.SiteItems.Count);
        Assert.Equal(text, vm.SiteText);
        vm.SiteText = "example.org";
        Assert.Null(vm.SiteMessage);
    }

    [Fact]
    public async Task An_empty_box_adds_nothing_and_says_nothing()
    {
        AppLimitsViewModel vm = await CreateAsync();

        vm.AddSiteCommand.Execute(null);

        Assert.Null(vm.SiteMessage);
        Assert.Equal(2, vm.SiteItems.Count);
    }

    [Fact]
    public async Task Adding_a_website_that_is_listed_opens_it_instead_of_adding_a_second_one()
    {
        AppLimitsViewModel vm = await CreateAsync();

        vm.SiteText = "*.EXAMPLE.com";
        vm.AddSiteCommand.Execute(null);

        Assert.Equal(2, vm.SiteItems.Count);
        Assert.Equal("example.com", vm.EditingSite!.Domain);
        Assert.False(vm.IsDirty);
    }

    [Fact]
    public async Task Saving_a_new_website_sends_it_with_every_app_rule_and_every_other_website()
    {
        AppLimitsViewModel vm = await CreateAsync();
        vm.SiteText = "social.example.net";
        vm.AddSiteCommand.Execute(null);

        await vm.SaveCommand.ExecuteAsync(null);

        AppRulesDto sent = Assert.Single(_savedRules);
        Assert.Equal(["Discord"], sent.Rules.Select(r => r.App.DisplayName));
        Assert.Equal(["news.example.org", "example.com", "social.example.net"], sent.Sites!.Select(s => s.Domain));
        Assert.Equal(7, sent.Sites![2].BlockedRanges.Count);
        Assert.False(vm.IsDirty);
        Assert.Null(vm.ErrorMessage);
        Assert.NotNull(Site(vm, "social.example.net").Rule);
        Assert.Contains(_snackbar.Shown, static s => s.Severity == NotificationSeverity.Success);
    }

    [Fact]
    public async Task Saving_sends_every_added_website_not_only_the_open_one()
    {
        AppLimitsViewModel vm = await CreateAsync();
        foreach (string domain in new[] { "first.example.net", "second.example.net", "third.example.net" })
        {
            vm.SiteText = domain;
            vm.AddSiteCommand.Execute(null);
        }

        await vm.SaveCommand.ExecuteAsync(null);

        AppRulesDto sent = Assert.Single(_savedRules);
        Assert.Equal(
            ["example.com", "first.example.net", "news.example.org", "second.example.net", "third.example.net"],
            sent.Sites!.Select(s => s.Domain).Order(StringComparer.Ordinal));
        Assert.All(sent.Sites!.Where(s => s.Domain.EndsWith(".example.net", StringComparison.Ordinal)), static s => Assert.Equal(7, s.BlockedRanges.Count));
        Assert.All(vm.SiteItems, static i => Assert.NotNull(i.Rule));
    }

    [Fact]
    public async Task A_new_website_can_be_narrowed_with_a_preset_before_it_is_saved()
    {
        AppLimitsViewModel vm = await CreateAsync();
        vm.SiteText = "social.example.net";
        vm.AddSiteCommand.Execute(null);

        vm.ApplyPresetCommand.Execute("clear");
        vm.ApplyPresetCommand.Execute("work");
        await vm.SaveCommand.ExecuteAsync(null);

        Assert.Equal(Enumerable.Range(0, 5).Select(d => new WeeklyRangeDto(d, 540, 1020)), _savedRules.Single().Sites!.Single(s => s.Domain == "social.example.net").BlockedRanges);
    }

    [Fact]
    public async Task Drawing_on_the_grid_changes_the_open_website()
    {
        AppLimitsViewModel vm = await CreateAsync();
        vm.SelectedSite = Site(vm, "news.example.org");

        vm.HandleGridAction(new UiAction(AppLimitsViewModel.GridId, UiActionKind.Schedule, null, new Dictionary<string, string> { ["day"] = "3", ["start"] = "60", ["end"] = "120" }));

        Assert.Equal([new WeeklyRangeDto(0, 540, 1020), new WeeklyRangeDto(3, 60, 120)], vm.BuildSiteRule()!.BlockedRanges);
        Assert.True(vm.IsDirty);
    }

    [Fact]
    public async Task Clearing_every_range_of_a_saved_website_and_saving_removes_it()
    {
        AppLimitsViewModel vm = await CreateAsync();
        vm.SelectedSite = Site(vm, "news.example.org");
        vm.ApplyPresetCommand.Execute("clear");

        await vm.SaveCommand.ExecuteAsync(null);

        Assert.Equal(["example.com"], _savedRules.Single().Sites!.Select(s => s.Domain));
        Assert.DoesNotContain(vm.SiteItems, static i => i.Domain == "news.example.org");
        Assert.False(vm.HasEditing);
    }

    [Fact]
    public async Task A_refused_save_shows_the_service_message_and_keeps_the_edit()
    {
        AppLimitsViewModel vm = await CreateAsync();
        vm.SelectedSite = Site(vm, "example.com");
        vm.ApplyPresetCommand.Execute("work");
        _setResponse = new OperationResponse(false, ["'example.com' is blocked right now, so its schedule can only be made stricter, not looser."]);

        await vm.SaveCommand.ExecuteAsync(null);

        Assert.Equal("'example.com' is blocked right now, so its schedule can only be made stricter, not looser.", vm.ErrorMessage);
        Assert.True(vm.IsDirty);
        Assert.Empty(_snackbar.Shown);
    }

    [Fact]
    public async Task Removing_a_saved_website_asks_first_and_sends_the_others()
    {
        AppLimitsViewModel vm = await CreateAsync();
        vm.SelectedSite = Site(vm, "news.example.org");
        Assert.True(vm.RemoveRuleCommand.CanExecute(null));

        await vm.RemoveRuleCommand.ExecuteAsync(null);

        Assert.Single(_dialogs.Confirmations);
        AppRulesDto sent = Assert.Single(_savedRules);
        Assert.Equal(["example.com"], sent.Sites!.Select(s => s.Domain));
        Assert.Equal(["Discord"], sent.Rules.Select(r => r.App.DisplayName));
        Assert.DoesNotContain(vm.SiteItems, static i => i.Domain == "news.example.org");
    }

    [Fact]
    public async Task Declining_the_removal_keeps_the_website()
    {
        AppLimitsViewModel vm = await CreateAsync();
        vm.SelectedSite = Site(vm, "news.example.org");
        _dialogs.ConfirmResult = false;

        await vm.RemoveRuleCommand.ExecuteAsync(null);

        Assert.Empty(_savedRules);
        Assert.Equal(2, vm.SiteItems.Count);
    }

    [Fact]
    public async Task A_refused_removal_keeps_the_website_and_shows_why()
    {
        AppLimitsViewModel vm = await CreateAsync();
        vm.SelectedSite = Site(vm, "example.com");
        _setResponse = new OperationResponse(false, ["'example.com' is blocked right now, so its website rule cannot be removed."]);

        await vm.RemoveRuleCommand.ExecuteAsync(null);

        Assert.Equal("'example.com' is blocked right now, so its website rule cannot be removed.", vm.ErrorMessage);
        Assert.Contains(vm.SiteItems, static i => i.Domain == "example.com");
    }

    [Fact]
    public async Task Removing_a_draft_drops_it_without_asking_or_calling_the_service()
    {
        AppLimitsViewModel vm = await CreateAsync();
        vm.SiteText = "social.example.net";
        vm.AddSiteCommand.Execute(null);

        await vm.RemoveRuleCommand.ExecuteAsync(null);

        Assert.Empty(_dialogs.Confirmations);
        Assert.Empty(_savedRules);
        Assert.DoesNotContain(vm.SiteItems, static i => i.Domain == "social.example.net");
        Assert.False(vm.HasEditing);
    }

    [Fact]
    public async Task Saving_an_app_rule_keeps_the_websites()
    {
        AppLimitsViewModel vm = await CreateAsync(websites: false);
        vm.SelectedItem = vm.Items.First(i => i.App.DisplayName == "Discord");
        vm.ApplyPresetCommand.Execute("evenings");

        await vm.SaveCommand.ExecuteAsync(null);

        Assert.Equal(["news.example.org", "example.com"], _savedRules.Single().Sites!.Select(s => s.Domain));
    }

    [Fact]
    public async Task Switching_the_mode_shows_the_schedule_of_what_is_open_in_that_mode()
    {
        AppLimitsViewModel vm = await CreateAsync(websites: false);
        vm.SelectedItem = vm.Items.First(i => i.App.DisplayName == "Discord");
        vm.ModeIndex = AppLimitsViewModel.WebsitesMode;
        Assert.False(vm.HasEditing);

        vm.SelectedSite = Site(vm, "example.com");
        Assert.Equal(2, Blocks(vm).Length);

        vm.ModeIndex = AppLimitsViewModel.AppsMode;

        Assert.True(vm.HasEditing);
        Assert.Equal([new WeeklyRangeDto(0, 540, 1020)], vm.BuildRule()!.BlockedRanges);
        Assert.False(vm.IsDirty);
        Assert.True(vm.RemoveRuleCommand.CanExecute(null));
    }
}
