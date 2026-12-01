using DevAgent.Infrastructure.Options;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace DevAgent.Infrastructure.Persistence;

/// <summary>
/// Applies migrations (when enabled) and ensures a super admin exists. Runs in StartAsync so the app only
/// serves requests once the database is ready.
/// </summary>
internal sealed partial class DatabaseInitializer(
    IServiceProvider services,
    IOptions<DatabaseOptions> options,
    ILogger<DatabaseInitializer> logger) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        await using var scope = services.CreateAsyncScope();

        if (options.Value.ApplyMigrationsOnStartup)
        {
            LogMigrating(logger);
            await scope.ServiceProvider.GetRequiredService<DevAgentDbContext>().Database.MigrateAsync(cancellationToken);
        }

        await ActivatorUtilities.CreateInstance<SuperAdminSeeder>(scope.ServiceProvider).SeedAsync(cancellationToken);
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    [LoggerMessage(Level = LogLevel.Information, Message = "Applying database migrations")]
    private static partial void LogMigrating(ILogger logger);
}
