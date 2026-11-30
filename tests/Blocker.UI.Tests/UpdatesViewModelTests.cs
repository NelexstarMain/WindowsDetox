using Blocker.Contracts;
using Blocker.UI.ViewModels;

namespace Blocker.UI.Tests;

public sealed class UpdatesViewModelTests
{
    private const string Key = "updates.autoCheck";

    private readonly FakeServiceConnection _connection = new();
    private readonly FakeSnackbarService _snackbar = new();
    private readonly List<IReadOnlyDictionary<string, string>> _saved = [];
    private string _stored = "on";
    private bool _acceptSave = true;
    private OperationResponse _installAnswer = new(true, []);
    private UpdateStatusDto _checkAnswer = new(UpdateState.Idle, "1.5.5", LastCheckedUtc: DateTimeOffset.UnixEpoch);

    private UpdatesViewModel Create()
    {
        _connection.On<SettingsDto>(IpcMethods.SettingsGet, () => new SettingsDto(new Dictionary<string, string> { [Key] = _stored }));
        _connection.On<SettingsDto, OperationResponse>(IpcMethods.SettingsSet, settings =>
        {
            if (!_acceptSave)
            {
                return new OperationResponse(false, ["Refused."]);
            }

            _saved.Add(settings.Values);
            return new OperationResponse(true, []);
        });
        _connection.On<OperationResponse>(IpcMethods.UpdatesInstall, () => _installAnswer);
        _connection.On<UpdateStatusDto>(IpcMethods.UpdatesCheck, () => _checkAnswer);
        return new UpdatesViewModel(_connection, _snackbar);
    }

    private static UpdateStatusDto State(UpdateState state, string? error = null) =>
        new(state, "1.5.5", "1.6.0", "Calmer banner.\nSmaller fixes.", error);

    [Fact]
    public void Nothing_is_shown_while_there_is_no_update()
    {
        UpdatesViewModel vm = Create();

        Assert.False(vm.IsBannerVisible);
        Assert.False(vm.ShowInstall);
        Assert.False(vm.ShowRetry);
    }

    [Theory]
    [InlineData(UpdateState.UpdateAvailable)]
    [InlineData(UpdateState.Downloading)]
    public void A_found_update_shows_the_version_and_that_it_is_downloading_without_an_install_button(UpdateState state)
    {
        UpdatesViewModel vm = Create();

        _connection.PushUpdate(State(state));

        Assert.True(vm.IsBannerVisible);
        Assert.Equal("Version 1.6.0 is available", vm.Headline);
        Assert.Equal("Downloading", vm.Detail);
        Assert.False(vm.ShowInstall);
    }

    [Fact]
    public void A_ready_update_offers_install_and_exposes_the_notes_for_the_hover()
    {
        UpdatesViewModel vm = Create();

        _connection.PushUpdate(State(UpdateState.Ready));

        Assert.True(vm.ShowInstall);
        Assert.True(vm.CanInstall);
        Assert.Equal("Version 1.6.0 is available", vm.Headline);
        Assert.Equal(string.Empty, vm.Detail);
        Assert.True(vm.HasNotes);
        Assert.Equal("Calmer banner.\nSmaller fixes.", vm.Notes);
    }

    [Fact]
    public void A_ready_update_is_one_button_naming_the_version_and_no_note()
    {
        UpdatesViewModel vm = Create();

        _connection.PushUpdate(State(UpdateState.Ready));

        Assert.Equal("Update to 1.6.0", vm.ActionLabel);
        Assert.False(vm.ShowNote);
    }

    [Theory]
    [InlineData(UpdateState.Downloading)]
    [InlineData(UpdateState.Installing)]
    [InlineData(UpdateState.Failed)]
    public void Progress_and_failure_are_told_in_the_note_not_the_button(UpdateState state)
    {
        UpdatesViewModel vm = Create();

        _connection.PushUpdate(State(state, "x"));

        Assert.True(vm.ShowNote);
        Assert.NotEmpty(vm.NoteText);
    }

    [Fact]
    public void A_ready_update_explains_in_the_note_why_it_cannot_be_installed_during_a_session()
    {
        UpdatesViewModel vm = Create();
        _connection.PushUpdate(State(UpdateState.Ready));

        _connection.Push(Snapshots.Active(TimeSpan.FromHours(1)));

        Assert.True(vm.ShowNote);
        Assert.Equal("You can install it after the session ends", vm.NoteText);
    }

    [Fact]
    public void Install_is_disabled_and_explained_while_a_session_runs()
    {
        UpdatesViewModel vm = Create();
        _connection.PushUpdate(State(UpdateState.Ready));

        _connection.Push(Snapshots.Active(TimeSpan.FromHours(1)));

        Assert.True(vm.ShowInstall);
        Assert.False(vm.CanInstall);
        Assert.Equal("You can install it after the session ends", vm.Detail);
    }

