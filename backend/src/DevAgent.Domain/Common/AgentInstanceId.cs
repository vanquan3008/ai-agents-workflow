namespace DevAgent.Domain.Common;

public readonly record struct AgentInstanceId(Guid Value)
{
    public static AgentInstanceId New() => new(Guid.CreateVersion7());

    public override string ToString() => Value.ToString();
}
