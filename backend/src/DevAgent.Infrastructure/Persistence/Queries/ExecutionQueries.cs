using DevAgent.Application.Common;
using DevAgent.Application.Features.Executions;
using DevAgent.Application.Features.Tasks;
using DevAgent.Domain.Common;
using DevAgent.Domain.Executions;
using Microsoft.EntityFrameworkCore;

namespace DevAgent.Infrastructure.Persistence.Queries;

internal sealed class ExecutionQueries(DevAgentDbContext context) : IExecutionQueries
{
    public async Task<IReadOnlyList<ExecutionSummaryDto>> ListByTaskAsync(TaskId taskId, CancellationToken cancellationToken)
    {
        var rows = await context.Executions.AsNoTracking()
            .Where(e => e.TaskId == taskId)
            .OrderBy(e => e.StartedAt)
            .ToListAsync(cancellationToken);
        return rows.Select(MapSummary).ToArray();
    }

    public async Task<ExecutionDetailDto?> GetAsync(ExecutionId executionId, CancellationToken cancellationToken)
    {
        var execution = await context.Executions.AsNoTracking().FirstOrDefaultAsync(e => e.Id == executionId, cancellationToken);
        if (execution is null)
        {
            return null;
        }

        var tools = execution.ToolExecutions
            .OrderBy(t => t.Sequence)
            .Select(t => new ToolExecutionDto(
                t.Id.Value,
                t.Sequence,
                t.ToolName,
                ApiNames.ToApi(t.Status),
                t.ExitCode,
                t.InputJson,
                t.OutputJson,
                t.DenialReason,
                t.StartedAt,
                t.FinishedAt))
            .ToArray();

        return new ExecutionDetailDto(MapSummary(execution), execution.Checkpoint, tools);
    }

    private static ExecutionSummaryDto MapSummary(AgentExecution e) => new(
        e.Id.Value,
        e.TaskId.Value,
        ApiNames.ToApi(e.Step),
        e.Attempt,
        ApiNames.ToApi(e.Status),
        e.Model,
        new UsageDto(e.Usage.InputTokens, e.Usage.OutputTokens, e.Usage.CacheReadTokens, e.Usage.EstimatedCostUsd),
        e.Error,
        e.StartedAt,
        e.FinishedAt,
        e.Duration?.TotalSeconds);
}
