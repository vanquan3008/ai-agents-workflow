namespace DevAgent.Infrastructure.Persistence.Jobs;

public enum JobStatus
{
    Queued = 1,
    Leased = 2,
    Completed = 3,

    /// <summary>Out of attempts; waiting for reconciliation and operator attention.</summary>
    DeadLetter = 4,
}
