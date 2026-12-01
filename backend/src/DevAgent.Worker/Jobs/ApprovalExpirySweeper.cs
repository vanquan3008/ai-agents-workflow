using DevAgent.Application.Common;
using DevAgent.Application.Features.Approvals;
using DevAgent.Worker.Hosting;
using Microsoft.Extensions.Options;

namespace DevAgent.Worker.Jobs;

/// <summary>
/// Periodically expires overdue approval requests and times out the tasks waiting on them. Each approval runs in its
/// own scope so a concurrent decision on one request (an optimistic concurrency conflict) does not block the others.
/// </summary>
internal sealed partial class ApprovalExpirySweeper(
    IServiceScopeFactory scopeFactory,
    IOptions<WorkerOptions> options,
    TimeProvider clock,
    ILogger<ApprovalExpirySweeper> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(options.Value.ApprovalExpiryScanIntervalSeconds), clock);
        do
        {
            try
            {
                await SweepOnceAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
#pragma warning disable CA1031 // One failed sweep must not stop the worker.
            catch (Exception ex)
#pragma warning restore CA1031
            {
                LogSweepFailed(logger, ex);
            }
        }
        while (await WaitAsync(timer, stoppingToken));
    }

    /// <summary>Runs one sweep and returns how many approvals expired.</summary>
    internal async Task<int> SweepOnceAsync(CancellationToken cancellationToken)
    {
        IReadOnlyList<Guid> overdue;
        await using (var scope = scopeFactory.CreateAsyncScope())
        {
            var list = await scope.ServiceProvider.GetRequiredService<IQueryHandler<ListOverdueApprovalsQuery, IReadOnlyList<Guid>>>()
                .HandleAsync(new ListOverdueApprovalsQuery(options.Value.ApprovalExpiryBatchSize), cancellationToken);
            overdue = list.IsSuccess ? list.Value : [];
        }

        var expired = 0;
        foreach (var approvalId in overdue)
        {
            try
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                var result = await scope.ServiceProvider.GetRequiredService<ICommandHandler<ExpireApprovalCommand, bool>>()
                    .HandleAsync(new ExpireApprovalCommand(approvalId), cancellationToken);
                if (result is { IsSuccess: true, Value: true })
                {
                    expired++;
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
#pragma warning disable CA1031 // A conflict on one approval is retried on the next sweep.
            catch (Exception ex)
#pragma warning restore CA1031
            {
                LogExpireFailed(logger, ex, approvalId);
            }
        }

        return expired;
    }

    private static async Task<bool> WaitAsync(PeriodicTimer timer, CancellationToken token)
    {
        try
        {
            return await timer.WaitForNextTickAsync(token);
        }
        catch (OperationCanceledException)
        {
            return false;
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Approval expiry sweep failed")]
    private static partial void LogSweepFailed(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Expiring approval {ApprovalId} failed; it will be retried")]
    private static partial void LogExpireFailed(ILogger logger, Exception exception, Guid approvalId);
}
