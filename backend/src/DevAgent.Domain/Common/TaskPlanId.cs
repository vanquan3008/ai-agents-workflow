namespace DevAgent.Domain.Common;

public readonly record struct TaskPlanId(Guid Value)
{
    public static TaskPlanId New() => new(Guid.CreateVersion7());

    public override string ToString() => Value.ToString();
}
