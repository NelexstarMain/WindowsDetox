using System.ComponentModel;
using System.Diagnostics;
using System.IO.Compression;
using System.Reflection;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace Blocker.Setup;

/// <summary>Install, upgrade and uninstall steps. Only our own executables are started; never a shell.</summary>
internal sealed partial class SetupEngine(IProgress<string> progress)
{
    public const string ProductName = "Windows Detox";
    private const string UninstallKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\WindowsDetox";
    private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string AgentValueName = "WindowsDetoxAgent";
    private static readonly string[] OwnProcesses = ["Blocker.UI", "Blocker.Stub", "Blocker.PluginHost"];

    public static string InstallDirectory { get; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "WindowsDetox");

    private static string DataDirectory { get; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "WindowsDetox");

    private static string PluginDataDirectory { get; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "WindowsDetox.PluginData");

    private static string ShortcutPath { get; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms), ProductName + ".lnk");

    private static string ServiceExe => Path.Combine(InstallDirectory, "Blocker.Service.exe");

    private static string UiExe => Path.Combine(InstallDirectory, "Blocker.UI.exe");

    public static string Version { get; } = typeof(SetupEngine).Assembly.GetName().Version?.ToString(3) ?? "1.0.0";

    /// <summary>Gets whether this executable carries the application payload (the downloadable installer).</summary>
    public static bool HasPayload => typeof(SetupEngine).Assembly.GetManifestResourceInfo("payload.zip") is not null;

    public static bool IsInstalled => File.Exists(ServiceExe);

    /// <summary>
    /// When the uninstaller runs from the install directory, copies that directory to %TEMP%, starts the copy with the same
    /// arguments and returns <see langword="true"/>: the caller exits so none of the install directory stays in use.
    /// </summary>
    public static bool TryRelocateUninstaller(IReadOnlyList<string> args)
    {
        string? self = Environment.ProcessPath;
        if (self is null || args.Contains(RelocatedFlag, StringComparer.OrdinalIgnoreCase)
            || !self.StartsWith(InstallDirectory + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        string temp = Path.Combine(Path.GetTempPath(), "WindowsDetox-Uninstall-" + Guid.NewGuid().ToString("N"));
        foreach (string file in Directory.EnumerateFiles(InstallDirectory, "*", SearchOption.AllDirectories))
        {
            string target = Path.Combine(temp, Path.GetRelativePath(InstallDirectory, file));
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(file, target);
        }

        var info = new ProcessStartInfo(Path.Combine(temp, Path.GetFileName(self))) { UseShellExecute = false, WorkingDirectory = temp };
        foreach (string arg in args.Append(RelocatedFlag))
        {
            info.ArgumentList.Add(arg);
        }

        using Process? _ = Process.Start(info);
        return true;
    }

    /// <summary>Schedules the relocated uninstaller copy for deletion at the next restart (it is running, so it cannot delete itself now).</summary>
    public static void ScheduleOwnCopyForDeletion()
    {
        string? dir = Path.GetDirectoryName(Environment.ProcessPath);
        if (dir is null || !Path.GetFileName(dir).StartsWith("WindowsDetox-Uninstall-", StringComparison.Ordinal))
        {
            return;
        }

        // Never delete now: the runtime loads some of these files lazily, even during shutdown.
        foreach (string path in Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories)
            .Concat(Directory.EnumerateDirectories(dir, "*", SearchOption.AllDirectories).OrderByDescending(d => d.Length))
            .Append(dir))
        {
            _ = MoveFileEx(path, null, MoveFileDelayUntilReboot);
        }
    }

    private const string RelocatedFlag = "--relocated";

    /// <summary>Installs, or upgrades in place when an installation exists.</summary>
    /// <param name="ct">Cancellation.</param>
    /// <returns>A task that completes when the installation is current.</returns>
    public async Task InstallAsync(CancellationToken ct)
    {
        if (IsInstalled)
        {
            await UpgradeAsync(ct).ConfigureAwait(false);
            return;
        }

        StopOwnProcesses();
        await CopyRegisterAndShortcutAsync(ct).ConfigureAwait(false);
    }

    /// <summary>
    /// Replaces the program files of an existing installation without uninstalling it: no rollback, and no removal of services, data, settings,
    /// the rollback journal or any registry value except the ones this installer owns. Refused while a detox session runs. The new service tells
    /// a finished upgrade from an interrupted one by the marker written before the services stop, and starts the user's agent again.
    /// </summary>
    private async Task UpgradeAsync(CancellationToken ct)
    {
        progress.Report("Preparing the update...");
        int prepared = await RunServiceCommandAsync("--prepare-upgrade", ct).ConfigureAwait(false);
        if (ServiceUpgradeCheck.IsLegacyService(prepared))
        {
            await ReplaceLegacyInstallationAsync(ct).ConfigureAwait(false);
            return;
        }

        ServiceUpgradeCheck.EnsureSucceeded(prepared);
        StopOwnProcesses();
        WriteUpgradeMarker();
        try
        {
            await CopyRegisterAndShortcutAsync(ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is SetupException or IOException or UnauthorizedAccessException or Win32Exception or InvalidOperationException)
        {
            await TryRestartServicesAsync().ConfigureAwait(false);
            throw;
        }
    }

    /// <summary>
    /// An installation whose service predates <c>--prepare-upgrade</c> can only be replaced through its <c>--uninstall</c>, which also deletes the
    /// plugin data directory; that directory is copied aside first and copied back into the fresh one.
    /// </summary>
    private async Task ReplaceLegacyInstallationAsync(CancellationToken ct)
    {
        progress.Report("Removing the previous version...");
        string backup = PluginDataDirectory + ".upgrade-backup";
        CopyDirectory(PluginDataDirectory, backup);
        try
        {
            ServiceUninstallCheck.EnsureSucceeded(
                await RunServiceCommandAsync("--uninstall", ct).ConfigureAwait(false),
                "A detox session is running. Update after it ends.",
                "The previous version could not undo all of its changes. Restart Windows and try again.");
        }
        catch (SetupException)
        {
            _ = DeleteTree(backup);
            throw;
        }

        StopOwnProcesses();
        await CopyRegisterAndShortcutAsync(ct).ConfigureAwait(false);
        CopyDirectory(backup, PluginDataDirectory);
        _ = DeleteTree(backup);
    }

    private async Task CopyRegisterAndShortcutAsync(CancellationToken ct)
    {
        progress.Report("Copying files...");
        await Task.Run(ExtractPayload, ct).ConfigureAwait(false);

        progress.Report("Registering services...");
        int install = await RunServiceCommandAsync("--install", ct).ConfigureAwait(false);
        if (install != 0)
        {
            throw new SetupException($"Registering the services failed (code {install}). Details: {Path.Combine(DataDirectory, "logs")}");
        }

        progress.Report("Adding shortcuts...");
        using (RegistryKey run = OpenMachineKey(RunKeyPath))
        {
            run.SetValue(AgentValueName, $"\"{UiExe}\" --agent");
        }

        Shortcut.Create(ShortcutPath, UiExe, InstallDirectory, "Distraction blocker with detox sessions");
        WriteUninstallEntry();
        progress.Report("Done.");
    }

    private void WriteUpgradeMarker()
    {
        string updates = Path.Combine(DataDirectory, "updates");
        _ = Directory.CreateDirectory(updates);
        File.WriteAllText(Path.Combine(updates, UpgradeMarker.FileName), UpgradeMarker.Format(Version));
    }

    private async Task TryRestartServicesAsync()
    {
        progress.Report("The update failed; restarting the services.");
        try
        {
            _ = await RunServiceCommandAsync("--install", CancellationToken.None).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is SetupException or IOException or Win32Exception or InvalidOperationException)
        {
            progress.Report($"The services could not be restarted: {ex.Message}");
        }
    }

    private static void CopyDirectory(string source, string target)
    {
        if (!Directory.Exists(source))
        {
            return;
        }

        foreach (string file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
        {
            string destination = Path.Combine(target, Path.GetRelativePath(source, file));
            _ = Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
            File.Copy(file, destination, overwrite: true);
        }
    }

    /// <summary>Uninstalls. Returns <see langword="true"/> when some files are left for removal at the next restart.</summary>
    public async Task<bool> UninstallAsync(CancellationToken ct)
    {
        if (IsInstalled)
        {
            progress.Report("Undoing all changes and removing services...");
            ServiceUninstallCheck.EnsureSucceeded(
                await RunServiceCommandAsync("--uninstall", ct).ConfigureAwait(false),
                "A detox session is running. Uninstall after it ends.",
                "Some changes could not be undone. Restart Windows and run the uninstaller again.");
        }

        StopOwnProcesses();
        progress.Report("Lifting website blocks...");
        if (!BrowserBlocklistCleanup.Clear())
        {
            progress.Report("Some website blocks could not be lifted. Remove the URLBlocklist policy values of your browsers by hand.");
        }

        progress.Report("Removing shortcuts...");
        using (RegistryKey run = OpenMachineKey(RunKeyPath))
        {
            run.DeleteValue(AgentValueName, throwOnMissingValue: false);
        }

        File.Delete(ShortcutPath);
        RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64).DeleteSubKeyTree(UninstallKeyPath, throwOnMissingSubKey: false);

        progress.Report("Removing files...");
        bool pending = await Task.Run(() => DeleteTree(InstallDirectory) | DeleteTree(DataDirectory), ct).ConfigureAwait(false);
        ScheduleOwnCopyForDeletion();
        progress.Report("Done.");
        return pending;
    }

    private static async Task<int> RunServiceCommandAsync(string argument, CancellationToken ct)
    {
        var info = new ProcessStartInfo(ServiceExe, argument)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            WorkingDirectory = InstallDirectory,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        using Process process = Process.Start(info) ?? throw new SetupException("Blocker.Service.exe did not start.");
        Task<string> stdout = process.StandardOutput.ReadToEndAsync(ct);
        Task<string> stderr = process.StandardError.ReadToEndAsync(ct);
        await process.WaitForExitAsync(ct).ConfigureAwait(false);
        await Task.WhenAll(stdout, stderr).ConfigureAwait(false);
        return process.ExitCode;
    }

    private void StopOwnProcesses()
    {
        foreach (Process process in OwnProcesses.SelectMany(Process.GetProcessesByName))
        {
            using (process)
            {
                try
                {
                    string? path = process.MainModule?.FileName;
                    if (path is not null && path.StartsWith(InstallDirectory + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                    {
                        process.Kill();
                        process.WaitForExit(5000);
                    }
                }
                catch (Exception ex) when (ex is Win32Exception or InvalidOperationException)
                {
                    progress.Report($"Could not close {process.ProcessName}: {ex.Message}");
                }
            }
        }
    }

    private static void ExtractPayload()
    {
        using Stream payload = Assembly.GetExecutingAssembly().GetManifestResourceStream("payload.zip")
            ?? throw new SetupException("This installer is damaged: the application files are missing.");
        using var archive = new ZipArchive(payload, ZipArchiveMode.Read);
        string root = Path.GetFullPath(InstallDirectory) + Path.DirectorySeparatorChar;
        Directory.CreateDirectory(root);
        foreach (ZipArchiveEntry entry in archive.Entries)
        {
            string target = Path.GetFullPath(Path.Combine(root, entry.FullName));
            if (!target.StartsWith(root, StringComparison.OrdinalIgnoreCase))
            {
                throw new SetupException("This installer is damaged: invalid file path.");
            }

            if (entry.FullName.EndsWith('/'))
            {
                Directory.CreateDirectory(target);
                continue;
            }

            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            entry.ExtractToFile(target, overwrite: true);
        }
    }

    private static void WriteUninstallEntry()
    {
        long sizeKb = new DirectoryInfo(InstallDirectory).EnumerateFiles("*", SearchOption.AllDirectories).Sum(f => f.Length) / 1024;
        using RegistryKey key = OpenMachineKey(UninstallKeyPath);
        key.SetValue("DisplayName", ProductName);
        key.SetValue("DisplayVersion", Version);
        key.SetValue("Publisher", "WindowsDetox");
        key.SetValue("DisplayIcon", UiExe);
        key.SetValue("InstallLocation", InstallDirectory);
        key.SetValue("UninstallString", $"\"{Path.Combine(InstallDirectory, "Blocker.Setup.exe")}\" --uninstall");
        key.SetValue("EstimatedSize", (int)Math.Min(sizeKb, int.MaxValue), RegistryValueKind.DWord);
        key.SetValue("NoModify", 1, RegistryValueKind.DWord);
        key.SetValue("NoRepair", 1, RegistryValueKind.DWord);
    }

    private static RegistryKey OpenMachineKey(string path) =>
        RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64).CreateSubKey(path, writable: true);

    /// <summary>Deletes a directory tree; files in use (including this uninstaller) are scheduled for removal at restart.</summary>
    private static bool DeleteTree(string directory)
    {
        if (!Directory.Exists(directory))
        {
            return false;
        }

        bool pending = false;
        foreach (string file in Directory.EnumerateFiles(directory, "*", SearchOption.AllDirectories))
        {
            try
            {
                File.SetAttributes(file, FileAttributes.Normal);
                File.Delete(file);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                pending |= MoveFileEx(file, null, MoveFileDelayUntilReboot);
            }
        }

        foreach (string dir in Directory.EnumerateDirectories(directory, "*", SearchOption.AllDirectories).OrderByDescending(d => d.Length).Append(directory))
        {
            try
            {
                Directory.Delete(dir);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                pending |= MoveFileEx(dir, null, MoveFileDelayUntilReboot);
            }
        }

        return pending;
    }

    private const int MoveFileDelayUntilReboot = 0x4;

    [LibraryImport("kernel32.dll", EntryPoint = "MoveFileExW", StringMarshalling = StringMarshalling.Utf16, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool MoveFileEx(string existingFileName, string? newFileName, int flags);
}
