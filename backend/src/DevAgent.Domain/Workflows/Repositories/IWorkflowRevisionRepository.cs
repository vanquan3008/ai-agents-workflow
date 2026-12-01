using DevAgent.Domain.Common;

namespace DevAgent.Domain.Workflows.Repositories;

public interface IWorkflowRevisionRepository
{
    Task<IReadOnlyList<WorkflowRevision>> ListByRepositoryAsync(RepositoryId repositoryId, int limit, CancellationToken cancellationToken);

    void Add(WorkflowRevision revision);
}
