using System.Globalization;
using DevAgent.Application.Abstractions.Persistence;
using DevAgent.Application.Common;
using DevAgent.Domain.Approvals;
using DevAgent.Domain.Approvals.Repositories;
using DevAgent.Domain.Auditing;
using DevAgent.Domain.Auditing.Repositories;
using DevAgent.Domain.Common;
using DevAgent.Domain.Tasks;
using DevAgent.Domain.Tasks.Repositories;

namespace DevAgent.Application.Features.Approvals;

/// <summary>System command for the worker's expiry sweep; it is not exposed over HTTP.</summary>
public sealed record ExpireApprovalCommand(Guid ApprovalId);

/// <summary>
/// Expires an overdue approval request and times out the task waiting on it. Approvals otherwise expire only when
/// someone tries to decide them, and a task waiting for approval is outside the active timeout, so it would wait forever.
/// Returns false when the approval was decided or is not overdue yet.
/// </summary>
internal sealed class ExpireApprovalHandler(
    IApprovalRepository approvals,
    ITaskRepository tasks,
    IAuditLog auditLog,
    IUnitOfWork unitOfWork,
    TimeProvider clock) : ICommandHandler<ExpireApprovalCommand, bool>
{
    public async Task<Result<bool>> HandleAsync(ExpireApprovalCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        var approval = await approvals.GetByIdAsync(new ApprovalId(command.ApprovalId), cancellationToken);
        if (approval is null)
        {
            return Error.NotFound("approval", command.ApprovalId);
        }

        var now = clock.GetUtcNow();
        if (approval.Status != ApprovalStatus.Pending || now < approval.ExpiresAt)
        {
            return false;
        }

        approval.Expire(now);
        var reason = string.Create(
            CultureInfo.InvariantCulture,
            $"Yêu cầu duyệt hết hạn lúc {approval.ExpiresAt:yyyy-MM-dd HH:mm} UTC mà chưa có quyết định.");

        var task = await tasks.GetByIdAsync(approval.TaskId, cancellationToken);
        if (task is not null && task.Status == AgentTaskStatus.WaitingForApproval && IsCurrentSubject(approval, task))
        {
            task.TimeOut(reason, now);
        }

        auditLog.Add(AuditEntry.Record(
            Actor.System,
            "approval.expire",
            "approval",
            approval.Id.ToString(),
            AuditOutcome.Allowed,
            now,
            task?.ProjectId,
            approval.TaskId,
            reason: reason));

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return true;
    }

    // An expired request for an older plan must not time out a task that is waiting on a newer one.
    private static bool IsCurrentSubject(Approval approval, AgentTask task) =>
        approval.Kind != ApprovalKind.Plan || approval.PlanVersion == task.CurrentPlan?.Version;
}
