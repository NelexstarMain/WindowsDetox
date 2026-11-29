using Blocker.Core.ServiceHost;
using Blocker.Core.Updates;
using SetupMarker = Blocker.Setup.UpgradeMarker;
using SetupUpgradeCheck = Blocker.Setup.ServiceUpgradeCheck;

namespace Blocker.Core.Tests.Updates;

public sealed class UpgradeContractTests
{
    [Fact]
    public void Setup_and_the_service_agree_on_the_marker_file_and_its_format()
    {
        Assert.Equal(UpgradeMarker.FileName, SetupMarker.FileName);
        Assert.True(UpgradeMarker.TryParse(SetupMarker.Format("1.6.0"), out ReleaseVersion version));
        Assert.Equal(new ReleaseVersion(1, 6, 0), version);
    }

    [Theory]
    [InlineData("1.6.0")]
    [InlineData("1.6.0\n")]
    [InlineData("\ufeff1.6.0\r\n")]
    [InlineData("v1.6.0")]
    public void The_marker_holds_one_version(string text)
    {
        Assert.True(UpgradeMarker.TryParse(text, out ReleaseVersion version));

        Assert.Equal(new ReleaseVersion(1, 6, 0), version);
    }

    [Theory]
    [InlineData("")]
    [InlineData("garbage")]
    [InlineData("1.6.0\n1.7.0")]
    [InlineData("1.6")]
    public void Anything_else_is_not_a_marker(string text)
    {
        Assert.False(UpgradeMarker.TryParse(text, out _));
    }

    [Fact]
    public void The_installer_exit_code_for_a_running_session_is_the_one_the_service_expects()
    {
        Assert.Equal(UpdateSource.InstallerSessionActiveExitCode, SetupUpgradeCheck.SessionActiveExitCode);
    }

    [Fact]
    public void A_service_that_does_not_know_the_upgrade_command_is_recognized_as_legacy()
    {
        Assert.True(SetupUpgradeCheck.IsLegacyService(2));
        Assert.False(SetupUpgradeCheck.IsLegacyService(0));
        Assert.False(SetupUpgradeCheck.IsLegacyService(3));
    }

    [Fact]
    public void Preparing_the_upgrade_succeeds_only_on_exit_code_zero()
    {
        SetupUpgradeCheck.EnsureSucceeded(0);

        Blocker.Setup.SetupException session = Assert.Throws<Blocker.Setup.SetupException>(() => SetupUpgradeCheck.EnsureSucceeded(3));
        Assert.Equal("A detox session is running. Update after it ends.", session.Message);
        Assert.Equal(UpdateSource.InstallerSessionActiveExitCode, session.ExitCode);
        Assert.Equal(1, Assert.Throws<Blocker.Setup.SetupException>(() => SetupUpgradeCheck.EnsureSucceeded(5)).ExitCode);
        Assert.Contains("code 5", Assert.Throws<Blocker.Setup.SetupException>(() => SetupUpgradeCheck.EnsureSucceeded(5)).Message, StringComparison.Ordinal);
        Assert.Contains("Nothing was changed", Assert.Throws<Blocker.Setup.SetupException>(() => SetupUpgradeCheck.EnsureSucceeded(1)).Message, StringComparison.Ordinal);
    }

    [Fact]
    public void The_updates_directory_lives_inside_the_protected_data_root()
    {
        BlockerPaths paths = BlockerPaths.Create(@"C:\ProgramData", @"C:\Program Files\WindowsDetox");

        Assert.Equal(Path.Combine(paths.DataRoot, "updates"), paths.UpdatesDirectory);
        Assert.Equal(Path.Combine(paths.InstallDirectory, "Blocker.UI.exe"), paths.UiExecutablePath);
    }

    [Fact]
    public void Automatic_checks_are_on_by_default_and_only_the_literal_off_turns_them_off()
    {
        Assert.Equal("on", ServiceSettingKeys.Defaults[ServiceSettingKeys.UpdatesAutoCheck]);
        Assert.True(ServiceSettingKeys.ChecksForUpdates(ServiceSettingKeys.Defaults));
        Assert.True(ServiceSettingKeys.ChecksForUpdates(new Dictionary<string, string>()));
        Assert.False(ServiceSettingKeys.ChecksForUpdates(new Dictionary<string, string> { [ServiceSettingKeys.UpdatesAutoCheck] = "off" }));
    }

    [Theory]
    [InlineData("on", 0)]
    [InlineData("off", 0)]
    [InlineData("yes", 1)]
    [InlineData("", 1)]
    public void The_automatic_check_setting_accepts_on_and_off_only(string value, int errors)
    {
        Assert.Equal(errors, ServiceSettingKeys.Validate(new Dictionary<string, string> { [ServiceSettingKeys.UpdatesAutoCheck] = value }).Count);
    }
}
