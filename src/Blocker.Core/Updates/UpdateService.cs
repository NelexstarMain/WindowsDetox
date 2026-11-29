using System.IO.Abstractions;
using System.Text;
using Blocker.Contracts;
using Microsoft.Extensions.Logging;

namespace Blocker.Core.Updates;

internal sealed record UpdateServiceOptions
{
    public required IFileSystem FileSystem { get; init; }

    public required GitHubReleaseClient Client { get; init; }

    public required IInstallerLauncher Launcher { get; init; }

    public required TimeProvider Time { get; init; }

    public required string UpdatesDirectory { get; init; }

    public required ReleaseVersion CurrentVersion { get; init; }

    public required Func<bool> IsSessionActive { get; init; }

    public required Func<CancellationToken, ValueTask<bool>> AutoCheckEnabled { get; init; }

    public required Func<UpdateStatusDto, CancellationToken, ValueTask> Publish { get; init; }

    public Action? OnUpgraded { get; init; }
}

/// <summary>
/// Looks for a newer release a few times a day, downloads and verifies its installer, and starts it when the user confirms. Updates are never
/// a way around a session: nothing is started while one runs, and the installer checks again before it stops anything.
/// </summary>
internal sealed partial class UpdateService(UpdateServiceOptions options, ILogger<UpdateService> logger) : IAsyncDisposable
{
    public static readonly TimeSpan StartupDelay = TimeSpan.FromMinutes(2);
    public static readonly TimeSpan CheckInterval = TimeSpan.FromHours(6);

    private const string SessionRefusal = "An update can't be installed while a session is running. Install it after the session ends.";

    private readonly SemaphoreSlim _checkGate = new(1, 1);
    private readonly SemaphoreSlim _stateGate = new(1, 1);
    private readonly CancellationTokenSource _stop = new();
    private UpdateStatusDto _status = new(UpdateState.Idle, options.CurrentVersion.ToString());
    private UpdateOffer? _offer;
    private string? _verifiedHash;
    private string? _etag;
    private DateTimeOffset _notBefore;
    private Task _download = Task.CompletedTask;
    private Task _installerWatch = Task.CompletedTask;

    public UpdateStatusDto Status => Volatile.Read(ref _status);

    public Task DownloadCompletion => Volatile.Read(ref _download);

    public Task InstallerWatch => Volatile.Read(ref _installerWatch);

    public string InstallerPath(ReleaseVersion version) => Path.Combine(VersionDirectory(version), UpdateSource.SetupAssetName);

