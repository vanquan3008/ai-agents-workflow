using DevAgent.Application.Abstractions.Integrations;
using DevAgent.Application.Common;

namespace DevAgent.Infrastructure.Integrations;

/// <summary>
/// GitHub is unavailable (Mode = Disabled, or Mode = App before the GitHub App adapter exists).
/// Fails loudly so the orchestrator blocks the task with a reason instead of pretending to succeed.
/// </summary>
internal sealed class UnavailableSourceControlGateway(string reason) : ISourceControlGateway
{
    public Task<string> GetBranchHeadAsync(RepositoryCoordinates repository, string branch, CancellationToken cancellationToken) =>
        throw new IntegrationNotConfiguredException(reason);

    public Task<IReadOnlyList<RepositoryFile>> ListFilesAsync(RepositoryCoordinates repository, string commitSha, int maxFiles, CancellationToken cancellationToken) =>
        throw new IntegrationNotConfiguredException(reason);

    public Task<PullRequestInfo?> FindPullRequestAsync(RepositoryCoordinates repository, string headBranch, CancellationToken cancellationToken) =>
        throw new IntegrationNotConfiguredException(reason);

    public Task<PullRequestInfo> CreatePullRequestAsync(CreatePullRequestRequest request, CancellationToken cancellationToken) =>
        throw new IntegrationNotConfiguredException(reason);
}
