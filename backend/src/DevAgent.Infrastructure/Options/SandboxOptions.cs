using System.ComponentModel.DataAnnotations;

namespace DevAgent.Infrastructure.Options;

/// <summary>Sandbox limits: non-root container, no host mounts, no Docker socket.</summary>
public sealed class SandboxOptions
{
    public const string SectionName = "Sandbox";

    public bool Enabled { get; set; }

    [Required]
    public string Image { get; set; } = "mcr.microsoft.com/dotnet/sdk:10.0";

    [Range(0.25, 16)]
    public double CpuLimit { get; set; } = 2;

    [Range(256, 65_536)]
    public int MemoryLimitMb { get; set; } = 4096;

    [Range(10, 7200)]
    public int CommandTimeoutSeconds { get; set; } = 600;

    [Range(60, 86_400)]
    public int MaxLifetimeSeconds { get; set; } = 3600;

    /// <summary>none | allowlist. Network is blocked by default; allowlist permits <see cref="AllowedHosts"/>.</summary>
    [RegularExpression("^(none|allowlist)$")]
    public string NetworkPolicy { get; set; } = "none";

    public List<string> AllowedHosts { get; set; } = [];

    [Range(1000, 65_534)]
    public int RunAsUserId { get; set; } = 10001;
}
