namespace DevAgent.Domain.Common;

public readonly record struct ToolExecutionId(Guid Value)
{
    public static ToolExecutionId New() => new(Guid.CreateVersion7());

    public override string ToString() => Value.ToString();
}
