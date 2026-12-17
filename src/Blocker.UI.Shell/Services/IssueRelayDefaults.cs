namespace Blocker.UI.Services;

/// <summary>Where problem reports go. The address holds no secret: the GitHub token lives only in the relay.</summary>
internal static class IssueRelayDefaults
{
    /// <summary>Name of the configuration key (environment variable <c>IssueRelay__Url</c>) that overrides <see cref="Url"/>.</summary>
    public const string ConfigurationKey = "IssueRelay:Url";

    /// <summary>The relay address, for example <c>https://windowsdetox-issue-relay.example.workers.dev/report</c>.</summary>
    public const string Url = "https://windowsdetox-issue-relay.kbartlewski3.workers.dev/report";

    /// <summary>How long sending a report may take.</summary>
    public static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);
}
