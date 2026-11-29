using DevAgent.Application.Abstractions.Persistence;
using DevAgent.Domain.Common;
using DevAgent.Domain.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DevAgent.Infrastructure.Persistence.Queries;

/// <summary>
/// Uses its own scope and DbContext: the caller's context may be tracking the same task, and a DbContext must not be
/// used concurrently while the caller awaits an external call.
/// </summary>
internal sealed class TaskStatusProbe(IServiceScopeFactory scopeFactory) : ITaskStatusProbe
{
    public async Task<AgentTaskStatus?> GetStatusAsync(TaskId taskId, CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<DevAgentDbContext>();
        return await context.Tasks.AsNoTracking()
            .Where(task => task.Id == taskId)
            .Select(task => (AgentTaskStatus?)task.Status)
            .FirstOrDefaultAsync(cancellationToken);
    }
}
