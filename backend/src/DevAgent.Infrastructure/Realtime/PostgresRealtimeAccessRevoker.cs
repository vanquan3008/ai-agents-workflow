using System.Text.Json;
using DevAgent.Application.Abstractions.Realtime;
using DevAgent.Domain.Common;
using DevAgent.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace DevAgent.Infrastructure.Realtime;

/// <summary>
/// Broadcasts revocations through <c>pg_notify</c> so the API instance holding the user's connections applies them,
/// whichever process committed the change. Best effort: a missed notification is still bounded by token expiry,
/// after which the connection is closed and must re-authorize.
/// </summary>
internal sealed partial class PostgresRealtimeAccessRevoker(DevAgentDbContext context, ILogger<PostgresRealtimeAccessRevoker> logger)
    : IRealtimeAccessRevoker
{
    public Task RevokeProjectAsync(UserId userId, ProjectId projectId, CancellationToken cancellationToken) =>
        NotifyAsync(new RealtimeAccessRevocation(userId.Value, projectId.Value), cancellationToken);

    public Task DisconnectUserAsync(UserId userId, CancellationToken cancellationToken) =>
        NotifyAsync(new RealtimeAccessRevocation(userId.Value, null), cancellationToken);

    private async Task NotifyAsync(RealtimeAccessRevocation revocation, CancellationToken cancellationToken)
    {
        var payload = JsonSerializer.Serialize(revocation, RealtimeChannel.Json);
        try
        {
            await context.Database.ExecuteSqlAsync($"SELECT pg_notify({RealtimeChannel.AccessName}, {payload})", cancellationToken);
        }
        catch (NpgsqlException ex)
        {
            LogRevocationFailed(logger, ex, revocation.UserId);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Failed to broadcast realtime revocation for user {UserId}")]
    private static partial void LogRevocationFailed(ILogger logger, Exception exception, Guid userId);
}
