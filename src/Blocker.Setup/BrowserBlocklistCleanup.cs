using System.Globalization;
using System.Security;
using Microsoft.Win32;

namespace Blocker.Setup;

/// <summary>
/// Lifts the website blocks the service wrote into the browser policies (see <c>RegistryBrowserBlocklist</c> in <c>Blocker.Platform.Windows</c>):
/// the numbered values of the <c>URLBlocklist</c> keys of Chrome, Edge and Brave and of Firefox's <c>WebsiteFilter\Block</c>, and the keys that
/// become empty. Everything else below the policy roots stays.
/// </summary>
internal static class BrowserBlocklistCleanup
{
    private const string FirefoxFilter = @"SOFTWARE\Policies\Mozilla\Firefox\WebsiteFilter";

    private static readonly string[] ListKeys =
    [
        @"SOFTWARE\Policies\Google\Chrome\URLBlocklist",
        @"SOFTWARE\Policies\Microsoft\Edge\URLBlocklist",
        @"SOFTWARE\Policies\BraveSoftware\Brave\URLBlocklist",
        FirefoxFilter + @"\Block",
    ];

    /// <summary>Removes the blocklist values.</summary>
    /// <returns><see langword="true"/> when every key was cleaned; <see langword="false"/> when the registry refused a change.</returns>
    public static bool Clear()
    {
        try
        {
            using RegistryKey root = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
            foreach (string path in ListKeys)
            {
                RemoveNumberedValues(root, path);
                DeleteIfEmpty(root, path);
            }

            DeleteIfEmpty(root, FirefoxFilter);
            return true;
        }
        catch (Exception ex) when (ex is SecurityException or UnauthorizedAccessException or IOException)
        {
            return false;
        }
    }

    private static void RemoveNumberedValues(RegistryKey root, string path)
    {
        using RegistryKey? key = root.OpenSubKey(path, writable: true);
        if (key is null)
        {
            return;
        }

        foreach (string name in key.GetValueNames().Where(static n => int.TryParse(n, NumberStyles.None, CultureInfo.InvariantCulture, out _)))
        {
            key.DeleteValue(name, throwOnMissingValue: false);
        }
    }

    private static void DeleteIfEmpty(RegistryKey root, string path)
    {
        using (RegistryKey? key = root.OpenSubKey(path, writable: false))
        {
            if (key is null || key.SubKeyCount != 0 || key.ValueCount != 0)
            {
                return;
            }
        }

        root.DeleteSubKey(path, throwOnMissingSubKey: false);
    }
}
