using System.Text.Json;

namespace DevAgent.Infrastructure.Realtime;

internal static class RealtimeChannel
{
    public const string Name = "devagent_task_events";

    /// <summary>Access revocations, fanned out to every API instance that holds realtime connections.</summary>
    public const string AccessName = "devagent_access_revocations";

    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
}
