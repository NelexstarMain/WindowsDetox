using Blocker.Core.Abstractions;
using Blocker.Core.Policy;
using Blocker.Core.Ports;
using Blocker.Sdk.Model;
using Microsoft.Extensions.Logging;

namespace Blocker.Core.Orchestration;

/// <summary>
/// What both enforcers (the session coordinator and the all-day app rules) need to judge and block a started process: its image path when the
/// monitor did not report one, its package, its hash, a descriptor for events and plugins, and the block screen in the user's session, shown at
/// most once per image within <see cref="BlockScreenDedupeWindow"/>. Every port call is guarded: a failure is logged and reads as "unknown".
/// Each enforcer owns one instance, so dedupe and hash give-ups are not shared between them.
/// </summary>
/// <param name="controller">Reads image paths and package names.</param>
/// <param name="launcher">Shows the block screen in the user's session.</param>
/// <param name="hasher">Cached SHA-256 of images.</param>
/// <param name="blockNotice">Whether a block shows the block screen.</param>
/// <param name="time">Time source for dedupe, give-ups and the hash timeout.</param>
/// <param name="logger">The owning enforcer's logger.</param>
internal sealed partial class ProcessAdmission(
    IProcessController controller,
    IUserSessionLauncher launcher,
    FileHasher hasher,
    BlockNoticeSwitch blockNotice,
    TimeProvider time,
    ILogger logger)
{
    /// <summary>How long the block screen is not shown again for the same image.</summary>
    internal static readonly TimeSpan BlockScreenDedupeWindow = TimeSpan.FromMinutes(2);

    /// <summary>Longest a bounded hash may take before the image counts as unrecognized.</summary>
    internal static readonly TimeSpan HashTimeout = TimeSpan.FromSeconds(2);

    /// <summary>Largest image a bounded hash reads; a bigger one is not recognized by hash.</summary>
    internal const long MaxHashBytes = 512L * 1024 * 1024;

    private const int MaxRemembered = 256;
    private static readonly TimeSpan HashRetryDelay = TimeSpan.FromMinutes(1);
    private static readonly long MaxFileTime = DateTime.MaxValue.ToFileTimeUtc();

    private readonly Lock _blockScreenGate = new();
    private readonly Dictionary<string, long> _blockScreens = new(StringComparer.Ordinal);
    private readonly Lock _hashGate = new();
    private readonly Dictionary<string, long> _hashGiveUps = new(StringComparer.Ordinal);

    /// <summary>Asks the system for the image of a process the monitor reported without one.</summary>
    public string? TryResolveImage(ProcessInfo process)
    {
        try
        {
            return controller.TryGetImagePath(process.ProcessId, process.StartTimeTicks) is { Length: > 0 } image ? image : null;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            LogStepFailed(logger, ex, "Resolving an image path by process id");
            return null;
        }
    }

    /// <summary>Reads the package family name of a packaged app, or <see langword="null"/>.</summary>
    public string? TryGetPackage(int processId)
    {
        try
        {
            return controller.GetPackageFamilyName(processId);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            LogStepFailed(logger, ex, "Reading the package family name");
            return null;
        }
    }

    /// <summary>Hashes the whole image. A failure yields no hash, so nothing is allowed by hash (fail closed).</summary>
    public async ValueTask<string?> HashAsync(string path, CancellationToken cancellationToken)
    {
        try
        {
            return await hasher.GetSha256Async(path, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            LogStepFailed(logger, ex, "Hashing an image");
            return null;
        }
    }

    /// <summary>
    /// Hashes an image within limits: only a file on a local drive (a share or device path is never opened) and outside the trusted system
    /// directory, no larger than <see cref="MaxHashBytes"/>, and for no longer than <see cref="HashTimeout"/>. An image that timed out is not
    /// tried again for a minute, so a stalled disk does not cost the timeout on every pass. No hash means the app is not recognized by hash.
    /// </summary>
    public async ValueTask<string?> HashWithinLimitsAsync(string path, CriticalProcesses critical, CancellationToken cancellationToken)
    {
        if (!WinPath.IsLocalDrivePath(path) || critical.IsInTrustedSystemDirectory(path) || IsHashGivenUp(path))
        {
            return null;
        }

        using var timeout = new CancellationTokenSource(HashTimeout, time);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeout.Token);
        try
        {
            return await hasher.GetSha256Async(path, MaxHashBytes, linked.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (timeout.IsCancellationRequested && !cancellationToken.IsCancellationRequested)
        {
            GiveUpHashing(path);
            LogHashTimedOut(logger, path, HashTimeout.TotalSeconds);
            return null;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            LogStepFailed(logger, ex, "Hashing an image");
            return null;
        }
    }

    /// <summary>Describes a process for events and plugins; an unknown start time reads as now.</summary>
    public ProcessDescriptor Describe(ProcessInfo process, string? sha256, string? package)
    {
        string path = process.ImagePath ?? "";
        DateTimeOffset started = process.StartTimeTicks > 0 && process.StartTimeTicks <= MaxFileTime
            ? new DateTimeOffset(DateTime.FromFileTimeUtc(process.StartTimeTicks), TimeSpan.Zero)
            : time.GetUtcNow();
        return new ProcessDescriptor(process.ProcessId, process.ParentProcessId, path[(path.LastIndexOfAny(['\\', '/']) + 1)..], path, sha256, package, started);
    }

    /// <summary>
    /// Shows the block screen for a blocked image in the active user session, unless the notice is off or the same image (the same process
    /// when the image is unknown) was shown within <see cref="BlockScreenDedupeWindow"/>.
    /// </summary>
    public void ShowBlockScreen(string stubExecutablePath, string image, int processId, VerdictReason reason)
    {
        if (!blockNotice.Enabled || !TryReserveBlockScreen(image.Length == 0 ? $"pid:{processId}" : WinPath.Normalize(image)))
        {
            return;
        }

        try
        {
            string arguments = $"--blocked \"{image.Replace("\"", string.Empty, StringComparison.Ordinal)}\" --reason {reason}";
            if (launcher.LaunchInActiveSession(stubExecutablePath, arguments) is null)
            {
                LogNoUserSession(logger);
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            LogStepFailed(logger, ex, "Launching the block screen");
        }
    }

    /// <summary>Forgets which block screens were shown, so the next block of any image shows one again.</summary>
    public void ForgetBlockScreens()
    {
        lock (_blockScreenGate)
        {
            _blockScreens.Clear();
        }
    }

    private bool TryReserveBlockScreen(string key)
    {
        long now = time.GetTimestamp();
        lock (_blockScreenGate)
        {
            if (_blockScreens.TryGetValue(key, out long last) && time.GetElapsedTime(last, now) < BlockScreenDedupeWindow)
            {
                return false;
            }

            _blockScreens[key] = now;
            if (_blockScreens.Count > MaxRemembered)
            {
                foreach (string stale in _blockScreens.Where(p => time.GetElapsedTime(p.Value, now) >= BlockScreenDedupeWindow).Select(static p => p.Key).ToList())
                {
                    _ = _blockScreens.Remove(stale);
                }
            }

            return true;
        }
    }

    private bool IsHashGivenUp(string path)
    {
        lock (_hashGate)
        {
            return _hashGiveUps.TryGetValue(WinPath.Normalize(path), out long since) && time.GetElapsedTime(since) < HashRetryDelay;
        }
    }

    private void GiveUpHashing(string path)
    {
        lock (_hashGate)
        {
            if (_hashGiveUps.Count >= MaxRemembered)
            {
                _hashGiveUps.Clear(); // bounded: forgetting at worst repeats one timeout
            }

            _hashGiveUps[WinPath.Normalize(path)] = time.GetTimestamp();
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Hashing {Image} took longer than {Seconds} s and was given up; it is not recognized by hash for a minute.")]
    private static partial void LogHashTimedOut(ILogger logger, string image, double seconds);

    [LoggerMessage(Level = LogLevel.Warning, Message = "No user is logged on; the block screen was not shown.")]
    private static partial void LogNoUserSession(ILogger logger);

    [LoggerMessage(Level = LogLevel.Error, Message = "{Step} failed.")]
    private static partial void LogStepFailed(ILogger logger, Exception exception, string step);
}
