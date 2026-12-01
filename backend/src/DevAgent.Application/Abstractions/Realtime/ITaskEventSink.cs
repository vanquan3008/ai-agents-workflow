namespace DevAgent.Application.Abstractions.Realtime;

/// <summary>
/// Delivers task events to clients connected to this API process. The infrastructure listener relays events published
/// by any process and hands them to the host's implementation (SignalR in the API).
/// </summary>
public interface ITaskEventSink
{
    Task DeliverAsync(TaskRealtimeEvent taskEvent, CancellationToken cancellationToken);
}
