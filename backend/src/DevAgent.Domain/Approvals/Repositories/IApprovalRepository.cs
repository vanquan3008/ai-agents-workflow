using DevAgent.Domain.Common;

namespace DevAgent.Domain.Approvals.Repositories;

public interface IApprovalRepository
{
    Task<Approval?> GetByIdAsync(ApprovalId id, CancellationToken cancellationToken);

    Task<IReadOnlyList<Approval>> ListOpenByTaskAsync(TaskId taskId, CancellationToken cancellationToken);

    /// <summary>Pending approvals whose deadline has passed, oldest deadline first.</summary>
    Task<IReadOnlyList<ApprovalId>> ListOverduePendingAsync(DateTimeOffset now, int maxCount, CancellationToken cancellationToken);

    void Add(Approval approval);
}
