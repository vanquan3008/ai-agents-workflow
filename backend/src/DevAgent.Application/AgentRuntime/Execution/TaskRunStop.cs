namespace DevAgent.Application.AgentRuntime.Execution;

/// <summary>Why a <see cref="TaskRunWatch"/> stopped the work it guards.</summary>
internal enum TaskRunStop
{
    /// <summary>The task used up its active processing time.</summary>
    Deadline = 1,

    /// <summary>The task left the active statuses elsewhere, typically because a user cancelled it.</summary>
    TaskInactive = 2,
}
