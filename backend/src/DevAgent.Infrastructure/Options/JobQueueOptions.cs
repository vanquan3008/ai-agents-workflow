using System.ComponentModel.DataAnnotations;

namespace DevAgent.Infrastructure.Options;

public sealed class JobQueueOptions
{
    public const string SectionName = "JobQueue";

    [Range(1, 50)]
    public int MaxAttempts { get; set; } = 5;

    [Range(1, 3600)]
    public int BaseRetryDelaySeconds { get; set; } = 10;

    [Range(1, 86_400)]
    public int MaxRetryDelaySeconds { get; set; } = 600;
}
