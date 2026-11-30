using System.Diagnostics;
using System.IO;
using System.Text;
using Blocker.HumanTest;
using Blocker.HumanTest.Core;

// Usage: Blocker.HumanTest --app "C:\Program Files\WindowsDetox\Blocker.UI.exe" --out artifacts\human tests\human
// Runs every scenario (a file, or every *.json in a folder) against a fresh instance of the app, prints PASS/FAIL per step, writes
// screenshots and report.md to --out and exits 1 when any scenario failed.
Console.OutputEncoding = Encoding.UTF8;
string? app = null;
string output = Path.Combine("artifacts", "human");
List<string> inputs = [];
for (int i = 0; i < args.Length; i++)
{
    switch (args[i])
    {
        case "--app": app = args[++i]; break;
        case "--out": output = args[++i]; break;
        default: inputs.Add(args[i]); break;
    }
}

if (app is null || inputs.Count == 0)
{
    Console.Error.WriteLine("usage: Blocker.HumanTest --app <exe> [--out <dir>] <scenario.json|folder>...");
    return 2;
}

string[] files = inputs.SelectMany<string, string>(p => Directory.Exists(p) ? Directory.GetFiles(p, "*.json").Order(StringComparer.Ordinal) : [p]).ToArray();
StringBuilder report = new("# Human scenario report\n\n");
int failed = 0;
foreach (string file in files)
{
    HumanScenario scenario = HumanScenario.Parse(File.ReadAllText(file));
    foreach (Process stale in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(app)))
    {
        stale.Kill(entireProcessTree: true);
        stale.WaitForExit(5000);
    }

    ScenarioResult result;
    using (UiaDesktop desktop = new(app, Path.Combine(output, Path.GetFileNameWithoutExtension(file))))
    {
        result = await new ScenarioRunner(desktop, TimeProvider.System, interval => Task.Delay(interval)).RunAsync(scenario);
    }

    failed += result.Passed ? 0 : 1;
    Console.WriteLine($"{(result.Passed ? "PASS" : "FAIL")} {scenario.Name} ({Path.GetFileName(file)})");
    report.AppendLine($"## {(result.Passed ? "PASS" : "FAIL")} {scenario.Name}{(scenario.Issue is int issue ? $" (#{issue})" : "")}\n");
    foreach (StepResult step in result.Steps)
    {
        string line = $"{(step.Passed ? "PASS" : "FAIL")} {step.Description}{(step.Passed ? "" : $": {step.Detail}")}";
        Console.WriteLine($"  {line}");
        report.AppendLine($"- {line}");
    }

    report.AppendLine();
}

Directory.CreateDirectory(output);
File.WriteAllText(Path.Combine(output, "report.md"), report.ToString());
Console.WriteLine(failed == 0 ? "RESULT: all scenarios passed" : $"RESULT: {failed} scenario(s) failed");
return failed == 0 ? 0 : 1;