    [Fact]
    public void Install_is_disabled_while_the_service_is_unreachable()
    {
        UpdatesViewModel vm = Create();
        _connection.PushUpdate(State(UpdateState.Ready));

        _connection.SetConnected(false);

        Assert.False(vm.CanInstall);
    }

    [Fact]
    public async Task Pressing_install_asks_the_service_to_install()
    {
        UpdatesViewModel vm = Create();
        _connection.PushUpdate(State(UpdateState.Ready));

        await vm.InstallCommand.ExecuteAsync(null);

        Assert.Equal(1, _connection.CallCount(IpcMethods.UpdatesInstall));
        Assert.Empty(_snackbar.Shown);
    }

    [Fact]
    public async Task A_refused_install_is_explained_in_a_snackbar()
    {
        _installAnswer = new OperationResponse(false, ["An update can't be installed while a session is running."]);
        UpdatesViewModel vm = Create();
        _connection.PushUpdate(State(UpdateState.Ready));

        await vm.InstallCommand.ExecuteAsync(null);

        (string title, string message, _) = Assert.Single(_snackbar.Shown);
        Assert.Equal("The update was not started", title);
        Assert.Equal("An update can't be installed while a session is running.", message);
    }

    [Fact]
    public void An_installing_update_says_so_and_offers_nothing_to_press()
    {
        UpdatesViewModel vm = Create();

        _connection.PushUpdate(State(UpdateState.Installing));

        Assert.Equal("Installing version 1.6.0", vm.Headline);
        Assert.Equal("Windows Detox restarts when it is done", vm.Detail);
        Assert.False(vm.ShowInstall);
        Assert.False(vm.ShowRetry);
    }

    [Fact]
    public void A_failed_update_shows_the_reason_and_offers_to_try_again()
    {
        UpdatesViewModel vm = Create();

        _connection.PushUpdate(State(UpdateState.Failed, "The downloaded installer did not match its checksum and was discarded."));

        Assert.True(vm.IsBannerVisible);
        Assert.Equal("Version 1.6.0 could not be installed", vm.Headline);
        Assert.Equal("The downloaded installer did not match its checksum and was discarded.", vm.Detail);
        Assert.True(vm.ShowRetry);
        Assert.True(vm.CanCheck);
    }

    [Fact]
    public async Task Trying_again_checks_for_updates()
    {
        UpdatesViewModel vm = Create();
        _connection.PushUpdate(State(UpdateState.Failed, "x"));

        await vm.CheckCommand.ExecuteAsync(null);

        Assert.Equal(1, _connection.CallCount(IpcMethods.UpdatesCheck));
    }

    [Fact]
    public async Task A_check_without_news_says_the_app_is_up_to_date()
    {
        UpdatesViewModel vm = Create();

        await vm.CheckCommand.ExecuteAsync(null);

        Assert.Equal("Windows Detox 1.5.5 is up to date", vm.CheckStatus);
        Assert.False(vm.IsBannerVisible);
    }

    [Fact]
    public async Task A_check_that_could_not_complete_says_why_without_raising_the_banner()
    {
        _checkAnswer = new UpdateStatusDto(UpdateState.Idle, "1.5.5", Error: "Could not reach GitHub.");
        UpdatesViewModel vm = Create();

        await vm.CheckCommand.ExecuteAsync(null);

        Assert.Equal("Could not check for updates: Could not reach GitHub.", vm.CheckStatus);
        Assert.False(vm.IsBannerVisible);
    }

    [Fact]
    public void Checking_is_not_offered_while_an_update_is_downloading_or_installing()
    {
        UpdatesViewModel vm = Create();
        Assert.True(vm.CanCheck);

        _connection.PushUpdate(State(UpdateState.Downloading));
        Assert.False(vm.CanCheck);

        _connection.PushUpdate(State(UpdateState.Installing));
        Assert.False(vm.CanCheck);
    }

    [Fact]
    public void The_automatic_check_switch_shows_the_stored_value_without_saving_it_back()
    {
        _stored = "off";

        UpdatesViewModel vm = Create();

        Assert.False(vm.AutoCheck);
        Assert.Empty(_saved);
    }

    [Fact]
    public void Flipping_the_automatic_check_switch_saves_only_that_setting()
    {
        UpdatesViewModel vm = Create();

        vm.AutoCheck = false;

        IReadOnlyDictionary<string, string> saved = Assert.Single(_saved);
        Assert.Equal(new Dictionary<string, string> { [Key] = "off" }, saved);
    }

    [Fact]
    public void A_refused_save_puts_the_automatic_check_switch_back()
    {
        _acceptSave = false;
        UpdatesViewModel vm = Create();

        vm.AutoCheck = false;

        Assert.True(vm.AutoCheck);
    }

    [Fact]
    public void The_automatic_check_switch_is_locked_while_a_session_runs()
    {
        UpdatesViewModel vm = Create();
        Assert.True(vm.CanChangeAutoCheck);

        _connection.Push(Snapshots.Active(TimeSpan.FromHours(1)));

        Assert.False(vm.CanChangeAutoCheck);
    }
}
