using DevAgent.Application.Abstractions.Messaging;
using DevAgent.Infrastructure.Options;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace DevAgent.Infrastructure.Persistence.Jobs;

/// <summary>Enqueues jobs in the caller?s business transaction.</summary>
internal sealed class PostgresJobQueue(DevAgentDbContext context, IOptions<JobQueueOptions> options, TimeProvider clock) : IJobQueue
{
    public async Task EnqueueAsync(JobRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        // Deduplicate against both pending rows in the DbContext and rows already in the database.
        var pendingDuplicate = context.ChangeTracker.Entries<JobRecord>()
            .Any(e => e.State == EntityState.Added && e.Entity.DeduplicationKey == request.DeduplicationKey);
        if (pendingDuplicate || await context.Jobs.AnyAsync(j => j.DeduplicationKey == request.DeduplicationKey, cancellationToken))
        {
            return;
        }

        var now = clock.GetUtcNow();
        context.Jobs.Add(new JobRecord
        {
            Id = Guid.CreateVersion7(),
            Type = request.Type,
            Payload = request.PayloadJson,
            DeduplicationKey = request.DeduplicationKey,
            Status = JobStatus.Queued,
            Attempt = 0,
            MaxAttempts = options.Value.MaxAttempts,
            AvailableAt = request.AvailableAt ?? now,
            CreatedAt = now,
            UpdatedAt = now,
        });
    }
}