    /// <summary>Settles the outcome of an upgrade that was running when the service last stopped and clears the leftovers of earlier downloads.</summary>
    /// <param name="cancellationToken">Cancellation.</param>
    /// <returns>A task that completes when the state is settled.</returns>
    public async ValueTask StartAsync(CancellationToken cancellationToken)
    {
        IFileSystem fs = options.FileSystem;
        string marker = Path.Combine(options.UpdatesDirectory, UpgradeMarker.FileName);
        ReleaseVersion? unfinished = null;
        try
        {
            if (fs.File.Exists(marker))
            {
                string text = await fs.File.ReadAllTextAsync(marker, cancellationToken).ConfigureAwait(false);
                fs.File.Delete(marker);
                if (UpgradeMarker.TryParse(text, out ReleaseVersion target))
                {
                    if (options.CurrentVersion.CompareTo(target) >= 0)
                    {
                        LogUpgraded(logger, target.ToString());
                        options.OnUpgraded?.Invoke();
                    }
                    else
                    {
                        unfinished = target;
                    }
                }
            }

            PurgeExcept(keep: null);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            LogCleanupFailed(logger, ex);
        }

        if (unfinished is { } version)
        {
            _ = await SetAsync(s => s with
            {
                State = UpdateState.Failed,
                Version = version.ToString(),
                Error = $"The update to {version} did not finish, so version {options.CurrentVersion} is still installed. Your settings and data were not changed.",
            }).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Fetches the latest release and, when it is newer, starts downloading it in the background (<see cref="DownloadCompletion"/>). A check
    /// that fails leaves the state alone and reports why in <see cref="UpdateStatusDto.Error"/>; nothing here ever throws for a network problem.
    /// </summary>
    /// <param name="cancellationToken">Cancellation.</param>
    /// <returns>The state after the check.</returns>
    public async ValueTask<UpdateStatusDto> CheckAsync(CancellationToken cancellationToken)
    {
        await _checkGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (Status.State is UpdateState.UpdateAvailable or UpdateState.Downloading or UpdateState.Installing)
            {
                return Status;
            }

            DateTimeOffset now = options.Time.GetUtcNow();
            if (now < _notBefore)
            {
                return await SetAsync(s => WithCheckError(s, "GitHub is limiting requests right now. Try again later.")).ConfigureAwait(false);
            }

            LatestReleaseResult result = await options.Client.FetchLatestAsync(_etag, now, cancellationToken).ConfigureAwait(false);
            return await ApplyAsync(result, now).ConfigureAwait(false);
        }
        finally
        {
            _ = _checkGate.Release();
        }
    }

    /// <summary>Starts the installer of the ready update after checking everything once more; refuses while a session or emergency pass runs.</summary>
    /// <param name="cancellationToken">Cancellation.</param>
    /// <returns>Whether the installer started, and why not.</returns>
    public async ValueTask<OperationResponse> InstallAsync(CancellationToken cancellationToken)
    {
        if (options.IsSessionActive())
        {
            return Refused(SessionRefusal);
        }

        if (Status.State != UpdateState.Ready || _offer is not { } offer || _verifiedHash is not { } expected)
        {
            return Refused("No update is ready to install.");
        }

        string path = InstallerPath(offer.Version);
        LaunchAttempt attempt;
        try
        {
            attempt = await Task.Run(() => VerifyAndLaunch(path, expected), cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            LogLaunchFailed(logger, ex);
            await FailAsync("The installer could not be started.").ConfigureAwait(false);
            return Refused("The installer could not be started.");
        }

        switch (attempt.Outcome)
        {
            case LaunchOutcome.SessionActive:
                return Refused(SessionRefusal);
            case LaunchOutcome.Tampered:
                DeleteQuietly(path);
                await FailAsync("The downloaded installer changed on disk and was discarded. Check for updates to download it again.").ConfigureAwait(false);
                return Refused("The downloaded installer changed on disk and was discarded.");
            default:
                _ = await SetAsync(s => s with { State = UpdateState.Installing, Error = null }).ConfigureAwait(false);
                _installerWatch = WatchInstallerAsync(attempt.Process!, _stop.Token);
                return new OperationResponse(true, []);
        }
    }

    /// <summary>Checks after <see cref="StartupDelay"/> and then every <see cref="CheckInterval"/> while automatic checks are on.</summary>
    /// <param name="cancellationToken">Stops the loop.</param>
    /// <returns>A task that completes when cancelled.</returns>
    public async Task RunAsync(CancellationToken cancellationToken)
    {
        try
        {
            await Task.Delay(StartupDelay, options.Time, cancellationToken).ConfigureAwait(false);
            while (true)
            {
                if (await options.AutoCheckEnabled(cancellationToken).ConfigureAwait(false))
                {
                    await CheckQuietlyAsync(cancellationToken).ConfigureAwait(false);
                }

                TimeSpan untilAllowed = _notBefore - options.Time.GetUtcNow();
                await Task.Delay(untilAllowed > CheckInterval ? untilAllowed : CheckInterval, options.Time, cancellationToken).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            LogLoopStopped(logger);
        }
    }

    public async ValueTask DisposeAsync()
    {
        await _stop.CancelAsync().ConfigureAwait(false);
        foreach (Task task in new[] { DownloadCompletion, InstallerWatch })
        {
            try
            {
                await task.ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                continue;
            }
        }

        _stop.Dispose();
    }

    private async Task CheckQuietlyAsync(CancellationToken cancellationToken)
    {
        try
        {
            _ = await CheckAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            LogCheckFailed(logger, ex);
        }
    }

    private async ValueTask<UpdateStatusDto> ApplyAsync(LatestReleaseResult result, DateTimeOffset now)
    {
        switch (result.Kind)
        {
            case LatestReleaseKind.RateLimited:
                _notBefore = result.RetryAt ?? now;
                return await SetAsync(s => WithCheckError(s, "GitHub is limiting requests right now. Try again later.")).ConfigureAwait(false);
            case LatestReleaseKind.Failed:
                LogCheckRejected(logger, result.Error ?? string.Empty);
                return await SetAsync(s => WithCheckError(s, result.Error ?? "The check did not complete.")).ConfigureAwait(false);
            case LatestReleaseKind.NotModified:
                return await ApplyUnchangedAsync(now).ConfigureAwait(false);
            case LatestReleaseKind.NoRelease:
                _etag = null;
                return await ApplyDecisionAsync(new ReleaseDecision(null, ReleaseSkip.NotNewer), now).ConfigureAwait(false);
            default:
                _etag = result.ETag;
                ReleaseDecision decision = ReleaseSelector.Select(result.Release!, options.CurrentVersion);
                LogDecision(logger, result.Release!.TagName, decision.Skip);
                return await ApplyDecisionAsync(decision, now).ConfigureAwait(false);
        }
    }

    private async ValueTask<UpdateStatusDto> ApplyUnchangedAsync(DateTimeOffset now)
    {
        if (Status.State == UpdateState.Failed && _offer is { } offer)
        {
            return await BeginDownloadAsync(offer, now).ConfigureAwait(false);
        }

        return await SetAsync(s => s with { LastCheckedUtc = now, Error = s.State == UpdateState.Failed ? s.Error : null }).ConfigureAwait(false);
    }

    private async ValueTask<UpdateStatusDto> ApplyDecisionAsync(ReleaseDecision decision, DateTimeOffset now)
    {
        if (decision.Offer is not { } offer)
        {
            return await DiscardPendingAsync(now).ConfigureAwait(false);
        }

        if (Status.State == UpdateState.Ready && _offer?.Version == offer.Version && options.FileSystem.File.Exists(InstallerPath(offer.Version)))
        {
            return await SetAsync(s => s with { LastCheckedUtc = now, Error = null }).ConfigureAwait(false);
        }

        return await BeginDownloadAsync(offer, now).ConfigureAwait(false);
    }

    private async ValueTask<UpdateStatusDto> DiscardPendingAsync(DateTimeOffset now)
    {
        if (Status.State is UpdateState.Ready or UpdateState.Failed)
        {
            _offer = null;
            _verifiedHash = null;
            DeleteDirectoryContentsQuietly();
        }

        return await SetAsync(s => new UpdateStatusDto(UpdateState.Idle, s.CurrentVersion, LastCheckedUtc: now)).ConfigureAwait(false);
    }

    private async ValueTask<UpdateStatusDto> BeginDownloadAsync(UpdateOffer offer, DateTimeOffset now)
    {
        _offer = offer;
        _verifiedHash = null;
        UpdateStatusDto status = await SetAsync(s => s with
        {
            State = UpdateState.UpdateAvailable,
            Version = offer.Version.ToString(),
            Notes = offer.Notes,
            Error = null,
            LastCheckedUtc = now,
        }).ConfigureAwait(false);
        _download = DownloadAsync(offer, _stop.Token);
        return status;
    }

    private async Task DownloadAsync(UpdateOffer offer, CancellationToken cancellationToken)
    {
        try
        {
            _ = await SetAsync(s => s with { State = UpdateState.Downloading }).ConfigureAwait(false);
            PurgeExcept(offer.Version);
            string expected = await FetchChecksumAsync(offer, cancellationToken).ConfigureAwait(false);
            await FetchInstallerAsync(offer, expected, cancellationToken).ConfigureAwait(false);
            _verifiedHash = expected;
            _ = await SetAsync(s => s with { State = UpdateState.Ready }).ConfigureAwait(false);
        }
        catch (UpdateException ex)
        {
            LogDownloadFailed(logger, offer.Version.ToString(), ex.Message);
            await FailAsync(ex.Message).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            LogDownloadFailedIo(logger, ex, offer.Version.ToString());
            await FailAsync("The update could not be saved to disk.").ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            LogLoopStopped(logger);
        }
    }

    private async Task<string> FetchChecksumAsync(UpdateOffer offer, CancellationToken cancellationToken)
    {
        using var buffer = new MemoryStream();
        _ = await options.Client.DownloadAsync(offer.Checksum.Url, buffer, UpdateSource.MaxChecksumBytes, cancellationToken).ConfigureAwait(false);
        return ChecksumFile.TryParse(Encoding.UTF8.GetString(buffer.ToArray()), UpdateSource.SetupAssetName, out string hash)
            ? hash
            : throw new UpdateException("The checksum file of the release could not be read.");
    }

    private async Task FetchInstallerAsync(UpdateOffer offer, string expected, CancellationToken cancellationToken)
    {
        IFileSystem fs = options.FileSystem;
        string directory = VersionDirectory(offer.Version);
        string partial = Path.Combine(directory, UpdateSource.SetupAssetName + ".part");
        _ = fs.Directory.CreateDirectory(directory);
        try
        {
            long written;
            await using (Stream output = fs.FileStream.New(partial, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                written = await options.Client.DownloadAsync(offer.Setup.Url, output, offer.Setup.Size, cancellationToken).ConfigureAwait(false);
            }

            if (written != offer.Setup.Size)
            {
                throw new UpdateException("The download was incomplete.");
            }

            using (Stream input = fs.FileStream.New(partial, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                if (!string.Equals(ChecksumFile.Compute(input), expected, StringComparison.Ordinal))
                {
                    throw new UpdateException("The downloaded installer did not match its checksum and was discarded.");
                }
            }

            fs.File.Move(partial, InstallerPath(offer.Version), overwrite: true);
        }
        catch
        {
            DeleteQuietly(partial);
            throw;
        }
    }

    /// <summary>
    /// Hashes the installer through a handle that denies writers and deleters and starts it while that handle is still open, so the file that
    /// was verified is the file that runs.
    /// </summary>
    private LaunchAttempt VerifyAndLaunch(string path, string expected)
    {
        using Stream handle = options.FileSystem.FileStream.New(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        if (!string.Equals(ChecksumFile.Compute(handle), expected, StringComparison.Ordinal))
        {
            return new LaunchAttempt(LaunchOutcome.Tampered, null);
        }

        return options.IsSessionActive()
            ? new LaunchAttempt(LaunchOutcome.SessionActive, null)
            : new LaunchAttempt(LaunchOutcome.Started, options.Launcher.Start(path, UpdateSource.InstallerArguments));
    }

    private async Task WatchInstallerAsync(IInstallerProcess process, CancellationToken cancellationToken)
    {
        using (process)
        {
            try
            {
                int code = await process.WaitForExitAsync(cancellationToken).ConfigureAwait(false);
                LogInstallerExited(logger, code);
                if (code == UpdateSource.InstallerSessionActiveExitCode)
                {
                    _ = await SetAsync(s => s with { State = UpdateState.Ready, Error = null }).ConfigureAwait(false);
                }
                else if (code != 0)
                {
                    await FailAsync($"The installer stopped (code {code}). Try again, or run WindowsDetox-Setup.exe from the release page.").ConfigureAwait(false);
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                LogLoopStopped(logger);
            }
        }
    }

    private ValueTask<UpdateStatusDto> FailAsync(string message) =>
        SetAsync(s => s with { State = UpdateState.Failed, Error = message });

    private static UpdateStatusDto WithCheckError(UpdateStatusDto status, string error) =>
        status.State == UpdateState.Idle ? status with { Error = error } : status;

    private static OperationResponse Refused(string reason) => new(false, [reason]);

    private async ValueTask<UpdateStatusDto> SetAsync(Func<UpdateStatusDto, UpdateStatusDto> change)
    {
        await _stateGate.WaitAsync(CancellationToken.None).ConfigureAwait(false);
        try
        {
            UpdateStatusDto next = change(_status);
            if (next == _status)
            {
                return _status;
            }

            Volatile.Write(ref _status, next);
            try
            {
                await options.Publish(next, _stop.Token).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                LogPublishFailed(logger, ex);
            }

            return next;
        }
        finally
        {
            _ = _stateGate.Release();
        }
    }

    private string VersionDirectory(ReleaseVersion version) => Path.Combine(options.UpdatesDirectory, version.ToString());

    private void PurgeExcept(ReleaseVersion? keep)
    {
        IFileSystem fs = options.FileSystem;
        if (!fs.Directory.Exists(options.UpdatesDirectory))
        {
            return;
        }

        string marker = Path.Combine(options.UpdatesDirectory, UpgradeMarker.FileName);
        string? kept = keep is { } version ? VersionDirectory(version) : null;
        foreach (string entry in fs.Directory.GetFileSystemEntries(options.UpdatesDirectory))
        {
            if (string.Equals(entry, marker, StringComparison.Ordinal) || string.Equals(entry, kept, StringComparison.Ordinal))
            {
                continue;
            }

            try
            {
                if (fs.Directory.Exists(entry))
                {
                    fs.Directory.Delete(entry, recursive: true);
                }
                else
                {
                    fs.File.Delete(entry);
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                LogCleanupFailed(logger, ex);
            }
        }
    }

    private void DeleteDirectoryContentsQuietly()
    {
        try
        {
            PurgeExcept(keep: null);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            LogCleanupFailed(logger, ex);
        }
    }

    private void DeleteQuietly(string path)
    {
        try
        {
            if (options.FileSystem.File.Exists(path))
            {
                options.FileSystem.File.Delete(path);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            LogCleanupFailed(logger, ex);
        }
    }

    private enum LaunchOutcome
    {
        Started,
        Tampered,
        SessionActive,
    }

    private sealed record LaunchAttempt(LaunchOutcome Outcome, IInstallerProcess? Process);

    [LoggerMessage(Level = LogLevel.Information, Message = "Release {Tag} was judged: {Skip}.")]
    private static partial void LogDecision(ILogger logger, string tag, ReleaseSkip skip);

    [LoggerMessage(Level = LogLevel.Information, Message = "The update check did not complete: {Reason}")]
    private static partial void LogCheckRejected(ILogger logger, string reason);

    [LoggerMessage(Level = LogLevel.Warning, Message = "The update check failed.")]
    private static partial void LogCheckFailed(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Downloading update {Version} failed: {Reason}")]
    private static partial void LogDownloadFailed(ILogger logger, string version, string reason);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Saving update {Version} failed.")]
    private static partial void LogDownloadFailedIo(ILogger logger, Exception exception, string version);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Starting the installer failed.")]
    private static partial void LogLaunchFailed(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Information, Message = "The installer exited with code {Code}.")]
    private static partial void LogInstallerExited(ILogger logger, int code);

    [LoggerMessage(Level = LogLevel.Information, Message = "Upgrade to {Version} finished.")]
    private static partial void LogUpgraded(ILogger logger, string version);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Cleaning the updates directory failed.")]
    private static partial void LogCleanupFailed(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Publishing the update state failed.")]
    private static partial void LogPublishFailed(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Debug, Message = "The update loop stopped.")]
    private static partial void LogLoopStopped(ILogger logger);
}
