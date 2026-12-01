using System.ComponentModel.DataAnnotations;

namespace DevAgent.Infrastructure.Options;

/// <summary>PostgreSQL settings. The connection string is the secret <c>ConnectionStrings:Postgres</c> (env or user-secrets).</summary>
public sealed class DatabaseOptions
{
    public const string SectionName = "Database";
    public const string ConnectionStringName = "Postgres";

    [Range(5, 600)]
    public int CommandTimeoutSeconds { get; set; } = 30;

    [Range(5, 600)]
    public int DesignTimeCommandTimeoutSeconds { get; set; } = 120;

    [Range(0, 10)]
    public int MaxRetryCount { get; set; } = 3;

    /// <summary>Apply migrations on API startup. Enabled in dev/compose; production runs a migration bundle.</summary>
    public bool ApplyMigrationsOnStartup { get; set; }

    /// <summary>Logs SQL parameters. Never enable in production.</summary>
    public bool EnableSensitiveDataLogging { get; set; }
}
