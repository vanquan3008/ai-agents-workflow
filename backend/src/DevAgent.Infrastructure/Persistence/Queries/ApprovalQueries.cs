using DevAgent.Application.Common;
using DevAgent.Application.Features.Approvals;
using DevAgent.Domain.Approvals;
using DevAgent.Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace DevAgent.Infrastructure.Persistence.Queries;

internal sealed class ApprovalQueries(DevAgentDbContext context) : IApprovalQueries
{
    public async Task<PagedResult<ApprovalDto>> ListAsync(
        IReadOnlyCollection<ProjectId> projectIds,
        ApprovalStatus? status,
        TaskId? taskId,
        PageRequest page,
        CancellationToken cancellationToken)
    {
        if (projectIds.Count == 0)
        {
            return new PagedResult<ApprovalDto>([], page.Page, page.PageSize, 0);
        }

        var ids = projectIds.ToArray();
        var query = context.Approvals.AsNoTracking()
            .Join(context.Tasks, a => a.TaskId, t => t.Id, (a, t) => new { Approval = a, t.ProjectId, t.Title })
            .Where(x => ids.Contains(x.ProjectId));

        if (status is { } s)
        {
            query = query.Where(x => x.Approval.Status == s);
        }

        if (taskId is { } tid)
        {
            query = query.Where(x => x.Approval.TaskId == tid);
        }

        var total = await query.LongCountAsync(cancellationToken);
        var rows = await query.OrderByDescending(x => x.Approval.RequestedAt).Skip(page.Skip).Take(page.PageSize).ToListAsync(cancellationToken);
        return new PagedResult<ApprovalDto>(rows.Select(r => Map(r.Approval, r.ProjectId, r.Title)).ToArray(), page.Page, page.PageSize, total);
    }

    public async Task<ApprovalDto?> GetAsync(ApprovalId approvalId, CancellationToken cancellationToken)
    {
        var row = await context.Approvals.AsNoTracking()
            .Where(a => a.Id == approvalId)
            .Join(context.Tasks, a => a.TaskId, t => t.Id, (a, t) => new { Approval = a, t.ProjectId, t.Title })
            .FirstOrDefaultAsync(cancellationToken);
        return row is null ? null : Map(row.Approval, row.ProjectId, row.Title);
    }

    private static ApprovalDto Map(Approval a, ProjectId projectId, string title) => new(
        a.Id.Value,
        a.TaskId.Value,
        projectId.Value,
        title,
        ApiNames.ToApi(a.Kind),
        ApiNames.ToApi(a.Status),
        a.PlanVersion,
        a.CommitSha,
        ApiNames.FlagsToApi(a.SensitiveAreas),
        a.PolicyVersion,
        a.Scope,
        a.RequestedAt,
        a.ExpiresAt,
        a.DecidedBy?.Value,
        a.DecidedAt,
        a.Comment);
}
