using Avalonia;
using Avalonia.iOS;
using Blocker.UI;
using Foundation;

namespace Blocker.App.iOS;

/// <summary>The iOS application delegate: starts Avalonia with the shared <see cref="HeadApp"/>.</summary>
[Register("AppDelegate")]
internal sealed class AppDelegate : AvaloniaAppDelegate<HeadApp>
{
    /// <inheritdoc />
    protected override AppBuilder CustomizeAppBuilder(AppBuilder builder) => base.CustomizeAppBuilder(builder).WithInterFont();
}
