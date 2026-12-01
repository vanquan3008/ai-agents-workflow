using DevAgent.Application.Common;
using DevAgent.Application.Features.Approvals;
using DevAgent.Worker.Hosting;
using DevAgent.Worker.Jobs;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using Shouldly;
using MsOptions = Microsoft.Extensions.Options.Options;

namespace DevAgent.Worker.Tests;

public sealed class ApprovalExpirySweeperTests
{
    [Fact]
    public async Task Each_overdue_approval_is_expired_and_one_failure_does_not_stop_the_others()
    {
        var conflicting = Guid.NewGuid();
        var overdue = new[] { Guid.NewGuid(), conflicting, Guid.NewGuid() };
        var expire = new ExpireHandler(conflicting);

        var services = new ServiceCollection()
            .AddSingleton<IQueryHandler<ListOverdueApprovalsQuery, IReadOnlyList<Guid>>>(new ListHandler(overdue))
            .AddSingleton<ICommandHandler<ExpireApprovalCommand, bool>>(expire)
            .BuildServiceProvider();

        var sweeper = new ApprovalExpirySweeper(
            services.GetRequiredService<IServiceScopeFactory>(),
            MsOptions.Create(new WorkerOptions()),
            new FakeTimeProvider(),
            NullLogger<ApprovalExpirySweeper>.Instance);

        var expired = await sweeper.SweepOnceAsync(TestContext.Current.CancellationToken);

        expired.ShouldBe(2);
        expire.Attempted.ShouldBe(overdue);
    }

    private sealed class ListHandler(IReadOnlyList<Guid> ids) : IQueryHandler<ListOverdueApprovalsQuery, IReadOnlyList<Guid>>
    {
        public Task<Result<IReadOnlyList<Guid>>> HandleAsync(ListOverdueApprovalsQuery query, CancellationToken cancellationToken) =>
            Task.FromResult<Result<IReadOnlyList<Guid>>>(ids.Take(query.MaxCount).ToArray());
    }

    private sealed class ExpireHandler(Guid conflicting) : ICommandHandler<ExpireApprovalCommand, bool>
    {
        public List<Guid> Attempted { get; } = [];

        public Task<Result<bool>> HandleAsync(ExpireApprovalCommand command, CancellationToken cancellationToken)
        {
            Attempted.Add(command.ApprovalId);
            return command.ApprovalId == conflicting
                ? throw new InvalidOperationException("Concurrent decision.")
                : Task.FromResult<Result<bool>>(true);
        }
    }
}
