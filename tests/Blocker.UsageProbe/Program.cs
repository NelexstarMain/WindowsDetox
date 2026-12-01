using System.Diagnostics;
using System.Security.Cryptography;
using Blocker.Contracts;
using Blocker.Core.Ipc;
using Blocker.UsageProbe;
using Microsoft.Extensions.Logging.Abstractions;

// Installed-service check for the app time pool. This program is the "app": it shows a window, gets a 1-minute daily pool for its own
// executable through the service pipe, keeps its window in front with real input and polls appRules.status.
// Exit 0 = usage was counted, 1 = the window was in front the whole time and UsedSeconds stayed 0 (the reported symptom),
// 2 = the test could not be set up (service unreachable, rule rejected, window never in front); setup problems never look like the symptom.
using Form window = new() { Text = "Usage probe window", WindowState = FormWindowState.Maximized, TopMost = true };
int exitCode = 2;
window.Shown += async (_, _) =>
{
    try
    {
        exitCode = await UsageCheck.RunAsync(window.Handle);
    }
    catch (Exception ex)
    {
        Console.WriteLine($"SETUP-FAIL: unexpected error: {ex}");
    }

    window.Close();
};
Application.Run(window);
return exitCode;

internal static class UsageCheck
{
    private const int CountedSeconds = 20;
    private static readonly TimeSpan PollDeadline = TimeSpan.FromMinutes(3);
    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(5);

    public static async Task<int> RunAsync(nint windowHandle)
    {
        string appPath = Environment.ProcessPath!;
        string sha256 = Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(appPath)));
        AllowlistEntryDto app = new("Usage probe", appPath, sha256, null);
        await using IpcClient client = new(IpcPipeNames.Service, NullLogger<IpcClient>.Instance);
        using CancellationTokenSource cap = new(TimeSpan.FromMinutes(6));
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

            Console.WriteLine($"{appPath} (process {Environment.ProcessId}) has a rule of 1 minute per day, sha256 {sha256[..12]}");
            return await PollAsync(client, windowHandle, appPath, cap.Token);
        }
        finally
        {
            try
            {
                _ = await client.InvokeAsync<AppRulesDto, OperationResponse>(IpcMethods.AppRulesSet, new AppRulesDto([]), CancellationToken.None);
            }
            catch (Exception ex) when (ex is IOException or TimeoutException or IpcException or ObjectDisposedException)
            {
                Console.WriteLine($"could not remove the rule: {ex.Message}");
            }
        }
    }

    private static async Task<int> PollAsync(IpcClient client, nint windowHandle, string appPath, CancellationToken cancellationToken)
    {
        Stopwatch elapsed = Stopwatch.StartNew();
        using PeriodicTimer timer = new(PollInterval);
        long used = 0;
        bool everInFront = false;
        while (elapsed.Elapsed < PollDeadline && used < CountedSeconds)
        {
            bool inFront = ForegroundWindow.Bring(windowHandle);
            everInFront |= inFront;
            ForegroundWindow.GenerateInput();
            AppRulesStatusResponse status = await client.InvokeAsync<AppRulesStatusResponse>(IpcMethods.AppRulesStatus, cancellationToken);
            AppRuleStatusDto? mine = status.Items.FirstOrDefault(i => i.App.ExecutablePath == appPath);
            used = mine?.UsedSeconds ?? 0;
            Console.WriteLine($"t={elapsed.Elapsed.TotalSeconds:F0}s foreground={ForegroundWindow.DescribeForeground()} inFront={inFront} state={mine?.State} used={used}s remaining={mine?.RemainingSeconds}");
            _ = await timer.WaitForNextTickAsync(cancellationToken);
        }

        if (used >= CountedSeconds)
        {
            Console.WriteLine($"PASS usage-counted: {used} s counted");
            return 0;
        }

        if (!everInFront)
        {
            return Setup("the window was never the foreground window, so nothing could be counted");
        }

        Console.WriteLine($"FAIL usage-stays-zero: the app was in front for {PollDeadline.TotalSeconds:F0} s with input, but UsedSeconds is {used}");
        return 1;
    }

    private static int Setup(string reason)
    {
        Console.WriteLine($"SETUP-FAIL: {reason}");
        return 2;
    }

    private static async Task<bool> ConnectAsync(IpcClient client, CancellationToken cancellationToken)
    {
        using PeriodicTimer retry = new(TimeSpan.FromSeconds(1));
        for (DateTime deadline = DateTime.UtcNow.AddSeconds(30); DateTime.UtcNow < deadline;)
        {
            try
            {
                await client.ConnectAsync(cancellationToken);
                return true;
            }
            catch (Exception ex) when (ex is TimeoutException or IOException or UnauthorizedAccessException)
            {
                _ = await retry.WaitForNextTickAsync(cancellationToken);
            }
        }

        return false;
    }
}
