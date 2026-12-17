using Android.App;
using Android.Content.PM;
using Avalonia.Android;

namespace Blocker.App.Android;

/// <summary>The launcher activity hosting the shell's single view.</summary>
[Activity(
    Label = "WindowsDetox",
    Theme = "@style/Theme.AppCompat.NoActionBar",
    MainLauncher = true,
    ConfigurationChanges = ConfigChanges.Orientation | ConfigChanges.ScreenSize | ConfigChanges.UiMode)]
internal sealed class MainActivity : AvaloniaMainActivity
{
}
