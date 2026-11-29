# Source code audit · M0

Reviewed 2026-11-26 on `feat/devagent-foundation`, starting from `dc8b27c` and the working-tree refactor. DevAgent accepts engineering tasks, prepares plans, and routes sensitive proposals to an authorized reviewer. The assessment assumes a single-organization pilot with a small team and the default two concurrent task jobs.

See the [architecture review](ARCHITECTURE_REVIEW.md), [security review](SECURITY_REVIEW.md), [frontend review](FRONTEND_REVIEW.md), and [implementation roadmap](../IMPLEMENTATION_ROADMAP.md).

## Pilot follow-up · 2026-11-28

Reviewed `a8f1923` and the lease update in the working tree against the Engineering Department brief. The application has an integrated planning pilot. The next product milestone is a verified change on one authorized repository, starting with a local fixture. [Repository boundaries](../REPOSITORY_STRUCTURE.md) · [Pilot delivery order](../IMPLEMENTATION_ROADMAP.md#pilot-delivery-order)

```mermaid
sequenceDiagram
    participant D as Dashboard
    participant A as API and Application
    participant P as PostgreSQL
    participant W as Worker and AgentRuntime
    D->>A: Create task with an idempotency key
    A->>P: Persist task, audit and job
    W->>P: Lease job and pin commit and workflow
    W->>W: Plan within budget and evaluate policy
    alt Planner needs clarification
        W->>P: Persist question and pause
    else Plan requires approval
        W->>P: Persist plan and approval request
        D->>A: Authorized reviewer approves
        A->>P: Persist decision and resume job
        W->>P: Block at implementation step
    else Plan can proceed
        W->>P: Block at implementation step
    end
    P-->>A: Change notification
    A-->>D: SignalR event and dashboard refetch
```

### Capability baseline

Scores use the same scale across areas. **0** means no executable path, **2** means a model, contract, or adapter stub, **4** means a partial executable path, **6** means an integrated path tested locally, **8** means verified with representative external systems or load, and **10** means verified against agreed production targets. External operation and performance are unverified for this pass.

| Area | Score | Evidence |
| --- | --- | --- |
| Layer boundaries and domain ownership | 6 | Architecture tests exercise project boundaries, AI SDK placement and domain repository contracts. [Architecture tests](../../backend/tests/DevAgent.ArchitectureTests/LayerDependencyTests.cs) |
| Intake, project access and approvals | 6 | The dashboard/API path authorizes a project action, requires an active repository, deduplicates by key and queues processing. Approval covers a particular plan revision. [CreateTask](../../backend/src/DevAgent.Application/Features/Tasks/CreateTask.cs) · [Planning tests](../../backend/tests/DevAgent.Application.Tests/AgentOrchestratorTests.cs) |
| Planner, provider and budgets | 6 | The fixed Planner has Fake and Anthropic clients and caps calls, tokens and estimated cost. Deterministic tests exercise the policy and budget outcomes. Live Anthropic operation was not verified. [PlanningStep](../../backend/src/DevAgent.Application/AgentRuntime/Steps/PlanningStep.cs) · [Provider registrations](../../backend/src/DevAgent.Infrastructure/DependencyInjection.cs#L188-L219) |
| Queue, concurrency and recovery | 6 | PostgreSQL uses bounded leasing, retry and dead-letter recovery. Queue updates are scoped to the current attempt after SRC-013. Transactional fencing of future tool and publishing effects remains an open design and testing requirement. [PostgresJobLeaseStore](../../backend/src/DevAgent.Infrastructure/Persistence/Jobs/PostgresJobLeaseStore.cs) · [Recovery tests](../../backend/tests/DevAgent.Api.IntegrationTests/ReliabilityAndWorkflowTests.cs) |
| Repository intelligence and context | 2 | The Planner receives a bounded list of file paths from a simulated repository gateway. Source content retrieval and indexing are absent from the runtime path. [PlanningStep](../../backend/src/DevAgent.Application/AgentRuntime/Steps/PlanningStep.cs#L57-L64) · [Simulated source control adapter](../../backend/src/DevAgent.Infrastructure/Integrations/FakeSourceControlGateway.cs) |
| Agent specialization, assignment, handoffs and shared memory | 2 | Domain types represent agent profiles and executions. Worker DI registers a fixed step sequence. Assignment, delegation and shared memory have no integrated path. [AgentRuntimeModule](../../backend/src/DevAgent.Application/AgentRuntime/AgentRuntimeModule.cs) · [AgentProfile](../../backend/src/DevAgent.Domain/Agents/AgentProfile.cs) |
| Git workspace, code changes, build, test, review and delivery | 2 | Workflow states exist. `PendingImplementationStep` blocks Coding through Publishing until the sandbox and downstream steps are implemented. [Step](../../backend/src/DevAgent.Application/AgentRuntime/Steps/PendingImplementationStep.cs) |
| External sources and incident intelligence | 4 | Discord outbound uses a persisted job. The API maps no inbound Issue, Discord, Slack, or AppInternal endpoints. GitHub App selects an unavailable gateway. AppInternal contracts are unverified. [API routes](../../backend/src/DevAgent.Api/Program.cs#L74-L85) · [Integration registrations](../../backend/src/DevAgent.Infrastructure/DependencyInjection.cs#L203-L237) |
| Observability and frontend | 6 | The code exposes telemetry, persisted execution records and a 2D office. Integration tests cover revoked subscriptions and expired tokens. Three-dimensional rendering and representative frontend performance are unverified. [Realtime access tests](../../backend/tests/DevAgent.Api.IntegrationTests/RealtimeAccessTests.cs) · [Office states](../../frontend/src/features/office/model/stations.ts) |

### Findings and next checks

| ID | Priority and classification | Root cause and impact | Change and verification |
| --- | --- | --- | --- |
| SRC-013 | High · confirmed defect, fixed · small | Renew checked expiration, while complete and fail only checked job and worker identity. An expired attempt could complete the job before recovery. A worker identity can also own successive attempts. | Queue updates require the current attempt and an unexpired lease. The Worker records rejected results as lease loss. The PostgreSQL regression reproduced `Completed` from an expired lease before the fix and checks stale rejection before and after re-leasing. [Lease guards](../../backend/src/DevAgent.Infrastructure/Persistence/Jobs/PostgresJobLeaseStore.cs) · [Regression test](../../backend/tests/DevAgent.Api.IntegrationTests/ReliabilityAndWorkflowTests.cs#L41-L80) |
| SRC-001 | High · incomplete · large | The code reaches the implementation placeholder because the registered sandbox is unavailable. Ordinary tasks can plan and pass approvals, then stop before any code change. | Implement one isolated fixture workflow in stages. Persist commit, actual diff, build/test exit codes and independent review evidence before making the delivery state available. [Step](../../backend/src/DevAgent.Application/AgentRuntime/Steps/PendingImplementationStep.cs) |
| SRC-005 | Medium · confirmed limitation · medium | `CancelTask` persists task cancellation. The in-flight Planner uses the job cancellation token. An ongoing provider call can continue until it returns or the job token is canceled. | Add cooperative cancellation that observes durable task state and verify closure and usage accounting with a blocked fake model call. [CancelTask](../../backend/src/DevAgent.Application/Features/Tasks/CancelTask.cs) · [Model invocation](../../backend/src/DevAgent.Application/AgentRuntime/Steps/PlanningStep.cs#L82-L90) |
| SRC-014 | Medium · architectural limitation · medium | `CreateTask` requires an active repository and `AgentTask` stores a required repository ID. This represents current repository maintenance and excludes project creation or research without a repository. | Preserve the existing API. Define a concrete repo-free case before introducing request and assignment lifecycles. Verify both intake paths. [CreateTask](../../backend/src/DevAgent.Application/Features/Tasks/CreateTask.cs#L18-L49) · [AgentTask](../../backend/src/DevAgent.Domain/Tasks/AgentTask.cs#L128-L153) |

Changes to the job row do not fence database or external writes made inside a handler. Test each future code, build, and publishing step for recovery and effect deduplication before enabling it. The existing planning, approval, and office behavior can serve as the baseline for those tests.

### Follow-up verification

- `dotnet build DevAgent.slnx -c Release --no-restore` passed with zero warnings and errors. `dotnet format DevAgent.slnx --verify-no-changes --no-restore` passed. `dotnet ef migrations has-pending-model-changes` reported no model changes.
- `dotnet test DevAgent.slnx -c Release --no-build` passed 189 tests, including 34 API integration tests against PostgreSQL. The new lease regression passed in that run after reproducing the original failure.
- `npm run typecheck`, `npm run lint`, `npm test` and `npm run build` passed. Vitest ran 59 tests.

## Verification

The following results are from the 2026-11-26 audit.

| Check | Result |
| --- | --- |
| Backend restore and Release build | Succeeded with 0 warnings and 0 errors. |
| Backend tests | 151 passed. Domain 67, Application 43, Infrastructure 6, Worker 7, Architecture 7, and API integration 21. Integration tests used Testcontainers and PostgreSQL. |
| Backend formatting | `dotnet format DevAgent.slnx --verify-no-changes --no-restore` passed. |
| EF Core model | `dotnet ef migrations has-pending-model-changes` reported no changes. |
| Frontend | TypeScript, lint, 23 Vitest tests, and production build passed. Removing broken production source maps cleared the build warning. |
| Containers | Built API, Worker, and dashboard images. The isolated Compose stack started healthy with a fresh PostgreSQL database. |
| Planner smoke test | Ordinary, sensitive, and incomplete requests reached `BLOCKED`, `WAITING_FOR_APPROVAL`, and `NEEDS_CLARIFICATION` respectively. |
| Browser smoke test | Edge loaded the overview, task list, task detail, approvals, and project detail against the Compose stack. All five pages fit at 1,440 px and 390 px without page-level horizontal overflow. |

## Capability matrix

| Capability | State | Evidence |
| --- | --- | --- |
| Identity, JWT, refresh rotation, and account lockout | Implemented | `Api/Auth`, `Features/Auth`, and `AuthTests`. |
| Project authorization and denial audit | Implemented | `ProjectAccess` and `ProjectRolePermissions`. See SEC-010 for active realtime subscriptions. |
| Task lifecycle and append-only audit entries | Implemented | `AgentTaskStateMachine`, `AgentTaskTests`, and `Domain/Auditing/AuditEntry.cs`. |
| Durable queue, lease renewal, and dead-letter reconciliation | Implemented | `PostgresJobLeaseStore`, `PostgresDeadLetterStore`, and `ReliabilityAndWorkflowTests`. |
| Worker concurrency and graceful shutdown | Implemented | `JobQueueWorker` uses job-type limits and one service scope per job. |
| Notification outbox | Implemented | `Features/Notifications/TaskNotificationOutbox.cs`. |
| Model call, token, and USD controls | Implemented | `AgentRuntime/Budget/BudgetGuard.cs` and `WorkflowAndBudgetTests`. |
| Repository policy and plan-version approval | Implemented | `ChangePolicyEvaluator` and `Approval.ForPlan`. |
| Task realtime and persisted timeline | Implemented | `PostgresTaskEventPublisher.cs`, `PostgresTaskEventListener.cs`, `TasksHub.cs`, and the dashboard's API refetch. |
| Serilog, OpenTelemetry, OTLP, and sensitive-log redaction | Implemented | `Infrastructure/Observability`. |
| Model provider and Planner runtime | Partial | `IModelClient.CompleteAsync`, Fake and Anthropic adapters, and a fixed Planner. |
| Agent registry and versioning | Partial | `AgentProfile` and its table exist. The current Planner does not assign a profile. |
| Recovery checkpoints and tool records | Partial | Jobs advance by step. The runtime does not write `Checkpoint` or `ToolExecution` records. |
| Tools, sandbox, Coding, Testing, Reviewer, and Publisher | Missing | `PendingImplementationStep` blocks steps that require those capabilities. |
| Diff approval, PR creation, and PR recovery | Missing | Domain and gateway contracts exist for later implementation. |
| Context management, memory, and repository intelligence | Missing | The Planner's direct context contains a bug description and repository file paths. |
| Workflow graph, evaluation, multi-agent dispatch, and organization isolation | Missing | The repository's `WorkflowDefinition` configures a fixed pipeline. Project membership is the current isolation boundary. |

## Findings

| ID | Priority | Evidence and concrete impact | Proposed change and acceptance |
| --- | --- | --- | --- |
| SRC-001 | High | `PendingImplementationStep` moves Coding, Testing, Reviewing, and Publishing states to `BLOCKED`. An ordinary task can produce a plan, then stops before a fix or PR. | Implement the sandbox and downstream steps in their roadmap order. Verify a pilot task reaches `COMPLETED` with a real PR and stored test evidence. |
| SRC-002 | High | `PlannerAgent.SystemPrompt` and step selection in `AgentOrchestrator` are fixed in code. Each new agent or execution shape requires application changes. | Add immutable agent versions and a bounded runtime under ADR-0001. Verify current Planner behavior and execution-to-version traceability. |
| SRC-003 | Medium | `AgentProfile` has an EF table, while `PlanningStep` starts executions without a profile. Runs cannot trace their agent configuration through this record. | Evolve the type into the versioned registry planned for M2. Verify management permissions and version links. |
| SRC-004 | Medium | `AgentExecution.SaveCheckpoint` and `BeginTool` have no production callers. The Worker resumes by step and execution detail cannot report tool calls. | After a runtime loop exists, record invocations and checkpoints. Verify a restart resumes without repeating a completed side effect. |
| SRC-005 | Medium | A task cancel updates persisted state. An in-flight Planner request receives the job cancellation token, which does not observe the task update. Up to one ongoing model call can continue and incur cost. | Link active work to task cancellation. Verify a canceled task interrupts a live model call and closes the execution. |
| SRC-006 | Medium | `IModelClient` returns a text completion and the provider is selected in settings. Agents cannot choose distinct providers or request native structured results and tools. | Add the provider registry and an encrypted credential model in M2. Verify two providers work and credentials stay out of API responses and logs. |
| SRC-007 | Medium | `WorkflowDefinition` stores configuration for the fixed pipeline. It cannot express user-defined nodes and edges. | Add a versioned graph in M3. Reject invalid graphs at publication and verify restart from a completed node. |
| SRC-008 | Low | Diff approval, PR links, and later task transitions have domain or port definitions awaiting downstream callers. | Keep the tested domain contracts for M4 and describe them as planned capabilities. Connect them through the application flow once those features exist. |
| SRC-009 | Low | JWT validation and `ProjectAccess` both look up the current user. An authorized project request can make two user queries. | Share the validated current user within the request scope. Verify one user lookup for a representative project request. |
| SRC-010 | Low · fixed | Earlier CI did not catch formatting errors. | `.github/workflows/ci.yml` now verifies formatting and the current tree passed. |
| SRC-011 | Low | `ProjectAccess.DenyAsync` saves through the shared request unit of work. A future caller that mutates an aggregate before checking permission could also save that mutation. | Isolate the denial audit transaction. Verify a denial saves its audit entry while leaving pending aggregate changes unpersisted. |
| SRC-012 | Low · fixed | Startup fatal messages used a different language from surrounding operational logs. | API and Worker startup fatal log messages now use English. |

## Verdict

The layer boundaries, durable planning flow, and verification suite support the current pilot. Prioritize revoking active realtime subscriptions when permissions change (SEC-010). The source, tests, and smoke run cover the existing Planner pilot. Real Anthropic, Discord, GitHub App, PR delivery, and load behavior remain outside this verification run.
