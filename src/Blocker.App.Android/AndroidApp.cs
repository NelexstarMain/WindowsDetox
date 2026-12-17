using Android.App;
using Android.Runtime;
using Avalonia;
using Avalonia.Android;
using Blocker.UI;

namespace Blocker.App.Android;

/// <summary>The Android application: starts Avalonia with the shared <see cref="HeadApp"/>.</summary>
[Application]
internal sealed class AndroidApp : AvaloniaAndroidApplication<HeadApp>
{
    /// <summary>Creates the application; called by the Android runtime.</summary>
    /// <param name="javaReference">The Java peer.</param>
    /// <param name="transfer">Ownership of the peer handle.</param>
    public AndroidApp(IntPtr javaReference, JniHandleOwnership transfer)
        : base(javaReference, transfer)
    {
    }

    /// <inheritdoc />
    protected override AppBuilder CustomizeAppBuilder(AppBuilder builder) => base.CustomizeAppBuilder(builder).WithInterFont();
}
