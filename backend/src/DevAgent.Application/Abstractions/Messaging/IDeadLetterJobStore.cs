namespace DevAgent.Application.Abstractions.Messaging;

/// <summary>Reconciliation side of the durable queue.</summary>
public interface IDeadLetterJobStore
{
    /// <summary>
    /// Claims unreconciled dead-letter jobs for <paramref name="workerId"/> so no other worker processes them concurrently.
    /// A claim older than <paramref name="claimDuration"/> becomes claimable again, which recovers from a crashed worker.
    /// </summary>
    Task<IReadOnlyList<DeadLetterJob>> ClaimDeadLettersAsync(
        string workerId,
        int maxJobs,
        TimeSpan claimDuration,
        CancellationToken cancellationToken);

    /// <summary>
    /// Marks a dead letter reconciled; call only after the handler updated business state successfully.
    /// Returns false when the claim was lost to another worker or the job was already reconciled.
    /// </summary>
    Task<bool> CompleteDeadLetterAsync(Guid jobId, string workerId, CancellationToken cancellationToken);

    /// <summary>
    /// Releases a dead letter after a failed reconciliation; it becomes claimable again after <paramref name="retryDelay"/>,
    /// so a reconciliation that keeps failing does not run on every sweep.
    /// Returns false when the claim was lost to another worker or the job was already reconciled.
    /// </summary>
    Task<bool> ReleaseDeadLetterAsync(Guid jobId, string workerId, string error, TimeSpan retryDelay, CancellationToken cancellationToken);
}
