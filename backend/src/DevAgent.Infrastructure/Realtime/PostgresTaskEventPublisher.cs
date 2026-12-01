using System.Text.Json;
using DevAgent.Application.Abstractions.Realtime;
using DevAgent.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace DevAgent.Infrastructure.Realtime;

/// <summary>
/// Publishes through <c>pg_notify</c>; worker and API already share PostgreSQL, so no extra broker is needed.
/// Move to a Redis backplane when fanning out to many API instances under load or with payloads over 8 KB.
/// </summary>
internal sealed partial class PostgresTaskEventPublisher(DevAgentDbContext context, ILogger<PostgresTaskEventPublisher> logger)
    : ITaskEventPublisher
{
    /// <summary>
    /// NOTIFY payloads are capped at 8000 bytes and the JSON encoder writes each non-ASCII character as a 6-byte escape,
    /// so a long Vietnamese reason would be rejected. Clients refetch the task anyway, so the message is only a preview.
    /// </summary>
    internal const int MaxMessageLength = 500;

    public async Task PublishAsync(TaskRealtimeEvent taskEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(taskEvent);
        var bounded = taskEvent.Message is { Length: > MaxMessageLength } message
            ? taskEvent with { Message = string.Concat(message.AsSpan(0, MaxMessageLength - 1), "…") }
            : taskEvent;
        var payload = JsonSerializer.Serialize(bounded, RealtimeChannel.Json);
        try
        {
            await context.Database.ExecuteSqlAsync($"SELECT pg_notify({RealtimeChannel.Name}, {payload})", cancellationToken);
        }
        catch (NpgsqlException ex)
        {
            // Best effort: the dashboard replays the persisted timeline.
            LogPublishFailed(logger, ex, taskEvent.TaskId);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Failed to publish realtime event for task {TaskId}")]
    private static partial void LogPublishFailed(ILogger logger, Exception exception, Guid taskId);
}
