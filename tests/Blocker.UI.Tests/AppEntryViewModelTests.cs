using Blocker.Contracts;
using Blocker.UI.ViewModels;

namespace Blocker.UI.Tests;

public sealed class AppEntryViewModelTests
{
    private static AppEntryViewModel Row(string path, string? hash, string? package = null) =>
        new(new InstalledAppDto("App", path, hash, package, null, AppSourceDto.StartMenu));

    [Fact]
    public void An_updated_app_with_a_new_hash_still_matches_its_stored_entry()
    {
        var stored = new AllowlistEntryDto("App", @"C:\Apps\Chat\app-1.0.9\chat.exe", "aa", null);

        Assert.True(Row(@"C:\Apps\Chat\app-1.0.9\chat.exe", "bb").Matches(stored));
        Assert.True(Row(@"C:\Apps\Chat\app-1.0.10\chat.exe", "bb").Matches(stored));
        Assert.False(Row(@"C:\Apps\Other\chat.exe", "bb").Matches(stored));
    }

    [Fact]
    public void Package_families_decide_when_both_have_one()
    {
        var stored = new AllowlistEntryDto("App", @"C:\Apps\host.exe", null, "Pkg.A_abc");

        Assert.True(Row(@"C:\Apps\host.exe", null, "pkg.a_ABC").Matches(stored));
        Assert.False(Row(@"C:\Apps\host.exe", null, "Pkg.B_abc").Matches(stored));
    }
}
