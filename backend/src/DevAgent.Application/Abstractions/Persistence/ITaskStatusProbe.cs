using DevAgent.Domain.Common;
using DevAgent.Domain.Tasks;

namespace DevAgent.Application.Abstractions.Persistence;

/// <summary>
/// Reads a task's committed status outside the caller's unit of work, so a long-running step can notice a change made
/// by another request (for example a cancel) while it waits on an external call.
/// </summary>
public interface ITaskStatusProbe
{
    /// <summary>Returns the committed status, or null when the task no longer exists.</summary>
    Task<AgentTaskStatus?> GetStatusAsync(TaskId taskId, CancellationToken cancellationToken);
}
