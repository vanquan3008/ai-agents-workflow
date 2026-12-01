namespace DevAgent.Domain.Common;

public readonly record struct RepositoryId(Guid Value)
{
    public static RepositoryId New() => new(Guid.CreateVersion7());

    public override string ToString() => Value.ToString();
}
