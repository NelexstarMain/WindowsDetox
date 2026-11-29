using Microsoft.Win32;

namespace Blocker.SmokeTest;

/// <summary>
/// Pins the signed-in user's default terminal to the classic console host while the probes run. With Windows Terminal as the default
/// terminal, a console probe started by the Task Scheduler is hosted in WindowsTerminal.exe plus OpenConsole.exe, which the service
/// blocks by design (a bypass tool and an unknown helper). That closes the console and ends the allowlisted probe with 0xC000013A
/// although its own verdict was allow, and only on runs where Windows picks the terminal handoff.
/// </summary>
internal sealed class ClassicConsoleHost
{
    private const string StartupKeyPath = @"Console\%%Startup";
    private const string ClassicHost = "{B23D10C0-E52E-411E-9D5B-C09FDF709C7D}";

    private static readonly string[] ValueNames = ["DelegationConsole", "DelegationTerminal"];

    private readonly Dictionary<string, object?> _previous = [];
    private bool _applied;

    /// <summary>Remembers the current delegation values (once) and points both at the classic console host.</summary>
    public void Apply()
    {
        using RegistryKey key = Registry.CurrentUser.CreateSubKey(StartupKeyPath, writable: true);
        if (!_applied)
        {
            foreach (string name in ValueNames)
            {
                _previous[name] = key.GetValue(name);
            }

            _applied = true;
        }

        foreach (string name in ValueNames)
        {
            key.SetValue(name, ClassicHost, RegistryValueKind.String);
        }
    }

    /// <summary>Puts the remembered values back; values that did not exist are deleted. Does nothing when <see cref="Apply"/> never ran.</summary>
    public void Restore()
    {
        if (!_applied)
        {
            return;
        }

        using RegistryKey key = Registry.CurrentUser.CreateSubKey(StartupKeyPath, writable: true);
        foreach ((string name, object? value) in _previous)
        {
            if (value is null)
            {
                key.DeleteValue(name, throwOnMissingValue: false);
            }
            else
            {
                key.SetValue(name, value, RegistryValueKind.String);
            }
        }

        _applied = false;
    }
}
