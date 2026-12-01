namespace DevAgent.Application.Abstractions.Realtime;

/// <summary>
/// Applies access revocations to the realtime connections held by this API process. The infrastructure listener
/// receives revocations from every instance and hands them to the host's implementation (SignalR in the API).
/// </summary>
public interface IRealtimeAccessSink
{
    Task ApplyAsync(RealtimeAccessRevocation revocation, CancellationToken cancellationToken);
}
