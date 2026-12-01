using DevAgent.Application.Abstractions.Integrations;
using Microsoft.Extensions.Logging;

namespace DevAgent.Infrastructure.Integrations;

/// <summary>Used when Discord is disabled: logs the notification (never secrets).</summary>
internal sealed partial class LoggingChatNotifier(ILogger<LoggingChatNotifier> logger) : IChatNotifier
{
    public Task NotifyAsync(ChatNotification notification, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(notification);
        LogNotification(logger, notification.Kind, notification.TaskId, notification.Link);
        return Task.CompletedTask;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "[chat:disabled] {Kind} for task {TaskId} ({Link})")]
    private static partial void LogNotification(ILogger logger, ChatNotificationKind kind, Guid taskId, string? link);
}
