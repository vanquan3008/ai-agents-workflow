using DevAgent.Application.Common;
using DevAgent.Domain.Approvals.Repositories;

namespace DevAgent.Application.Features.Approvals;

/// <summary>System query for the worker's expiry sweep; it is not exposed over HTTP.</summary>
public sealed record ListOverdueApprovalsQuery(int MaxCount);

internal sealed class ListOverdueApprovalsHandler(IApprovalRepository approvals, TimeProvider clock)
    : IQueryHandler<ListOverdueApprovalsQuery, IReadOnlyList<Guid>>
{
    public async Task<Result<IReadOnlyList<Guid>>> HandleAsync(ListOverdueApprovalsQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(query.MaxCount);

        var ids = await approvals.ListOverduePendingAsync(clock.GetUtcNow(), query.MaxCount, cancellationToken);
        return ids.Select(id => id.Value).ToArray();
    }
}
