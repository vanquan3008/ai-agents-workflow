using DevAgent.Domain.Common;

namespace DevAgent.Domain.Repositories.Repositories;

public interface ICodeRepositoryStore
{
    Task<CodeRepository?> GetByIdAsync(RepositoryId id, CancellationToken cancellationToken);

    Task<bool> ExistsAsync(string owner, string name, CancellationToken cancellationToken);

    void Add(CodeRepository repository);
}
