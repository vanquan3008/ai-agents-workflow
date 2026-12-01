namespace DevAgent.Domain.Common;

public readonly record struct ApprovalId(Guid Value)
{
    public static ApprovalId New() => new(Guid.CreateVersion7());

    public override string ToString() => Value.ToString();
}
