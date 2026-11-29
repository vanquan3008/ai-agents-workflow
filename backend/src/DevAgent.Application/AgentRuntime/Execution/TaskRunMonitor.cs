using DevAgent.Application.Abstractions.Persistence;
using DevAgent.Application.Options;
using DevAgent.Domain.Tasks;
using Microsoft.Extensions.Options;

namespace DevAgent.Application.AgentRuntime.Execution;

/// <summary>
/// Creates a <see cref="TaskRunWatch"/> bounded by the task's remaining active time. The orchestrator checks the
/// timeout only before a step starts, so without this a single slow call could outlive the task's time limit or a cancel.
/// </summary>
internal sealed class TaskRunMonitor(ITaskStatusProbe probe, IOptions<AgentLimitsOptions> limits, TimeProvider clock)
{
    public TaskRunWatch Watch(AgentTask task, CancellationToken jobToken)
    {
        ArgumentNullException.ThrowIfNull(task);
        var options = limits.Value;
        var remaining = TimeSpan.FromMinutes(options.TaskTimeoutMinutes) - task.ActiveDuration(clock.GetUtcNow());
        return new TaskRunWatch(task.Id, remaining, TimeSpan.FromSeconds(options.TaskStatusPollSeconds), probe, clock, jobToken);
    }
}
