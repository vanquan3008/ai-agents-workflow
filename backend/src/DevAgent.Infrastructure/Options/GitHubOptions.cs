using System.ComponentModel.DataAnnotations;

namespace DevAgent.Infrastructure.Options;

public sealed class GitHubOptions
{
    public const string SectionName = "GitHub";

    public GitHubMode Mode { get; set; } = GitHubMode.Disabled;

    public long? AppId { get; set; }

    /// <summary>Path to the mounted private key (.pem); never put key material in appsettings.</summary>
    public string? PrivateKeyPath { get; set; }

    /// <summary>Secret for verifying webhook signatures (X-Hub-Signature-256).</summary>
    public string? WebhookSecret { get; set; }

    [Url]
    public string ApiBaseUrl { get; set; } = "https://api.github.com";

    /// <summary>Issue label that triggers DevAgent.</summary>
    public string IssueTriggerLabel { get; set; } = "devagent";

    [Range(60, 3600)]
    public int InstallationTokenLifetimeSeconds { get; set; } = 3000;
}
