namespace DevAgent.Domain.Common;

public readonly record struct ExecutionId(Guid Value)
{
    public static ExecutionId New() => new(Guid.CreateVersion7());

    public override string ToString() => Value.ToString();
}
