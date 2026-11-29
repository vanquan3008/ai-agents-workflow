using DevAgent.Application.Abstractions.Persistence;
using DevAgent.Domain.Common;
using DevAgent.Domain.Tasks;

namespace DevAgent.Application.AgentRuntime.Execution;

/// <summary>
/// Guards one long external call (such as a model request) for a task. <see cref="Token"/> is cancelled when the job is
/// cancelled, when the task's remaining active time runs out, or when polling sees the task leave the active statuses.
/// Dispose it before using the step's unit of work again.
/// </summary>
internal sealed class TaskRunWatch : IAsyncDisposable
{
    private readonly CancellationTokenSource _deadline;
    private readonly CancellationTokenSource _inactive = new();
    private readonly CancellationTokenSource _linked;
    private readonly Task _poller;

    public TaskRunWatch(
        TaskId taskId,
        TimeSpan remaining,
        TimeSpan pollInterval,
        ITaskStatusProbe probe,
        TimeProvider clock,
        CancellationToken jobToken)
    {
        _deadline = new CancellationTokenSource(remaining > TimeSpan.Zero ? remaining : TimeSpan.Zero, clock);
        _linked = CancellationTokenSource.CreateLinkedTokenSource(jobToken, _deadline.Token, _inactive.Token);
        _poller = PollAsync(taskId, pollInterval, probe, clock);
    }

    public CancellationToken Token => _linked.Token;

    /// <summary>Why the watch stopped the work; null while running or when only the job token was cancelled.</summary>
    public TaskRunStop? StopReason =>
        _inactive.IsCancellationRequested ? TaskRunStop.TaskInactive
        : _deadline.IsCancellationRequested ? TaskRunStop.Deadline
        : null;

    public async ValueTask DisposeAsync()
    {
        await _linked.CancelAsync();
        await _poller;
        _linked.Dispose();
        _inactive.Dispose();
        _deadline.Dispose();
    }

    private async Task PollAsync(TaskId taskId, TimeSpan interval, ITaskStatusProbe probe, TimeProvider clock)
    {
        try
        {
            using var timer = new PeriodicTimer(interval, clock);
            while (await timer.WaitForNextTickAsync(_linked.Token))
            {
                AgentTaskStatus? status;
                try
                {
                    status = await probe.GetStatusAsync(taskId, _linked.Token);
                }
                catch (OperationCanceledException)
                {
                    return;
                }
#pragma warning disable CA1031 // A failed probe is retried on the next tick; the deadline still bounds the call.
                catch (Exception)
#pragma warning restore CA1031
                {
                    continue;
                }

                if (status is not { } current || !AgentTaskStateMachine.IsActive(current))
                {
                    await _inactive.CancelAsync();
                    return;
                }
            }
        }
        catch (OperationCanceledException)
        {
            // The guarded call finished or the job was cancelled.
        }
    }
}
