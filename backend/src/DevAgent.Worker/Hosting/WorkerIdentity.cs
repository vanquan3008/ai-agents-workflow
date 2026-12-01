using DevAgent.Application.AgentRuntime.Jobs;
using Microsoft.Extensions.Options;

namespace DevAgent.Worker.Hosting;

internal sealed class WorkerIdentity(IOptions<WorkerOptions> options) : IWorkerIdentity
{
    public string WorkerId { get; } = string.IsNullOrWhiteSpace(options.Value.WorkerId)
        ? $"{Environment.MachineName}-{Environment.ProcessId}"
        : options.Value.WorkerId;
}
