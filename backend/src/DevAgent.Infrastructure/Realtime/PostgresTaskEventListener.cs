using System.Text.Json;
using DevAgent.Application.Abstractions.Realtime;
using DevAgent.Infrastructure.Options;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Npgsql;

namespace DevAgent.Infrastructure.Realtime;

/// <summary>
/// LISTENs on the PostgreSQL channels and forwards task events to <see cref="ITaskEventSink"/> and revocations to
/// <see cref="IRealtimeAccessSink"/>, reconnecting with backoff.
/// </summary>
internal sealed partial class PostgresTaskEventListener(
    IConfiguration configuration,
    IOptions<RealtimeOptions> options,
    ITaskEventSink sink,
    IRealtimeAccessSink accessSink,
    ILogger<PostgresTaskEventListener> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var connectionString = configuration.GetConnectionString(DatabaseOptions.ConnectionStringName)
            ?? throw new InvalidOperationException("ConnectionStrings:Postgres is missing.");
        var initialDelay = TimeSpan.FromSeconds(options.Value.ReconnectInitialDelaySeconds);
        var maxDelay = TimeSpan.FromSeconds(options.Value.ReconnectMaxDelaySeconds);
        var delay = initialDelay;

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var connection = new NpgsqlConnection(connectionString);
                await connection.OpenAsync(stoppingToken);
                connection.Notification += (_, args) => OnNotification(args.Channel, args.Payload, stoppingToken);

                await using (var command = new NpgsqlCommand($"LISTEN {RealtimeChannel.Name}; LISTEN {RealtimeChannel.AccessName}", connection))
                {
                    await command.ExecuteNonQueryAsync(stoppingToken);
                }

                LogListening(logger, RealtimeChannel.Name);
                delay = initialDelay;
                while (!stoppingToken.IsCancellationRequested)
                {
                    await connection.WaitAsync(stoppingToken);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (NpgsqlException ex)
            {
                LogListenFailed(logger, ex, delay.TotalSeconds);
                await Task.Delay(delay, stoppingToken);
                delay = TimeSpan.FromSeconds(Math.Min(delay.TotalSeconds * 2, maxDelay.TotalSeconds));
            }
        }
    }

    private void OnNotification(string channel, string payload, CancellationToken cancellationToken)
    {
        if (channel == RealtimeChannel.AccessName)
        {
            OnRevocation(payload, cancellationToken);
            return;
        }

        TaskRealtimeEvent? taskEvent;
        try
        {
            taskEvent = JsonSerializer.Deserialize<TaskRealtimeEvent>(payload, RealtimeChannel.Json);
        }
        catch (JsonException ex)
        {
            LogBadPayload(logger, ex);
            return;
        }

        if (taskEvent is not null)
        {
            // Never block the LISTEN loop; delivery failures are logged in the continuation.
            _ = sink.DeliverAsync(taskEvent, cancellationToken).ContinueWith(
                t => LogDeliverFailed(logger, t.Exception!, taskEvent.TaskId),
                CancellationToken.None,
                TaskContinuationOptions.OnlyOnFaulted,
                TaskScheduler.Default);
        }
    }

    private void OnRevocation(string payload, CancellationToken cancellationToken)
    {
        RealtimeAccessRevocation? revocation;
        try
        {
            revocation = JsonSerializer.Deserialize<RealtimeAccessRevocation>(payload, RealtimeChannel.Json);
        }
        catch (JsonException ex)
        {
            LogBadPayload(logger, ex);
            return;
        }

        if (revocation is not null)
        {
            _ = accessSink.ApplyAsync(revocation, cancellationToken).ContinueWith(
                t => LogRevocationFailed(logger, t.Exception!, revocation.UserId),
                CancellationToken.None,
                TaskContinuationOptions.OnlyOnFaulted,
                TaskScheduler.Default);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Failed to apply realtime revocation for user {UserId}")]
    private static partial void LogRevocationFailed(ILogger logger, Exception exception, Guid userId);

    [LoggerMessage(Level = LogLevel.Information, Message = "Listening on realtime channel {Channel}")]
    private static partial void LogListening(ILogger logger, string channel);

    [LoggerMessage(Level = LogLevel.Warning, Message = "LISTEN connection lost, retrying in {DelaySeconds}s")]
    private static partial void LogListenFailed(ILogger logger, Exception exception, double delaySeconds);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Invalid realtime payload")]
    private static partial void LogBadPayload(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Failed to deliver realtime event for task {TaskId}")]
    private static partial void LogDeliverFailed(ILogger logger, Exception exception, Guid taskId);
}
