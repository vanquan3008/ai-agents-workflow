using DevAgent.Application.Common;
using DevAgent.Application.Features.Tasks;
using DevAgent.Domain.Common;
using DevAgent.Domain.Tasks;
using Microsoft.EntityFrameworkCore;

namespace DevAgent.Infrastructure.Persistence.Queries;

internal sealed class TaskQueries(DevAgentDbContext context) : ITaskQueries
{
    public async Task<PagedResult<TaskSummaryDto>> ListAsync(
        IReadOnlyCollection<ProjectId> projectIds,
        TaskListFilter filter,
        PageRequest page,
        CancellationToken cancellationToken)
    {
        if (projectIds.Count == 0)
        {
            return new PagedResult<TaskSummaryDto>([], page.Page, page.PageSize, 0);
        }

        var ids = projectIds.ToArray();
        var query = context.Tasks.AsNoTracking().Where(t => ids.Contains(t.ProjectId));
        if (filter.Status is { } status)
        {
            query = query.Where(t => t.Status == status);
        }

        if (filter.RepositoryId is { } repositoryId)
        {
            query = query.Where(t => t.RepositoryId == repositoryId);
        }

        if (filter.RepositoryIds is { } repositoryIds)
        {
            // Translated to repository_id = ANY(@ids) and applied before pagination.
            var scoped = repositoryIds.ToArray();
            query = query.Where(t => scoped.Contains(t.RepositoryId));
        }

        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var pattern = $"%{EscapeLike(filter.Search)}%";
            query = query.Where(t => EF.Functions.ILike(t.Title, pattern, "\\"));
        }

        var total = await query.LongCountAsync(cancellationToken);
        var rows = await query
            .OrderByDescending(t => t.CreatedAt)
            .Skip(page.Skip)
            .Take(page.PageSize)
            .Join(context.Repositories, t => t.RepositoryId, r => r.Id, (t, r) => new
            {
                t.Id,
                t.ProjectId,
                t.RepositoryId,
                r.Owner,
                RepoName = r.Name,
                t.Title,
                t.Status,
                t.StatusReason,
                t.Source.Channel,
                PullRequestUrl = t.PullRequest == null ? null : t.PullRequest.Url,
                t.CreatedAt,
                t.UpdatedAt,
            })
            .ToListAsync(cancellationToken);

        var items = rows.Select(r => new TaskSummaryDto(
            r.Id.Value,
            r.ProjectId.Value,
            r.RepositoryId.Value,
            $"{r.Owner}/{r.RepoName}",
            r.Title,
            ApiNames.ToApi(r.Status),
            r.StatusReason,
            ApiNames.ToApi(r.Channel),
            r.PullRequestUrl,
            r.CreatedAt,
            r.UpdatedAt)).ToArray();

        return new PagedResult<TaskSummaryDto>(items, page.Page, page.PageSize, total);
    }

    public async Task<TaskDetailDto?> GetAsync(TaskId taskId, CancellationToken cancellationToken)
    {
        var task = await (
            from t in context.Tasks.AsNoTracking()
            where t.Id == taskId
            join repository in context.Repositories
                on new { t.ProjectId, t.RepositoryId } equals new { repository.ProjectId, RepositoryId = repository.Id }
            select new
            {
                t.Id,
                t.ProjectId,
                t.RepositoryId,
                repository.Owner,
                RepositoryName = repository.Name,
                t.Title,
                t.Description,
                t.Status,
                t.StatusReason,
                t.Source.Channel,
                t.Source.ExternalReference,
                t.RequestedBy,
                t.BaseCommitSha,
                t.WorkBranch,
                t.RetryCount,
                t.PullRequest,
                Plan = t.Plans.OrderByDescending(p => p.Version).FirstOrDefault(),
                t.CreatedAt,
                t.UpdatedAt,
                t.CompletedAt,
            }).SingleOrDefaultAsync(cancellationToken);
        if (task is null)
        {
            return null;
        }

        var usage = await context.Executions.AsNoTracking()
            .Where(e => e.TaskId == taskId)
            .GroupBy(_ => 1)
            .Select(g => new UsageDto(
                g.Sum(e => e.Usage.InputTokens),
                g.Sum(e => e.Usage.OutputTokens),
                g.Sum(e => e.Usage.CacheReadTokens),
                g.Sum(e => e.Usage.EstimatedCostUsd)))
            .SingleOrDefaultAsync(cancellationToken) ?? new UsageDto(0, 0, 0, 0);

        var plan = task.Plan;
        return new TaskDetailDto(
            task.Id.Value,
            task.ProjectId.Value,
            task.RepositoryId.Value,
            $"{task.Owner}/{task.RepositoryName}",
            task.Title,
            task.Description,
            ApiNames.ToApi(task.Status),
            task.StatusReason,
            ApiNames.ToApi(task.Channel),
            task.ExternalReference,
            task.RequestedBy.Value,
            task.BaseCommitSha,
            task.WorkBranch,
            task.RetryCount,
            task.PullRequest is { } pr ? new PullRequestDto(pr.Number, pr.Url, pr.HeadBranch, pr.HeadCommitSha) : null,
            plan is null
                ? null
                : new TaskPlanDto(
                    plan.Version,
                    plan.Summary,
                    plan.Steps,
                    plan.AcceptanceCriteria,
                    plan.Risks,
                    plan.AffectedPaths,
                    ApiNames.ToApi(plan.PolicyOutcome),
                    ApiNames.FlagsToApi(plan.SensitiveAreas),
                    plan.PolicyVersion,
                    plan.PolicyReasons,
                    plan.CreatedAt),
            usage,
            AgentTaskStateMachine.NextStates(task.Status).Select(s => ApiNames.ToApi(s)).ToArray(),
            task.CreatedAt,
            task.UpdatedAt,
            task.CompletedAt);
    }

    public async Task<IReadOnlyList<TimelineEntryDto>> GetTimelineAsync(TaskId taskId, long afterSequence, int limit, CancellationToken cancellationToken)
    {
        var rows = await context.Tasks.AsNoTracking()
            .Where(t => t.Id == taskId)
            .SelectMany(t => t.Transitions)
            .Where(x => x.Sequence > afterSequence)
            .OrderBy(x => x.Sequence)
            .Take(limit)
            .ToListAsync(cancellationToken);

        return rows.Select(x => new TimelineEntryDto(
            x.Sequence,
            x.From is { } from ? ApiNames.ToApi(from) : null,
            ApiNames.ToApi(x.To),
            ApiNames.ToApi(x.ActorKind),
            x.ActorId,
            x.Reason,
            x.OccurredAt)).ToArray();
    }

    public async Task<ProjectId?> GetProjectIdAsync(TaskId taskId, CancellationToken cancellationToken)
    {
        return await context.Tasks.AsNoTracking()
            .Where(t => t.Id == taskId)
            .Select(t => (ProjectId?)t.ProjectId)
            .SingleOrDefaultAsync(cancellationToken);
    }

    public Task<TaskScope?> GetScopeAsync(TaskId taskId, CancellationToken cancellationToken) =>
        context.Tasks.AsNoTracking()
            .Where(t => t.Id == taskId)
            .Select(t => new TaskScope(t.ProjectId, t.RepositoryId))
            .SingleOrDefaultAsync(cancellationToken);

    private static string EscapeLike(string value) =>
        value.Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("%", "\\%", StringComparison.Ordinal)
            .Replace("_", "\\_", StringComparison.Ordinal);
}
