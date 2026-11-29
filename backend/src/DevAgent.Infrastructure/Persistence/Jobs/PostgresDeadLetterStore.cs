using DevAgent.Application.Abstractions.Messaging;
using Microsoft.EntityFrameworkCore;

namespace DevAgent.Infrastructure.Persistence.Jobs;

/// <summary>Claims dead letters and records reconciliation results.</summary>
internal sealed class PostgresDeadLetterStore(DevAgentDbContext context) : IDeadLetterJobStore
{
    /// <summary>Keeps one failed reconciliation from crowding the original failure out of <c>last_error</c>.</summary>
    private const int MaxReconcileErrorLength = 2000;

    public async Task<IReadOnlyList<DeadLetterJob>> ClaimDeadLettersAsync(
        string workerId,
        int maxJobs,
        TimeSpan claimDuration,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(workerId);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxJobs);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(claimDuration, TimeSpan.Zero);

        var rows = await ClaimBatchAsync(workerId, maxJobs, claimDuration.TotalSeconds, cancellationToken);
        return rows.ConvertAll(row => row.ToContract());
    }

    public async Task<bool> CompleteDeadLetterAsync(Guid jobId, string workerId, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(workerId);

        var affected = await CurrentClaim(jobId, workerId).ExecuteUpdateAsync(set => set
            .SetProperty(job => job.ReconciledAt, job => DateTimeOffset.UtcNow)
            .SetProperty(job => job.LeasedBy, (string?)null)
            .SetProperty(job => job.LeasedUntil, (DateTimeOffset?)null)
            .SetProperty(job => job.UpdatedAt, job => DateTimeOffset.UtcNow), cancellationToken);
        return affected == 1;
    }

    public async Task<bool> ReleaseDeadLetterAsync(
        Guid jobId,
        string workerId,
        string error,
        TimeSpan retryDelay,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(workerId);
        ArgumentNullException.ThrowIfNull(error);
        ArgumentOutOfRangeException.ThrowIfLessThan(retryDelay, TimeSpan.Zero);

        var delaySeconds = retryDelay.TotalSeconds;

        var message = $"Đối soát thất bại: {JobErrorText.Truncate(error, MaxReconcileErrorLength)}";
        var affected = await CurrentClaim(jobId, workerId)
            .Select(job => new
            {
                Job = job,
                Error = (job.LastError == null ? "" : job.LastError + JobErrorText.Separator) + message,
            })
            .ExecuteUpdateAsync(set => set
                .SetProperty(row => row.Job.LeasedBy, (string?)null)

                // The claim query skips rows whose leased_until is in the future, which turns the release into a delay.
                .SetProperty(row => row.Job.LeasedUntil, row => DateTimeOffset.UtcNow.AddSeconds(delaySeconds))
                .SetProperty(row => row.Job.LastError, row => row.Error.Substring(0, Math.Min(row.Error.Length, JobErrorText.MaxLength)))
                .SetProperty(row => row.Job.UpdatedAt, row => DateTimeOffset.UtcNow), cancellationToken);
        return affected == 1;
    }

    // Matching the claimant (not the claim expiry) lets a slow worker still finish when nobody reclaimed the job,
    // while a worker whose claim was taken over, or a job already reconciled, is left untouched.
    private IQueryable<JobRecord> CurrentClaim(Guid jobId, string workerId) =>
        context.Jobs.Where(job => job.Id == jobId
            && job.Status == JobStatus.DeadLetter
            && job.ReconciledAt == null
            && job.LeasedBy == workerId);

    // The status literal stays inline (not a parameter) so the planner can match the partial index
    // ix_jobs_unreconciled_dead_letters.
    private Task<List<DeadLetterJobRow>> ClaimBatchAsync(
        string workerId,
        int maxJobs,
        double claimSeconds,
        CancellationToken cancellationToken) =>
        context.Database.SqlQuery<DeadLetterJobRow>(
                $"""
                 UPDATE devagent.jobs AS j
                 SET leased_by = {workerId},
                     leased_until = now() + make_interval(secs => {claimSeconds}),
                     updated_at = now()
                 WHERE j.id IN (
                     SELECT id FROM devagent.jobs
                     WHERE status = 'DeadLetter' AND reconciled_at IS NULL
                       AND (leased_until IS NULL OR leased_until <= now())
                     ORDER BY dead_lettered_at NULLS FIRST
                     LIMIT {maxJobs}
                     FOR UPDATE SKIP LOCKED)
                 RETURNING j.id, j.type, j.payload::text AS payload, j.attempt, j.max_attempts, j.last_error
                 """)
            .ToListAsync(cancellationToken);
}
