namespace DevAgent.Application.Abstractions.Messaging;

/// <summary>A job leased by a worker until <see cref="LeasedUntil"/>.</summary>
public sealed record LeasedJob(Guid Id, string Type, string PayloadJson, int Attempt, int MaxAttempts, DateTimeOffset LeasedUntil);

/// <summary>System-wide cap on concurrently running jobs of one type.</summary>
public sealed record JobConcurrencyLimit(string JobType, int MaxActive);

/// <summary>Consumer side of the durable queue, used by the worker.</summary>
public interface IJobStore
{
    /// <summary>
    /// Leases up to <paramref name="maxJobs"/> ready jobs with FOR UPDATE SKIP LOCKED so two workers never take the same job.
    /// Jobs of the type in <paramref name="limit"/> respect its system-wide cap; other types are not blocked by it.
    /// </summary>
    Task<IReadOnlyList<LeasedJob>> LeaseAsync(
        string workerId,
        int maxJobs,
        TimeSpan leaseDuration,
        JobConcurrencyLimit? limit,
        CancellationToken cancellationToken);

    /// <summary>Extends the current attempt's lease. Returns false when the lease is no longer valid.</summary>
    Task<bool> RenewLeaseAsync(LeasedJob job, string workerId, TimeSpan leaseDuration, CancellationToken cancellationToken);

    /// <summary>Completes the current attempt. Returns false when the lease is no longer valid.</summary>
    Task<bool> CompleteAsync(LeasedJob job, string workerId, CancellationToken cancellationToken);

    /// <summary>
    /// Records a failure: retry after <paramref name="retryDelay"/>, or dead-letter when attempts are exhausted
    /// or the failure is <paramref name="permanent"/>. Returns false when the lease is no longer valid.
    /// </summary>
    Task<bool> FailAsync(LeasedJob job, string workerId, string error, TimeSpan retryDelay, bool permanent, CancellationToken cancellationToken);
}
