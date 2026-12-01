using DevAgent.Application.Abstractions.Security;
using DevAgent.Domain.Common;

namespace DevAgent.Worker.Hosting;

/// <summary>
/// The worker has no user: every action runs as an agent or the system, so agents can never invoke
/// use cases that need a user's permission, such as approving changes.
/// </summary>
internal sealed class NoCurrentUser : ICurrentUser
{
    public UserId? UserId => null;
}
