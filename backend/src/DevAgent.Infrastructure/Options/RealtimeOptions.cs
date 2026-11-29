using System.ComponentModel.DataAnnotations;

namespace DevAgent.Infrastructure.Options;

public sealed class RealtimeOptions
{
    public const string SectionName = "Realtime";

    [Range(1, 60)]
    public int ExpirySweepIntervalSeconds { get; set; } = 15;

    [Range(1, 60)]
    public int ReconnectInitialDelaySeconds { get; set; } = 1;

    [Range(1, 300)]
    public int ReconnectMaxDelaySeconds { get; set; } = 30;
}
