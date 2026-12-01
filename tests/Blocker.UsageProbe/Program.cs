using System.Diagnostics;
using System.Security.Cryptography;
using Blocker.Contracts;
using Blocker.Core.Ipc;
using Blocker.UsageProbe;
using Microsoft.Extensions.Logging.Abstractions;

// Installed-service check for the app time pool: gives a copy of notepad a 1-minute daily pool, keeps it in front with input, and polls
// appRules.status. Exit 0 = usage was counted, 1 = the app was in front the whole time and UsedSeconds stayed 0 (the reported symptom),
// 2 = the test could not be set up (service unreachable, rule rejected, window never in front); the setup problems never look like the symptom.
const int CountedSeconds = 20;
TimeSpan pollDeadline = TimeSpan.FromMinutes(3);
TimeSpan pollInterval = TimeSpan.FromSeconds(5);

string appPath = Path.Combine(Path.GetTempPath(), "usage-probe-notepad.exe");
File.Copy(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "notepad.exe"), appPath, overwrite: true);
string sha256 = Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(appPath)));
AllowlistEntryDto app = new("Usage probe notepad", appPath, sha256, null);

await using IpcClient client = new(IpcPipeNames.Service, NullLogger<IpcClient>.Instance, new IpcClientOptions { RequestTimeout = TimeSpan.FromSeconds(30) });
using CancellationTokenSource cap = new(TimeSpan.FromMinutes(6));
Process? process = null;
try
{
    if (!await ConnectAsync(client, cap.Token))
    {
        return Setup("cannot connect to the service pipe");
    }

    AppRulesDto rules = new([new AppRuleDto(app, [], new AppBudgetDto(AppBudgetMode.Daily, 1, null, 0))]);
    OperationResponse set = await client.InvokeAsync<AppRulesDto, OperationResponse>(IpcMethods.AppRulesSet, rules, cap.Token);
    if (!set.Success)
    {
        return Setup($"appRules.set was rejected: {string.Join("; ", set.Errors)}");
    }

    process = Process.Start(new ProcessStartInfo(appPath) { UseShellExecute = false }) ?? throw new InvalidOperationException("the app did not start");
    Console.WriteLine($"started {appPath} as process {process.Id}; rule: 1 minute per day, sha256 {sha256[..12]}");
    if (!ForegroundWindow.WaitForWindow(process, TimeSpan.FromSeconds(30)))
    {
        process.Refresh();
        string state = process.HasExited ? $"it exited with code {process.ExitCode}" : "it is still running without a window";
        string others = string.Join(", ", Process.GetProcessesByName("notepad").Select(static p => $"notepad({p.Id}, session {p.SessionId}, '{p.MainWindowTitle}')"));
        return Setup($"the app showed no window within 30 s: {state}; notepad processes: {others}");
    }

    Stopwatch elapsed = Stopwatch.StartNew();
    long used = 0;
    bool everInFront = false;
    while (elapsed.Elapsed < pollDeadline && used < CountedSeconds)
    {
        bool inFront = ForegroundWindow.Bring(process);
        everInFront |= inFront;
        ForegroundWindow.GenerateInput();
        AppRulesStatusResponse status = await client.InvokeAsync<AppRulesStatusResponse>(IpcMethods.AppRulesStatus, cap.Token);
        AppRuleStatusDto? mine = status.Items.FirstOrDefault(i => i.App.ExecutablePath == appPath);
        used = mine?.UsedSeconds ?? 0;
        Console.WriteLine($"t={elapsed.Elapsed.TotalSeconds:F0}s foreground={ForegroundWindow.DescribeForeground()} inFront={inFront} state={mine?.State} used={used}s remaining={mine?.RemainingSeconds}");
        await Task.Delay(pollInterval, cap.Token);
    }

    if (used >= CountedSeconds)
    {
        Console.WriteLine($"PASS usage-counted: {used} s counted");
        return 0;
    }

    if (!everInFront)
    {
        return Setup("the app was never the foreground window, so nothing could be counted");
    }

    Console.WriteLine($"FAIL usage-stays-zero: the app was in front for {pollDeadline.TotalSeconds:F0} s with input, but UsedSeconds is {used}");
    return 1;
}
finally
{
    try
    {
        await client.InvokeAsync<AppRulesDto, OperationResponse>(IpcMethods.AppRulesSet, new AppRulesDto([]), CancellationToken.None);
    }
    catch (Exception ex) when (ex is IOException or TimeoutException or IpcException or ObjectDisposedException)
    {
        Console.WriteLine($"could not remove the rule: {ex.Message}");
    }

    if (process is { HasExited: false })
    {
        process.Kill();
    }

    File.Delete(appPath);
}

static int Setup(string reason)
{
    Console.WriteLine($"SETUP-FAIL: {reason}");
    return 2;
}

static async Task<bool> ConnectAsync(IpcClient client, CancellationToken cancellationToken)
{
    for (DateTime deadline = DateTime.UtcNow.AddSeconds(30); DateTime.UtcNow < deadline;)
    {
        try
        {
            await client.ConnectAsync(cancellationToken);
            return true;
        }
        catch (Exception ex) when (ex is TimeoutException or IOException or UnauthorizedAccessException)
        {
            await Task.Delay(TimeSpan.FromSeconds(1), cancellationToken);
        }
    }

    return false;
}
