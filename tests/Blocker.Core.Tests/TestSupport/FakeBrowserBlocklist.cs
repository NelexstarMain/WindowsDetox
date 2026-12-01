using Blocker.Core.Ports;

namespace Blocker.Core.Tests.TestSupport;

/// <summary>Records every set the service applied; <see cref="Fault"/> makes the next calls fail.</summary>
internal sealed class FakeBrowserBlocklist : IBrowserBlocklist
{
    private readonly Lock _gate = new();
    private readonly List<string[]> _applied = [];

    public Exception? Fault { get; set; }

    public IReadOnlyList<string[]> Applied
    {
        get
        {
            lock (_gate)
            {
                return [.. _applied];
            }
        }
    }

    public string[] Last => Applied.LastOrDefault() ?? [];

    public void Apply(IReadOnlyList<string> domains)
    {
        lock (_gate)
        {
            _applied.Add([.. domains]);
        }

        if (Fault is { } fault)
        {
            throw fault;
        }
    }
}
