namespace DevAgent.Domain.Common;

public readonly record struct AgentProfileId(Guid Value)
{
    public static AgentProfileId New() => new(Guid.CreateVersion7());

    public override string ToString() => Value.ToString();
}
