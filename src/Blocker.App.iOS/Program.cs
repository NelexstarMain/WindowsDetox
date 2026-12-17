using UIKit;

namespace Blocker.App.iOS;

/// <summary>Process entry point of the iOS head.</summary>
internal static class Program
{
    /// <summary>Hands control to UIKit with <see cref="AppDelegate"/>.</summary>
    /// <param name="args">Command-line arguments.</param>
    public static void Main(string[] args) => UIApplication.Main(args, null, typeof(AppDelegate));
}
