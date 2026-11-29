using DevAgent.Application.Common;
using DevAgent.Domain.Tasks;

namespace DevAgent.Application.Features.Tasks;

internal static class TaskMapping
{
    public static string Api(this AgentTaskStatus status) => ApiNames.ToApi(status);
}
