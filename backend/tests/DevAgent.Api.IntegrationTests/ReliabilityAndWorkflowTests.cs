using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using DevAgent.Application.Abstractions.Integrations;
using DevAgent.Application.Abstractions.Messaging;
using DevAgent.Application.AgentRuntime.Jobs;
using DevAgent.Application.AgentRuntime.Orchestration;
using DevAgent.Application.Features.Notifications;
using DevAgent.Application.Features.Tasks;
using DevAgent.Domain.Common;
using DevAgent.Domain.Executions;
using DevAgent.Domain.Tasks;
using DevAgent.Domain.Tasks.Repositories;
using DevAgent.Domain.Workflows;
using DevAgent.Infrastructure.Persistence;
using DevAgent.Infrastructure.Persistence.Jobs;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace DevAgent.Api.IntegrationTests;

public sealed class ReliabilityAndWorkflowTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string Sha = "0123456789abcdef0123456789abcdef01234567";
    private const string Reconciler = "reconciler-a";
    private const string OtherReconciler = "reconciler-b";
    private static readonly TimeSpan ClaimDuration = TimeSpan.FromMinutes(5);
    private static readonly Guid Owner = TestData.OwnerUserId.Value;
    private static readonly Guid Requester = TestData.RequesterUserId.Value;

    private async Task<Guid> ArrangeAsync()
    {
        Assert.SkipUnless(factory.DockerAvailable, "Cần Docker.");
        _ = factory.CreateClient();
        await factory.SeedAsync();
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<DevAgentDbContext>();
        return (await db.Repositories.FirstAsync(TestContext.Current.CancellationToken)).Id.Value;
    }

    [Fact]
    public async Task Expired_attempt_cannot_update_job_even_after_the_same_worker_leases_it_again()
    {
        await ArrangeAsync();
        var ct = TestContext.Current.CancellationToken;
        using var scope = factory.Services.CreateScope();
        var services = scope.ServiceProvider;
        var db = services.GetRequiredService<DevAgentDbContext>();
        var queue = services.GetRequiredService<IJobQueue>();
        var store = services.GetRequiredService<IJobStore>();
        var jobType = $"test.lease.{Guid.NewGuid():N}";
        var duration = TimeSpan.FromMinutes(1);
        const string workerId = "same-worker";
        await queue.EnqueueAsync(new JobRequest(jobType, "{}", jobType, DateTimeOffset.UtcNow.AddDays(-1)), ct);
        await db.SaveChangesAsync(ct);

        var expired = (await store.LeaseAsync(workerId, 1, duration, null, ct)).ShouldHaveSingleItem();
        expired.Type.ShouldBe(jobType);
        await db.Jobs.Where(row => row.Id == expired.Id)
            .ExecuteUpdateAsync(set => set.SetProperty(row => row.LeasedUntil, row => DateTimeOffset.UtcNow.AddSeconds(-1)), ct);

        (await store.RenewLeaseAsync(expired, workerId, duration, ct)).ShouldBeFalse();
        (await store.CompleteAsync(expired, workerId, ct)).ShouldBeFalse();
        (await store.FailAsync(expired, workerId, "expired", TimeSpan.Zero, permanent: true, ct)).ShouldBeFalse();
        (await db.Jobs.AsNoTracking().SingleAsync(job => job.Id == expired.Id, ct)).Status.ShouldBe(JobStatus.Leased);

        var current = (await store.LeaseAsync(workerId, 1, duration, null, ct)).ShouldHaveSingleItem();
        current.Id.ShouldBe(expired.Id);
        current.Attempt.ShouldBe(expired.Attempt + 1);
        (await store.RenewLeaseAsync(expired, workerId, duration, ct)).ShouldBeFalse();
        (await store.CompleteAsync(expired, workerId, ct)).ShouldBeFalse();
        (await store.FailAsync(expired, workerId, "expired", TimeSpan.Zero, permanent: true, ct)).ShouldBeFalse();
        (await store.RenewLeaseAsync(current, workerId, duration, ct)).ShouldBeTrue();
        (await store.CompleteAsync(current, workerId, ct)).ShouldBeTrue();
        (await db.Jobs.AsNoTracking().SingleAsync(job => job.Id == current.Id, ct)).Status.ShouldBe(JobStatus.Completed);
    }

    [Fact]
    public async Task Worker_dying_on_last_attempt_is_reconciled_to_failed_task()
    {
        var repositoryId = await ArrangeAsync();
        var ct = TestContext.Current.CancellationToken;
        TaskId taskId;
        Guid jobId;

        // Arrange: task in PLANNING, a running execution, and a job on its last attempt with an expired lease.
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<DevAgentDbContext>();
            var repo = await db.Repositories.SingleAsync(r => r.Id == new RepositoryId(repositoryId), ct);
            var task = AgentTask.Create(repo.ProjectId, repo.Id, "t", "d", new TaskSource(TaskChannel.Api, null),
                new IdempotencyKey($"dl-{Guid.NewGuid():N}"), TestData.OwnerUserId, DateTimeOffset.UtcNow);
            task.StartPlanning(Sha, "b", WorkflowDefinition.Default, 0, Actor.System, DateTimeOffset.UtcNow);
            db.Tasks.Add(task);
            db.Executions.Add(AgentExecution.Start(task.Id, AgentStep.Planner, 1, null, "m", "dead-worker", DateTimeOffset.UtcNow));
            jobId = Guid.CreateVersion7();
            db.Jobs.Add(new JobRecord
            {
                Id = jobId,
                Type = JobTypes.ProcessTask,
                Payload = JsonSerializer.Serialize(new ProcessTaskPayload(task.Id.Value)),
                DeduplicationKey = $"dl-test:{jobId}",
                Status = JobStatus.Leased,
                Attempt = 5,
                MaxAttempts = 5,
                LeasedBy = "dead-worker",
                LeasedUntil = DateTimeOffset.UtcNow.AddMinutes(-1),
                AvailableAt = DateTimeOffset.UtcNow.AddMinutes(-10),
                CreatedAt = DateTimeOffset.UtcNow,
                UpdatedAt = DateTimeOffset.UtcNow,
            });
            await db.SaveChangesAsync(ct);
            taskId = task.Id;
        }

        // The next lease sweep dead-letters the job; reconciliation then updates the task.
        using (var scope = factory.Services.CreateScope())
        {
            var store = scope.ServiceProvider.GetRequiredService<IJobStore>();
            (await store.LeaseAsync("other-worker", 10, TimeSpan.FromMinutes(1), null, ct)).ShouldNotContain(j => j.Id == jobId);
            var deadLetters = scope.ServiceProvider.GetRequiredService<IDeadLetterJobStore>();
            var dead = await deadLetters.ClaimDeadLettersAsync(Reconciler, 50, ClaimDuration, ct);
            var mine = dead.Single(d => d.Id == jobId);

            var orchestrator = ActivatorUtilities.CreateInstance<AgentOrchestrator>(scope.ServiceProvider,
                (IEnumerable<Application.AgentRuntime.Steps.IWorkflowStep>)[]);
            var handler = ActivatorUtilities.CreateInstance<ProcessTaskJobHandler>(scope.ServiceProvider, (IAgentOrchestrator)orchestrator, new StubWorker());
            await handler.OnDeadLetterAsync(mine, ct);
            (await deadLetters.CompleteDeadLetterAsync(mine.Id, Reconciler, ct)).ShouldBeTrue();
        }

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<DevAgentDbContext>();
            var task = await scope.ServiceProvider.GetRequiredService<ITaskRepository>().GetByIdAsync(taskId, ct);
            task!.Status.ShouldBe(AgentTaskStatus.Failed);
            task.StatusReason!.ShouldContain("Lease hết hạn");
            (await db.Executions.SingleAsync(e => e.TaskId == taskId, ct)).Status.ShouldBe(ExecutionStatus.Failed);
            var job = await db.Jobs.SingleAsync(j => j.Id == jobId, ct);
            job.Status.ShouldBe(JobStatus.DeadLetter);
            job.DeadLetteredAt.ShouldNotBeNull();
            job.ReconciledAt.ShouldNotBeNull();
            (await scope.ServiceProvider.GetRequiredService<IDeadLetterJobStore>().ClaimDeadLettersAsync(Reconciler, 50, ClaimDuration, ct)).ShouldNotContain(d => d.Id == jobId);
        }
    }

    [Fact]
    public async Task Reconciliation_claim_is_recoverable_after_worker_crash()
    {
        await ArrangeAsync();
        var ct = TestContext.Current.CancellationToken;
        var jobId = Guid.CreateVersion7();
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<DevAgentDbContext>();
            db.Jobs.Add(new JobRecord
            {
                Id = jobId,
                Type = "test.reconcile",
                Payload = "{}",
                DeduplicationKey = $"reconcile:{jobId}",
                Status = JobStatus.DeadLetter,
                Attempt = 1,
                MaxAttempts = 1,
                AvailableAt = DateTimeOffset.UtcNow,
                CreatedAt = DateTimeOffset.UtcNow,
                UpdatedAt = DateTimeOffset.UtcNow,
                DeadLetteredAt = DateTimeOffset.UtcNow,
            });
            await db.SaveChangesAsync(ct);
            var store = scope.ServiceProvider.GetRequiredService<IDeadLetterJobStore>();
            (await store.ClaimDeadLettersAsync(Reconciler, 100, ClaimDuration, ct)).ShouldContain(job => job.Id == jobId);
            (await store.ClaimDeadLettersAsync(OtherReconciler, 100, ClaimDuration, ct)).ShouldNotContain(job => job.Id == jobId);

            // Only the current claimant may record a result.
            (await store.ReleaseDeadLetterAsync(jobId, OtherReconciler, "stale worker", TimeSpan.Zero, ct)).ShouldBeFalse();
            (await store.ReleaseDeadLetterAsync(jobId, Reconciler, "retry reconciliation", TimeSpan.FromHours(1), ct)).ShouldBeTrue();

            // A failed reconciliation waits out its retry delay instead of running again on the next sweep.
            (await store.ClaimDeadLettersAsync(Reconciler, 100, ClaimDuration, ct)).ShouldNotContain(job => job.Id == jobId);
            await db.Jobs.Where(row => row.Id == jobId)
                .ExecuteUpdateAsync(set => set.SetProperty(row => row.LeasedUntil, row => DateTimeOffset.UtcNow.AddSeconds(-1)), ct);
            var reclaimed = (await store.ClaimDeadLettersAsync(Reconciler, 100, ClaimDuration, ct)).Single(job => job.Id == jobId);
            reclaimed.LastError.ShouldNotBeNull().ShouldNotContain("stale worker");
            reclaimed.LastError.ShouldNotBeNull().ShouldContain("retry reconciliation");

            await db.Entry(await db.Jobs.SingleAsync(job => job.Id == jobId, ct)).ReloadAsync(ct);
            (await db.Jobs.SingleAsync(job => job.Id == jobId, ct)).ReconciledAt.ShouldBeNull();

            // Simulate a crash after claiming reconciliation: the expired claim must be claimable again.
            await db.Jobs.Where(row => row.Id == jobId)
                .ExecuteUpdateAsync(set => set.SetProperty(row => row.LeasedUntil, row => DateTimeOffset.UtcNow.AddSeconds(-1)), ct);
        }

        using var recovery = factory.Services.CreateScope();
        var recoveredStore = recovery.ServiceProvider.GetRequiredService<IDeadLetterJobStore>();
        (await recoveredStore.ClaimDeadLettersAsync(OtherReconciler, 100, ClaimDuration, ct)).ShouldContain(job => job.Id == jobId);

        // The crashed worker's claim was taken over, so its late result must not be recorded.
        (await recoveredStore.CompleteDeadLetterAsync(jobId, Reconciler, ct)).ShouldBeFalse();
        (await recoveredStore.CompleteDeadLetterAsync(jobId, OtherReconciler, ct)).ShouldBeTrue();
        (await recoveredStore.ReleaseDeadLetterAsync(jobId, OtherReconciler, "late failure", TimeSpan.Zero, ct)).ShouldBeFalse();
        (await recoveredStore.ClaimDeadLettersAsync(OtherReconciler, 100, ClaimDuration, ct)).ShouldNotContain(job => job.Id == jobId);
    }

    [Fact]
    public async Task Notification_is_stored_in_same_transaction_and_sent_with_dedup_key()
    {
        var repositoryId = await ArrangeAsync();
        var ct = TestContext.Current.CancellationToken;
        var client = factory.ClientFor(Owner);

        var response = await client.SendAsync(new HttpRequestMessage(HttpMethod.Post, "/api/v1/tasks")
        {
            Content = JsonContent.Create(new { repositoryId, title = "Thông báo", description = "Mô tả" }),
            Headers = { { "Idempotency-Key", $"notify-{Guid.NewGuid():N}" } },
        }, ct);
        var taskId = (await response.Content.ReadFromJsonAsync<JsonElement>(ct)).GetProperty("taskId").GetGuid();

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<DevAgentDbContext>();
        var job = await db.Jobs.SingleAsync(j => j.DeduplicationKey == $"{JobTypes.SendNotification}:{taskId}:1", ct);

        var notifier = new CapturingNotifier();
        var handler = ActivatorUtilities.CreateInstance<NotificationJobHandler>(scope.ServiceProvider, (IChatNotifier)notifier);
        await handler.HandleAsync(new LeasedJob(job.Id, job.Type, job.Payload, 1, 5, DateTimeOffset.UtcNow.AddMinutes(1)), ct);

        var sent = notifier.Sent.ShouldHaveSingleItem();
        sent.Kind.ShouldBe(ChatNotificationKind.TaskAccepted);
        sent.Title.ShouldBe("Thông báo");
        sent.DeduplicationKey.ShouldBe(job.DeduplicationKey);
        sent.Link!.ShouldEndWith($"/tasks/{taskId}");
    }

    [Fact]
    public async Task Workflow_api_versions_changes_and_enforces_permissions()
    {
        var repositoryId = await ArrangeAsync();
        var ct = TestContext.Current.CancellationToken;
        var owner = factory.ClientFor(Owner);
        var url = $"/api/v1/repositories/{repositoryId}/workflow";

        var current = await owner.GetFromJsonAsync<JsonElement>(url, ct);
        var version = current.GetProperty("version").GetInt32();
        var definition = JsonSerializer.Deserialize<Dictionary<string, object?>>(current.GetProperty("definition").GetRawText())!;
        definition["planApproval"] = version % 2 == 0 ? "ALWAYS" : "ON_SENSITIVE";
        definition["maxFixIterations"] = 1;

        var requesterResponse = await factory.ClientFor(Requester).PutAsJsonAsync(url, new { expectedVersion = version, definition, comment = "x" }, ct);
        requesterResponse.StatusCode.ShouldBe(HttpStatusCode.Forbidden);

        var updated = await owner.PutAsJsonAsync(url, new { expectedVersion = version, definition, comment = "siết duyệt" }, ct);
        updated.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await updated.Content.ReadFromJsonAsync<JsonElement>(ct)).GetProperty("version").GetInt32().ShouldBe(version + 1);

        var stale = await owner.PutAsJsonAsync(url, new { expectedVersion = version, definition, comment = "cũ" }, ct);
        stale.StatusCode.ShouldBe(HttpStatusCode.Conflict);

        definition["reviewerBlockingSeverity"] = "CRITICAL";
        var loosened = await owner.PutAsJsonAsync(url, new { expectedVersion = version + 1, definition, comment = "nới" }, ct);
        loosened.StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        var revisions = await owner.GetFromJsonAsync<JsonElement>($"{url}/revisions", ct);
        revisions[0].GetProperty("version").GetInt32().ShouldBe(version + 1);
        revisions[0].GetProperty("comment").GetString().ShouldBe("siết duyệt");

        var outsider = factory.ClientFor(TestData.OutsiderUserId.Value);
        (await outsider.GetAsync(url, ct)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Concurrency_cap_applies_only_to_limited_job_type()
    {
        await ArrangeAsync();
        var ct = TestContext.Current.CancellationToken;
        using (var scope = factory.Services.CreateScope())
        {
            var queue = scope.ServiceProvider.GetRequiredService<IJobQueue>();
            var readyAt = DateTimeOffset.UtcNow.AddMinutes(-1);
            for (var i = 0; i < 3; i++)
            {
                await queue.EnqueueAsync(new JobRequest("test.limited", "{}", $"limited-{Guid.NewGuid():N}", readyAt), ct);
            }

            for (var i = 0; i < 2; i++)
            {
                await queue.EnqueueAsync(new JobRequest("test.free", "{}", $"free-{Guid.NewGuid():N}", readyAt), ct);
            }

            await scope.ServiceProvider.GetRequiredService<DevAgentDbContext>().SaveChangesAsync(ct);
        }

        using var leaseScope = factory.Services.CreateScope();
        var leased = await leaseScope.ServiceProvider.GetRequiredService<IJobStore>()
            .LeaseAsync("w", 50, TimeSpan.FromMinutes(1), new JobConcurrencyLimit("test.limited", 1), ct);

        leased.Count(j => j.Type == "test.limited").ShouldBe(1);
        leased.Count(j => j.Type == "test.free").ShouldBe(2);
    }

    [Theory]
    [InlineData(false, JobStatus.Queued)]
    [InlineData(true, JobStatus.DeadLetter)]
    public async Task Failure_of_current_attempt_updates_job_state(bool permanent, JobStatus expectedStatus)
    {
        await ArrangeAsync();
        var ct = TestContext.Current.CancellationToken;
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<DevAgentDbContext>();
        var queue = scope.ServiceProvider.GetRequiredService<IJobQueue>();
        var store = scope.ServiceProvider.GetRequiredService<IJobStore>();
        var jobType = $"test.failure.{Guid.NewGuid():N}";
        const string workerId = "failure-test-worker";
        await queue.EnqueueAsync(new JobRequest(jobType, "{}", jobType, DateTimeOffset.UtcNow.AddMinutes(-1)), ct);
        await db.SaveChangesAsync(ct);

        var job = (await store.LeaseAsync(workerId, 1, TimeSpan.FromMinutes(1), new JobConcurrencyLimit(jobType, 1), ct))
            .ShouldHaveSingleItem();
        job.Type.ShouldBe(jobType);
        (await store.FailAsync(job, workerId, "test failure", TimeSpan.FromSeconds(15), permanent, ct)).ShouldBeTrue();

        var record = await db.Jobs.AsNoTracking().SingleAsync(row => row.Id == job.Id, ct);
        record.Status.ShouldBe(expectedStatus);
        record.LastError.ShouldBe("test failure");
        record.LeasedBy.ShouldBeNull();
        record.LeasedUntil.ShouldBeNull();
        record.DeadLetteredAt.HasValue.ShouldBe(permanent);
        (record.AvailableAt - record.UpdatedAt).ShouldBe(TimeSpan.FromSeconds(15));
    }

    private sealed class StubWorker : IWorkerIdentity
    {
        public string WorkerId => "test-worker";
    }

    private sealed class CapturingNotifier : IChatNotifier
    {
        public List<ChatNotification> Sent { get; } = [];

        public Task NotifyAsync(ChatNotification notification, CancellationToken cancellationToken)
        {
            Sent.Add(notification);
            return Task.CompletedTask;
        }
    }
}
