using DevAgent.Application.Abstractions.Messaging;
using Microsoft.EntityFrameworkCore;

namespace DevAgent.Infrastructure.Persistence.Jobs;

/// <summary>Claims jobs and records results for the current lease attempt.</summary>
internal sealed class PostgresJobLeaseStore(DevAgentDbContext context) : IJobStore
{
    private const long LeaseLockKey = 0x0DE7A6E7;

    public async Task<IReadOnlyList<LeasedJob>> LeaseAsync(
        string workerId,
        int maxJobs,
        TimeSpan leaseDuration,
        JobConcurrencyLimit? limit,
        CancellationToken cancellationToken)
    {
        var leaseSeconds = leaseDuration.TotalSeconds;
        var strategy = context.Database.CreateExecutionStrategy();

        var rows = await strategy.ExecuteAsync(async ct =>
        {
            await using var transaction = await context.Database.BeginTransactionAsync(ct);

            // Transaction-scoped advisory lock serializes leasing across workers so the concurrency cap holds.
            await context.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock({LeaseLockKey})", ct);

            // A lease that expired on the last attempt (the worker died): dead-letter it for reconciliation instead of re-leasing.
            await context.Jobs
                .Where(job => job.Status == JobStatus.Leased
                    && job.LeasedUntil <= DateTimeOffset.UtcNow
                    && job.Attempt >= job.MaxAttempts)
                .ExecuteUpdateAsync(set => set
                    .SetProperty(job => job.Status, JobStatus.DeadLetter)
                    .SetProperty(job => job.DeadLetteredAt, job => DateTimeOffset.UtcNow)
                    .SetProperty(job => job.LastError, job => (job.LastError == null ? "" : job.LastError + JobErrorText.Separator)
                        + "Lease hết hạn ở lần thử cuối (Worker dừng giữa chừng).")
                    .SetProperty(job => job.LeasedBy, (string?)null)
                    .SetProperty(job => job.LeasedUntil, (DateTimeOffset?)null)
                    .SetProperty(job => job.UpdatedAt, job => DateTimeOffset.UtcNow), ct);

            var leased = new List<LeasedJobRow>();
            if (limit is not null)
            {
                var active = await context.Jobs.CountAsync(
                    j => j.Type == limit.JobType && j.Status == JobStatus.Leased && j.LeasedUntil > DateTimeOffset.UtcNow, ct);
                var take = Math.Min(maxJobs, limit.MaxActive - active);
                if (take > 0)
                {
                    leased.AddRange(await LeaseBatchAsync(workerId, leaseSeconds, take, onlyType: limit.JobType, excludeType: null, ct));
                }
            }

            var remaining = maxJobs - leased.Count;
            if (remaining > 0)
            {
                leased.AddRange(await LeaseBatchAsync(workerId, leaseSeconds, remaining, onlyType: null, excludeType: limit?.JobType, ct));
            }

            await transaction.CommitAsync(ct);
            return leased;
        }, cancellationToken);

        return rows.ConvertAll(row => row.ToContract());
    }

    public async Task<bool> RenewLeaseAsync(LeasedJob job, string workerId, TimeSpan leaseDuration, CancellationToken cancellationToken)
    {
        var leaseSeconds = leaseDuration.TotalSeconds;
        var affected = await CurrentLease(job, workerId).ExecuteUpdateAsync(set => set
            .SetProperty(row => row.LeasedUntil, row => DateTimeOffset.UtcNow.AddSeconds(leaseSeconds))
            .SetProperty(row => row.UpdatedAt, row => DateTimeOffset.UtcNow), cancellationToken);
        return affected == 1;
    }

    public async Task<bool> CompleteAsync(LeasedJob job, string workerId, CancellationToken cancellationToken)
    {
        var affected = await CurrentLease(job, workerId).ExecuteUpdateAsync(set => set
            .SetProperty(row => row.Status, JobStatus.Completed)
            .SetProperty(row => row.CompletedAt, row => DateTimeOffset.UtcNow)
            .SetProperty(row => row.LeasedBy, (string?)null)
            .SetProperty(row => row.LeasedUntil, (DateTimeOffset?)null)
            .SetProperty(row => row.UpdatedAt, row => DateTimeOffset.UtcNow), cancellationToken);
        return affected == 1;
    }

    public async Task<bool> FailAsync(LeasedJob job, string workerId, string error, TimeSpan retryDelay, bool permanent, CancellationToken cancellationToken)
    {
        var message = JobErrorText.Truncate(error, JobErrorText.MaxLength);
        var delaySeconds = Math.Max(0, retryDelay.TotalSeconds);
        var affected = await CurrentLease(job, workerId).ExecuteUpdateAsync(set => set
            .SetProperty(row => row.Status, row => permanent || row.Attempt >= row.MaxAttempts ? JobStatus.DeadLetter : JobStatus.Queued)
            .SetProperty(row => row.DeadLetteredAt, row => permanent || row.Attempt >= row.MaxAttempts ? DateTimeOffset.UtcNow : (DateTimeOffset?)null)
            .SetProperty(row => row.AvailableAt, row => DateTimeOffset.UtcNow.AddSeconds(delaySeconds))
            .SetProperty(row => row.LastError, message)
            .SetProperty(row => row.LeasedBy, (string?)null)
            .SetProperty(row => row.LeasedUntil, (DateTimeOffset?)null)
            .SetProperty(row => row.UpdatedAt, row => DateTimeOffset.UtcNow), cancellationToken);
        return affected == 1;
    }

    private IQueryable<JobRecord> CurrentLease(LeasedJob job, string workerId) =>
        context.Jobs.Where(row => row.Id == job.Id && row.Status == JobStatus.Leased
            && row.LeasedBy == workerId && row.Attempt == job.Attempt && row.LeasedUntil > DateTimeOffset.UtcNow);

    private Task<List<LeasedJobRow>> LeaseBatchAsync(
        string workerId,
        double leaseSeconds,
        int take,
        string? onlyType,
        string? excludeType,
        CancellationToken cancellationToken) =>
        context.Database.SqlQuery<LeasedJobRow>(
                $"""
                 UPDATE devagent.jobs AS j
                 SET status = 'Leased',
                     leased_by = {workerId},
                     leased_until = now() + make_interval(secs => {leaseSeconds}),
                     attempt = j.attempt + 1,
                     updated_at = now()
                 WHERE j.id IN (
                     SELECT id FROM devagent.jobs
                     WHERE ((status = 'Queued' AND available_at <= now())
                            OR (status = 'Leased' AND leased_until <= now() AND attempt < max_attempts))
                       AND ({onlyType}::text IS NULL OR type = {onlyType})
                       AND ({excludeType}::text IS NULL OR type <> {excludeType})
                     ORDER BY available_at
                     LIMIT {take}
                     FOR UPDATE SKIP LOCKED)
                 RETURNING j.id, j.type, j.payload::text AS payload, j.attempt, j.max_attempts, j.leased_until
                 """)
            .ToListAsync(cancellationToken);
}
