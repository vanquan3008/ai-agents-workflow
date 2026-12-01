namespace DevAgent.Infrastructure.Options;

/// <summary>System bootstrap data: only the first super admin account.</summary>
public sealed class BootstrapOptions
{
    public const string SectionName = "Bootstrap";

    public SuperAdminBootstrap SuperAdmin { get; set; } = new();
}
