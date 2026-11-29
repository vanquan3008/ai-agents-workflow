# Audit kiến trúc · Multi-Agent Communication, Governance & Impact

- **Ngày rà soát** · 2026-11-29
- **Nhánh** · `feat/mvp-appsettings` (từ `a8f1923`, kèm thay đổi chưa commit trong working tree)
- **Loại** · Audit tĩnh và phân tích tác động. Không sửa source code. Không chạy migration. Không gọi LLM thật.
- **Tài liệu nền** · [Source code audit M0](SOURCE_CODE_AUDIT.md) · [Architecture review](ARCHITECTURE_REVIEW.md) · [ADR-0001](../adr/0001-agent-harness-runtime.md) · [Repository structure](../REPOSITORY_STRUCTURE.md)

## Trạng thái xử lý (cập nhật 2026-11-29)

| ID | Trạng thái | Thay đổi | Kiểm chứng |
| --- | --- | --- | --- |
| MA-001 | **Đã sửa** | `ProcessTaskJobHandler` cắt lý do theo `AgentTask.MaxStatusReasonLength`. Lỗi từ ngoài đưa vào execution được cắt theo `AgentExecution.MaxErrorLength` (`TextLimits`) | `Dead_letter_with_the_longest_queue_error_still_marks_task_failed` |
| MA-004 | **Đã sửa** | `ApprovalExpirySweeper` (Worker) → `ListOverdueApprovals` + `ExpireApproval` → task `TimedOut` kèm audit `approval.expire`. Dùng index `(status, expires_at)` có sẵn | 3 test Application + `ApprovalExpirySweeperTests` |
| MA-005 | **Đã sửa** | `TaskRunMonitor` và `TaskRunWatch` giới hạn cuộc gọi Planner bằng thời gian active còn lại của task | `Planner_call_that_outlives_the_task_timeout_times_out_the_task` |
| MA-006 | **Đã sửa** | `PlannerAgent.Untrusted` escape `& < >` trong title, description và đường dẫn file. Prompt nêu rõ quy ước này | `Planner_escapes_untrusted_text_so_it_cannot_close_the_data_section` |
| MA-007 | **Đã sửa** | `PostgresTaskEventPublisher` cắt `Message` còn 500 ký tự trước khi NOTIFY | Phân tích tĩnh (chưa có test riêng) |
| MA-008 | **Đã sửa** | `TaskRunWatch` đọc trạng thái task qua `ITaskStatusProbe` (scope riêng) mỗi `AgentLimits:TaskStatusPollSeconds` và ngắt cuộc gọi khi task bị hủy | `Cancelling_a_task_interrupts_the_running_planner_call` |
| MA-010 | **Đã sửa** | Release dead-letter hoãn `Worker:DeadLetterRetryDelaySeconds` (mặc định 300 giây) thay vì claim lại ngay | Test tích hợp `Reconciliation_claim_is_recoverable_after_worker_crash` |
| MA-011 | **Đã sửa** | Dispatcher sau commit dừng êm khi caller bị hủy, không báo lỗi cho use case đã commit | Build và test hồi quy |
| MA-003 | Mở · cổng của Phase Coding | Cần diff thật, mà Coding chưa tồn tại | – |
| MA-009, R-07, R-08 | Mở · chờ duyệt ADR-0001 | Thay đổi schema và runtime lớn | – |
| R-09, R-10 | Mở · cần quyết định nghiệp vụ | Thời gian giữ dữ liệu, gateway GitHub thật | – |

Báo cáo này không lặp lại các phát hiện M0 còn nguyên giá trị. Nó kiểm chứng lại chúng trên code hiện tại và bổ sung các góc nhìn về giao tiếp giữa agent, contract, governance và tải.

## Phạm vi đã và chưa rà soát

| Đã rà soát (đọc code) | Chưa rà soát hoặc chỉ rà một phần |
| --- | --- |
| `AgentRuntime/` (toàn bộ 15 file), `Domain/Tasks`, `Domain/Agents`, `Domain/Executions`, `Domain/Approvals` (một phần) | `Features/Departments` (chỉ kiểm tra có nối vào runtime hay không) |
| `Worker/Jobs` (JobQueueWorker, DeadLetterReconciler), `Infrastructure/Persistence/Jobs`, `EfUnitOfWork`, `DomainEventDispatcher` | `Domain/Policies` chi tiết (đọc qua M0 và chữ ký hàm) |
| Realtime: `PostgresTaskEventPublisher`, `RealtimeChannel`, `TasksHub`, `use-office-realtime.ts`, `taskHub.ts` | Frontend ngoài `features/office` và realtime |
| `Infrastructure/Ai/AnthropicModelClient`, `AiOptions`, `AgentLimitsOptions`, DI registration | Migration SQL, Docker/Compose, CI |
| Danh sách route HTTP, các adapter tích hợp | Benchmark và load test (chưa có số đo) |

Test đã chạy cục bộ trong phiên này: 192 test backend pass lúc audit, và 200 test sau khi sửa, gồm 36 test tích hợp trên PostgreSQL (Testcontainers). Frontend không chạy lại trong phiên này.

---

## A. Executive Summary

**Kết luận chính:** DevAgent hiện là **một pipeline cố định có một agent thật (Planner)**, không phải hệ multi-agent. Nền tảng bên dưới (hàng đợi bền vững, lease, outbox, state machine, budget, policy, approval theo phiên bản plan, audit) **chắc chắn và đã được kiểm thử**. Đây là phần nên giữ.

| | |
| --- | --- |
| **Mức độ hoàn thiện** | Intake qua dashboard → lập kế hoạch → duyệt kế hoạch hoạt động end-to-end. Coding, Testing, Review, Publish bị chặn có chủ ý (`PendingImplementationStep`). |
| **Điểm mạnh** | Ranh giới lớp được test kiến trúc bảo vệ. State machine là nguồn sự thật duy nhất cho trạng thái task. Quyết định quyền và approval do backend đưa ra chứ không phải model. Hàng đợi PostgreSQL có lease, fencing theo attempt và dead-letter. Realtime chỉ là "refresh hint", nên không bị ảnh hưởng bởi trùng hay lệch thứ tự sự kiện. |
| **Điểm yếu** | Không có giao tiếp agent–agent, không registry/capability, không tool loop, không checkpoint. Role là enum cứng (`AgentStep`). Không có intake từ GitHub, Discord, Slack hay incident. Không có giao diện 3D. |
| **Rủi ro lớn nhất** | (1) Luồng đối soát dead-letter có thể **lặp vô hạn** khi lỗi dài (MA-001). (2) Policy được đánh giá trên **đường dẫn do model tự khai** lúc lập kế hoạch. Khi Coding được bật, nếu không kiểm lại trên diff thật thì có thể vượt quyền (MA-003). (3) Approval hết hạn không được quét, nên task treo vô thời hạn (MA-004). |
| **Tác động nếu bổ sung Multi-Agent Communication** | Chủ yếu là **thêm mới** (additive). Hàng đợi, outbox, state machine và approval tái sử dụng được. Cần schema mới cho execution event, artifact và handoff. Không cần broker riêng ở quy mô pilot. |
| **Khuyến nghị** | **Giữ kiến trúc và cải tiến dần (Option B, bắt đầu bằng Option A).** Sửa P0 và P1 trước, sau đó làm đúng ADR-0001. Chưa cần "Communication Engine" riêng. |

## B. AS-IS Architecture

### B.1 Component và dependency (theo project reference thực tế)

```mermaid
flowchart TB
    subgraph Hosts
        API["DevAgent.Api<br/>Minimal API · JWT · SignalR TasksHub"]
        WRK["DevAgent.Worker<br/>JobQueueWorker · DeadLetterReconciler · Heartbeat"]
    end
    subgraph Infrastructure
        EF["EF Core + PostgreSQL<br/>Repositories · Queries · EfUnitOfWork"]
        Q["PostgresJobQueue / LeaseStore / DeadLetterStore"]
        RT["pg_notify publisher + LISTEN listener"]
        AI["AnthropicModelClient / FakeModelClient"]
        INT["Discord notifier · Fake/Unavailable SourceControl"]
    end
    subgraph Application
        F["Features/* (command/query handlers)"]
        AR["AgentRuntime/ (chỉ Worker)<br/>Orchestrator · Steps · PlannerAgent · BudgetGuard"]
        ABS["Abstractions/* (ports)"]
    end
    D["DevAgent.Domain<br/>Aggregates · State machine · Policies · Repo contracts"]

    API --> F
    WRK --> AR
    WRK --> Q
    API --> RT
    F --> ABS
    AR --> ABS
    F --> D
    AR --> D
    EF -. implements .-> ABS
    Q -. implements .-> ABS
    RT -. implements .-> ABS
    AI -. implements .-> ABS
    INT -. implements .-> ABS
```

### B.2 Runtime flow của một task (thực tế hiện nay)

```mermaid
sequenceDiagram
    actor U as Project member
    participant API
    participant DB as PostgreSQL
    participant W as Worker
    participant O as AgentOrchestrator
    participant P as PlannerAgent
    participant M as Model

    U->>API: POST /api/v1/tasks (Idempotency-Key)
    API->>DB: task PENDING + job process-task:{id}:{seq} + audit (1 transaction)
    W->>DB: Lease (advisory lock + SKIP LOCKED, cap MaxConcurrentTasks)
    W->>O: AdvanceAsync(taskId)
    O->>O: Kiểm tra IsActive, timeout, repo active
    O->>O: Chọn IWorkflowStep theo status
    Note over O: StartTaskStep: PENDING→PLANNING, pin commit + workflow snapshot
    W->>O: (job mới) PLANNING
    O->>P: BuildRequest (bug report + file list trong thẻ)
    O->>DB: BudgetGuard.ReserveAsync + AgentExecution RUNNING
    P->>M: CompleteAsync (timeout 600s, SDK retry 2)
    M-->>P: JSON plan
    P-->>O: PlannerOutput / ParseError
    O->>O: ChangePolicyEvaluator(policy, affected_paths do model khai)
    alt cần làm rõ
        O->>DB: NEEDS_CLARIFICATION
    else cần duyệt
        O->>DB: Approval(plan vN) + WAITING_FOR_APPROVAL
    else tự động
        O->>DB: IN_PROGRESS + job mới → PendingImplementationStep → BLOCKED
    end
    DB-->>API: NOTIFY (sau commit)
    API-->>U: SignalR hint → refetch
```

### B.3 Agent interaction flow

**Không có tương tác agent–agent.** Chỉ có một agent gọi model là Planner. Việc "chuyển giao" giữa các bước là chuyển trạng thái task cộng với một job mới. Không có message giữa agent, không có handoff payload, và không có agent nào giao việc cho agent khác. Bằng chứng: [AgentRuntimeModule.cs:23-25](../../backend/src/DevAgent.Application/AgentRuntime/AgentRuntimeModule.cs#L23-L25) chỉ đăng ký 3 step.

### B.4 Quan hệ dữ liệu chính

Như [ARCHITECTURE_REVIEW](ARCHITECTURE_REVIEW.md#domain-relationships). Bổ sung: `ItDepartment` và `ItDepartmentRevision` (cấu hình văn phòng) **không có liên kết** với `AgentExecution` hay runtime. Không file nào trong `AgentRuntime/` hoặc `Worker/` tham chiếu Department.

## C. Current Capability Matrix

| Năng lực | Trạng thái | Bằng chứng |
| --- | --- | --- |
| Intake qua dashboard/API, idempotency | **Confirmed** | `CreateTask`, `IdempotencyKey`, unique index |
| Intake GitHub/GitLab Issue | **Not Implemented** | Không có route webhook. Chỉ có `GitHubOptions.WebhookSecret` |
| Intake Discord | **Not Implemented** (chỉ có outbound notify) | `DiscordChatNotifier` |
| Intake Slack | **Not Implemented** | Không tìm thấy trong source |
| Intake trace/log/incident | **Not Implemented** | Không tìm thấy trong source |
| State machine task | **Confirmed** | [AgentTaskStateMachine.cs](../../backend/src/DevAgent.Domain/Tasks/AgentTaskStateMachine.cs) |
| Planner agent + structured output (JSON tự parse) | **Confirmed** | [PlannerAgent.cs](../../backend/src/DevAgent.Application/AgentRuntime/Planner/PlannerAgent.cs) |
| Coding/Testing/Review/Publish | **Not Implemented** (chặn có chủ ý) | [PendingImplementationStep.cs](../../backend/src/DevAgent.Application/AgentRuntime/Steps/PendingImplementationStep.cs) |
| Agent registry / capability | **Partial (dead model)** | `AgentProfile` chỉ có DbSet, không có caller trong runtime |
| Tool registry / tool execution | **Not Implemented** | `AgentExecution.BeginTool` không có caller production |
| Checkpoint / resume giữa chừng | **Not Implemented** | `SaveCheckpoint` không có caller. Resume theo step |
| Budget (call, token, USD) | **Confirmed** | [BudgetGuard.cs](../../backend/src/DevAgent.Application/AgentRuntime/Budget/BudgetGuard.cs) |
| Policy theo đường dẫn + approval theo phiên bản plan | **Confirmed** (ở thời điểm lập kế hoạch) | `ChangePolicyEvaluator`, `Approval.ForPlan` |
| Approval hết hạn | **Partial** | Chỉ hết hạn lười khi có người quyết định (MA-004) |
| Hủy task | **Partial** | Không ngắt cuộc gọi model đang chạy (SRC-005 vẫn đúng) |
| Retry, dead-letter, reconcile | **Confirmed** (có lỗi MA-001) | `JobQueueWorker`, `DeadLetterReconciler` |
| Realtime + resync khi reconnect | **Confirmed** | `use-office-realtime.ts` refetch sau reconnect |
| Văn phòng 2D phản ánh trạng thái thật | **Confirmed** | Floor đọc snapshot từ API, không có trạng thái giả lập |
| Giao diện 3D | **Not Implemented** | `frontend/package.json` không có three/babylon |
| CorrelationId / CausationId / ConversationId | **Partial** | Có `TaskId`, `ExecutionId`, transition `Sequence` và trace OpenTelemetry. Không có causation hay conversation |

## D. Findings

Phân loại: **Confirmed** = đã xác minh từ code. **Suspected** = có dấu hiệu, cần kiểm chứng bằng test.

### High

**MA-001 · Đối soát dead-letter có thể lặp vô hạn khi `last_error` dài · Confirmed (tĩnh, chưa tái hiện bằng test)**
- **File** · [ProcessTaskJobHandler.cs:35-37](../../backend/src/DevAgent.Application/AgentRuntime/Jobs/ProcessTaskJobHandler.cs#L35-L37) → [AgentOrchestrator.MarkFailedAsync](../../backend/src/DevAgent.Application/AgentRuntime/Orchestration/AgentOrchestrator.cs) → [AgentTask.Fail:258-259](../../backend/src/DevAgent.Domain/Tasks/AgentTask.cs#L258-L259)
- **Luồng** · DeadLetterReconciler → `OnDeadLetterAsync` → `MarkFailedAsync(reason = "Xử lý thất bại…: " + LastError)` → `task.Fail(reason)`
- **Nguyên nhân** · `LastError` có thể dài tới 8000 ký tự (`JobErrorText.MaxLength`). `AgentTask.Fail` gọi `Guard.NotEmpty(reason, 4000)` và **ném** `DomainException` khi vượt (không cắt bớt). `AgentExecution.Fail` cũng giới hạn ở 8000.
- **Tác động** · Reconcile ném lỗi → `ReleaseDeadLetterAsync` nối thêm thông báo lỗi vào `LastError`, khiến chuỗi càng dài → lượt quét sau (15 giây) lại thất bại. Kết quả là task không bao giờ chuyển sang FAILED, execution không bao giờ đóng, và vòng lặp không có trần.
- **Đề xuất** · Cắt `reason` trong handler theo giới hạn của domain (giữ phần đầu là nguyên nhân gốc). Thêm số lần đối soát tối đa hoặc backoff. Thêm test tích hợp với `LastError` 8000 ký tự.

**MA-003 · Policy được áp trên đường dẫn do model tự khai, ở thời điểm lập kế hoạch · Confirmed (rủi ro tương lai)**
- **File** · [PlanningStep.cs:130](../../backend/src/DevAgent.Application/AgentRuntime/Steps/PlanningStep.cs#L130)
- **Nguyên nhân** · `ChangePolicyEvaluator.Evaluate(repository.Policy, output.AffectedPaths)` dùng danh sách `affected_paths` lấy từ output của model. Model có thể khai thiếu, ví dụ do prompt injection trong bug report, để rơi vào nhánh tự duyệt.
- **Tác động hiện tại** · Thấp, vì `PendingImplementationStep` chặn mọi thao tác ghi. **Tác động khi bật Coding** · Cao, vì có thể vượt approval.
- **Đề xuất** · Coi đánh giá lúc lập kế hoạch chỉ là ước lượng. Bắt buộc đánh giá lại policy trên **diff thật** (từ sandbox/git) trước khi publish, và đặt điều này làm tiêu chí chấp nhận cho Phase Coding. Domain đã có sẵn đường diff approval (SRC-008).

### Medium

**MA-004 · Approval hết hạn không được quét, task treo ở WAITING_FOR_APPROVAL · Confirmed**
- [Approval.cs:93-97, 147](../../backend/src/DevAgent.Domain/Approvals/Approval.cs#L93-L97): `Expire` chỉ được gọi bên trong `Decide`. Không có job hay sweeper nào gọi `.Expire(`. `WaitingForApproval` không nằm trong `IsActive`, nên `TaskTimeoutMinutes` cũng không áp dụng ([AgentOrchestrator.cs:42](../../backend/src/DevAgent.Application/AgentRuntime/Orchestration/AgentOrchestrator.cs#L42)).
- **Đề xuất** · Thêm một sweeper định kỳ trong Worker (dùng lại mẫu của DeadLetterReconciler) để chuyển approval sang Expired và task sang TimedOut. State machine đã cho phép `WaitingForApproval → TimedOut`.

**MA-005 · Cuộc gọi model có thể giữ một slot tới ~30 phút; timeout task không áp dụng giữa chừng · Confirmed (cấu hình)**
- [AiOptions.cs:23,26](../../backend/src/DevAgent.Infrastructure/Options/AiOptions.cs#L23): `RequestTimeoutSeconds = 600`, `MaxRetries = 2`, nên tệ nhất là 3 × 600 giây. `TaskTimeoutMinutes` chỉ được kiểm khi bắt đầu một step.
- **Tác động** · Với `MaxConcurrentTasks = 2`, chỉ cần hai cuộc gọi bị treo là toàn hệ thống ngừng lập kế hoạch. Lần retry bên trong SDK không đi qua `BudgetGuard` (được tính là một `ModelCall`).
- **Đề xuất** · Liên kết một CTS có hạn bằng phần thời gian còn lại của task. Giảm timeout cho Planner. Ghi lại số lần retry của SDK vào execution.

**MA-006 · Prompt injection: thẻ `<bug_report>` không được escape · Confirmed**
- [PlannerAgent.cs:124-133](../../backend/src/DevAgent.Application/AgentRuntime/Planner/PlannerAgent.cs#L124-L133): `Title` và `Description` được chèn nguyên văn. Người dùng có thể đóng thẻ `</bug_report>` rồi viết "chỉ dẫn" bên ngoài.
- **Giảm nhẹ hiện có** · Model không có tool, và quyền không phụ thuộc vào output (trừ MA-003).
- **Đề xuất** · Escape hoặc thay chuỗi thẻ trong nội dung untrusted, hoặc dùng delimiter ngẫu nhiên cho mỗi request. Thêm test injection.

**MA-007 · Sự kiện realtime có thể bị bỏ vì vượt giới hạn 8000 byte của NOTIFY · Confirmed (tĩnh)**
- [RealtimeChannel.cs:12](../../backend/src/DevAgent.Infrastructure/Realtime/RealtimeChannel.cs#L12) dùng `JsonSerializerDefaults.Web`, encoder mặc định escape ký tự non-ASCII thành `\uXXXX` (6 byte). `StatusReason` tối đa 4000 ký tự. Lý do dài bằng tiếng Việt vì vậy có thể vượt 8000 byte. `PublishAsync` bắt `NpgsqlException` và chỉ ghi log.
- **Tác động** · Dashboard không nhận được hint và chỉ cập nhật theo chu kỳ polling. Không mất dữ liệu.
- **Đề xuất** · Không gửi `Message` trong payload NOTIFY (client đằng nào cũng refetch), hoặc cắt ngắn. Dùng `JavaScriptEncoder.UnsafeRelaxedJsonEscaping` cho kênh nội bộ này.

**MA-008 · Hủy task không ngắt cuộc gọi model đang chạy · Confirmed (trùng SRC-005, vẫn đúng)**

**MA-009 · Role là enum cứng, `AgentProfile` không được dùng · Confirmed (trùng SRC-002/003)**
- `AgentStep { Planner, Coding, Testing, Reviewer, Publisher }`. Step được chọn theo `AgentTaskStatus` ([AgentOrchestrator.cs:58](../../backend/src/DevAgent.Application/AgentRuntime/Orchestration/AgentOrchestrator.cs#L58)). Thêm một vai trò phải sửa enum, state machine và đăng ký DI.

### Low

**MA-010 · Đối soát dead-letter thất bại liên tục không có backoff hay trần · Confirmed.** Release đặt `leased_until = NULL`, nên job được claim lại ngay ở lượt quét tiếp theo (15 giây). Cần kết hợp với MA-001.

**MA-011 · Lỗi trong handler sau commit làm caller tưởng thất bại · Suspected.** [EfUnitOfWork.cs:47](../../backend/src/DevAgent.Infrastructure/Persistence/EfUnitOfWork.cs#L47) chạy `DispatchAfterCommitAsync` sau commit. Một exception khác `NpgsqlException` (ví dụ bị hủy) sẽ lan ra, làm job bị retry dù dữ liệu đã lưu. Tính idempotent theo status giúp giảm hậu quả. Cần test.

**MA-012 · Cấu hình tồn tại nhưng chưa có runtime tiêu thụ · Informational.** `MaxFixIterations`, `AgentLimits.MaxRetries` chỉ được dùng ở DTO hoặc chưa có caller, vì Coding chưa có.

### Đã sửa trong phiên này (không phải audit)

- Dead-letter claim giờ gắn `leased_by` = mã worker. Complete/Release chỉ có tác dụng với đúng worker đang giữ claim và với job chưa đối soát. Thời gian claim và batch size chuyển vào `Worker` options. Test tích hợp đã bổ sung cho trường hợp worker có claim hết hạn.
- Hai interface realtime sink đã chuyển từ Infrastructure về `Application/Abstractions/Realtime`. Test kiến trúc mới cấm khai báo interface public ở Infrastructure, Api và Worker.

## E. Communication Gap Analysis

### E.1 Operational Communication

| Yêu cầu | Hiện trạng | Đánh giá |
| --- | --- | --- |
| TaskAssigned / Accepted / Started | `TaskStatusChanged` (domain event) và transition có `Sequence` | **Partial**: là sự kiện của task chứ không phải của agent |
| ProgressUpdated | Không có | **Not Implemented** |
| Completed / Failed / Cancelled | Transition cộng với trạng thái execution | **Confirmed** cho task và execution |
| ArtifactCreated | Không có bảng hay sự kiện artifact | **Not Implemented** |
| ToolExecutionRequested / Completed | Có entity `ToolExecution`, nhưng không có caller | **Not Implemented** |
| Typed message, Command/Event | Domain event có kiểu, job có `Type` cộng payload JSON | **Partial** |
| Envelope, CorrelationId, CausationId | `TaskId`, `ExecutionId`, OpenTelemetry trace. Không có causation | **Partial** |
| IdempotencyKey | Intake (`IdempotencyKey`) và job (`DeduplicationKey` theo `Sequence`) | **Confirmed**, thiết kế tốt |
| Versioning / schema validation | Payload job không có version. Plan JSON được validate thủ công | **Partial** |
| Delivery guarantee | Outbox: job ghi cùng transaction. At-least-once kèm dedup | **Confirmed** |
| Ordering | `Sequence` theo task. Realtime chỉ là hint nên không phụ thuộc thứ tự | **Confirmed** |
| Retry, DLQ | Backoff hàm mũ, Retry-After, dead-letter và reconcile | **Confirmed** (MA-001, MA-010) |

**Kết luận:** Hạ tầng đảm bảo giao hàng đã đủ cho giao tiếp in-process và qua DB. **Chưa cần message broker.** Phần thiếu là **vocabulary** (sự kiện ở mức agent và tool) và **bảng execution event** có thứ tự, đúng như ARC-004 đã nêu.

### E.2 Semantic Communication

- Planner trả về `summary`, `steps`, `acceptance_criteria`, `risks`, `affected_paths`. Hệ thống lưu chúng vào `TaskPlan` có phiên bản.
- **Thiếu:** assumptions, confidence/uncertainty, alternatives, evidence references (file/dòng), và validation results. Không có agent nhận để "tiêu thụ" ý nghĩa này. Coding chưa có, nên nguy cơ truyền kết luận chưa kiểm chứng sang agent khác **chưa phát sinh**, nhưng sẽ xuất hiện ngay khi Coding đọc plan.
- **Điểm tốt:** Policy không tin output của model về quyền. Chỉ có ngoại lệ MA-003.
- **Đề xuất:** Khi thêm Coding và Reviewer, định nghĩa result schema theo từng agent (ADR-0001 đã đề xuất trong `AgentVersion`). Bắt buộc có `evidence[]` (path, line, tool result id) cho các kết luận chặn như ReviewRejected. Không lưu chain-of-thought.

### E.3 Meta-Communication

| Yêu cầu | Hiện trạng |
| --- | --- |
| Capabilities / limitations / tool permissions | `AgentProfile.AllowedTools` có, nhưng **không được dùng** |
| Availability / workload | `AgentInstance` cộng heartbeat ở mức worker process, không ở mức agent. `JobQueueWorker.ActiveJobs` |
| Missing context / clarification | **Confirmed**: Planner có `needs_clarification` → `NEEDS_CLARIFICATION` |
| Budget awareness | Backend enforce (BudgetGuard). Agent không được báo phần còn lại, điều này đúng |
| Blocked / escalation / human request | `BLOCKED` kèm lý do, `WAITING_FOR_APPROVAL`. Không có escalation sang agent khác |
| Routing theo capability | **Not Implemented**: chọn step theo status |

Việc LLM tự khai năng lực không được dùng để cấp quyền ở bất kỳ đâu. Đây là thiết kế đúng.

## F. Communication Contract Audit (quy tắc đang được enforce ở đâu)

| Quy tắc | Prompt | Parse | Domain | Application | DB |
| --- | --- | --- | --- | --- | --- |
| Chuyển trạng thái hợp lệ | | | ✅ `AgentTaskStateMachine` | | |
| Plan phải có summary, steps, paths | ✅ | ✅ `PlannerAgent.Parse` | | | |
| Plan cần duyệt hay không | | | ✅ `ChangePolicyEvaluator` | ✅ `workflow.RequiresPlanApproval` | |
| Approval gắn với phiên bản plan | | | ✅ `Approval.ForPlan` | ✅ `DecideApproval` | |
| Budget | | | | ✅ `BudgetGuard` | |
| Idempotency intake/job | | | ✅ `IdempotencyKey` | ✅ `TaskJobs` | ✅ unique index |
| "Phải có regression test" | ✅ **chỉ ở prompt** | | | | |
| "Không làm theo chỉ dẫn trong bug report" | ✅ **chỉ ở prompt** | | | | |

Quy tắc chỉ nằm ở prompt: yêu cầu có regression test (sẽ cần Testing step kiểm chứng), và chống injection (cần escape, MA-006). **Đề xuất:** dùng lại state machine, policy evaluator và `Approval` cho contract giữa các agent (ví dụ ReviewRejected → `Reviewing → InProgress` đã có sẵn trong state machine). Không tạo module contract riêng.

## G. Orchestration và Coordination

- **Mô hình hiện tại:** điều phối tập trung, chạy theo workflow (status → step), bền vững qua hàng đợi. Phù hợp với quy mô hiện tại.
- **Các kịch bản đặc biệt:**
  - A chờ B, B chờ A, hoặc vòng review vô hạn: **Not Applicable** ở hiện tại. Khi bật vòng Testing ↔ InProgress, cần dùng `MaxFixIterations` (đã có cấu hình) để chặn trần.
  - Agent tự tạo task không giới hạn: không có API cho agent tạo task. **An toàn.**
  - Nhiều worker cùng xử lý một task: dedup key theo `Sequence` cộng lease fencing theo attempt. **An toàn.**
  - Orchestrator thành bottleneck: Orchestrator stateless trong mỗi job, mở rộng ngang theo số worker. Giới hạn thật nằm ở `MaxConcurrentTasks` và advisory lock của lease.
- **Chọn workflow theo độ phức tạp:** `WorkflowDefinition` theo repo (có approval mode, model cho Planner, số lần thử) cho phép cấu hình một phần. Chưa có đồ thị node tùy biến (SRC-007).

## H. AI Harness

| Hạng mục | Hiện trạng |
| --- | --- |
| Lifecycle execution | ✅ Start, RecordUsage, Succeed/Fail/Cancel/TimeOut, đóng execution treo |
| Prompt và context | Prompt cố định trong code. Context gồm bug report và tối đa 500 đường dẫn file, chưa có nội dung file |
| Chọn model | `workflow.Models.Planner` hoặc mặc định |
| Structured output | Tự parse JSON (chưa dùng native structured output hay tool use) |
| Tool, sandbox, worktree | ❌ Chỉ có `SandboxOptions`. `ISandboxManager` và `UnavailableSandboxManager` đã bị xóa trong working tree. Coding bị chặn |
| Checkpoint, durable resume | Resume theo step qua job. Không có checkpoint trong step |
| Cancellation | Theo job token. Chưa theo trạng thái task (MA-008) |
| Timeout, retry | SDK timeout/retry cộng job retry cộng `PlannerMaxAttempts` (MA-005) |
| Token, cost | ✅ ghi theo execution, có telemetry |
| Phụ thuộc provider | ✅ qua `IModelClient`. SDK Anthropic chỉ nằm trong `Infrastructure/Ai` (có test kiến trúc) |

Phân vai đúng như yêu cầu: model đề xuất, còn backend quyết định quyền, trạng thái, budget và approval.

## I. Governance và Human Agency

| Hành động | Hiện trạng |
| --- | --- |
| Đọc source | Chỉ lấy danh sách file qua gateway (Fake hoặc Unavailable) |
| Sửa source, tạo branch, chạy lệnh, cài dependency | **Không có đường thực thi.** Bị chặn bởi `PendingImplementationStep` |
| Truy cập DB hoặc API ngoài từ agent | Không có tool |
| Tạo hoặc merge PR, deploy | Không có |
| Duyệt kế hoạch | ✅ theo quyền `ApproveChanges` và phiên bản plan |
| Hủy, retry task | ✅ theo quyền dự án, có audit |
| Pause/resume agent, emergency stop | ❌ Không có. Gần nhất là hủy từng task hoặc dừng Worker |
| Thu hồi quyền realtime | ✅ có revoker và test |

**Thời điểm enforce:** quyền người dùng được kiểm khi hành động (handler đọc DB). Quyền của agent hiện chỉ được kiểm khi lập kế hoạch (MA-003). Delegation giữa các agent chưa tồn tại, nên chưa có rủi ro vượt quyền qua delegation.

## J. Performance & Scalability

Không có số đo. Các nhận định dưới đây là phân tích tĩnh, **không phải benchmark**.

- **Async và cancellation:** I/O đều async và có token. Không thấy `Task.Run` hay fire-and-forget ngoài `ContinueWith` dùng để theo dõi job (có lock). Không thấy `Task.WhenAll` không giới hạn (chỉ có một chỗ, lúc drain).
- **DI lifetime:** `IModelClient` là singleton giữ `AnthropicClient` (đúng). Các singleton realtime không giữ DbContext. Mỗi job dùng một scope riêng, nên DbContext không bị chia sẻ.
- **Nút thắt dự kiến:**
  1. `MaxConcurrentTasks = 2` (mặc định) cộng advisory lock toàn cục khi lease. Thông lượng bị giới hạn có chủ ý.
  2. Thời lượng cuộc gọi model (MA-005).
  3. Polling `PollIntervalSeconds = 2` của mỗi worker: N worker tạo N/2 truy vấn lease mỗi giây.
  4. `pg_notify` fan-out tới mọi API instance. Code đã ghi chú ngưỡng chuyển sang Redis.
- **Số agent 10, 50, 100, 500, 1000:** hệ thống hiện không có khái niệm "agent đang chạy" khác với "job đang chạy". Số agent chạy đồng thời bằng `min(MaxConcurrentTasks, Σ MaxConcurrentJobs)`. Không thể kết luận về tải khi chưa đo.
- **Tác động khi thêm communication:** mỗi tool call hoặc message thêm một bản ghi execution event, nên ghi DB tăng theo số vòng tool. Context LLM phình nếu truyền nguyên lịch sử. Cần tóm tắt và giới hạn. Realtime nên tiếp tục là hint gộp (client đã debounce 1 giây).
- **Benchmark plan đề xuất:** (1) k6 cho intake 50 RPS kèm idempotency trùng. (2) Fake model có độ trễ 5, 30 và 120 giây, đo throughput theo `MaxConcurrentTasks` từ 2 tới 32 và độ trễ lease. (3) 1000 kết nối SignalR, đo độ trễ hint. (4) Tăng dần `jobs` và `task_status_transitions` lên 10⁶ dòng, đo các truy vấn danh sách và timeline.

## K. Database & Persistence Impact

- **Tái sử dụng được:** `jobs` (hàng đợi), `agent_executions` và `tool_executions` (đã có bảng), `task_plans`, `approvals`, `audit_entries`, `task_status_transitions`, `agent_profiles`.
- **Cần thêm khi làm multi-agent (additive, nullable):** `agent_versions`, `execution_events` (append-only, có `sequence`), `artifacts`, và cột `agent_version_id` nullable trong `agent_executions`. Các mục này khớp với lộ trình trong ADR-0001.
- **Chưa cần:** Event Sourcing, database riêng cho mỗi module, broker.
- **Retention:** `audit_entries`, `jobs` (Completed) và `task_status_transitions` tăng không giới hạn, và chưa có job dọn dẹp. Cần chính sách retention trước khi có tool loop.

## L. Frontend & Office

- Văn phòng 2D đọc snapshot từ API, và SignalR chỉ là hint (refetch, debounce 1 giây, refetch toàn bộ sau reconnect). Thiết kế này chống được trùng sự kiện, lệch thứ tự và mất sự kiện.
- **Chưa hiển thị được:** agent nào đang giao tiếp với agent nào, tool đang chạy, decision và evidence. Lý do là backend chưa có các dữ liệu này.
- **3D:** Not Implemented. Nếu làm, nên dùng cùng nguồn dữ liệu, không dùng animation làm nguồn sự thật.

## M. Extensibility & Department Architecture

- `ItDepartment` là cấu hình trình bày (layout, station, template). **Không** điều khiển runtime.
- Phần dùng chung được: hàng đợi, outbox, state machine pattern, budget, policy/approval, audit, realtime, auth.
- Phần đang gắn với Development: `AgentTaskStatus` (Testing, Reviewing, Publishing), `AgentStep`, `CodeRepository` bắt buộc trên task (SRC-014), `ChangePolicyEvaluator` theo đường dẫn file.
- **Kết luận:** mở rộng sang phòng ban khác **cần** tách task khỏi repository, và tách vai trò khỏi enum. Theo YAGNI, **chưa làm** cho tới khi có use case thật của phòng ban thứ hai.

## N. Impact Assessment Matrix

| Component | Current | Proposed change | Impacted | Breaking | Risk | Effort | Priority | Evidence |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| Dead-letter reconcile | Ném lỗi khi reason dài | Cắt reason, trần số lần đối soát | `ProcessTaskJobHandler`, `DeadLetterReconciler` | Không | Thấp | S | **P0** | MA-001 |
| Approval expiry | Hết hạn lười | Sweeper trong Worker | Worker, `Approval`, `AgentTask` | Không | Thấp | S | **P1** | MA-004 |
| Planner injection | Thẻ không escape | Escape hoặc delimiter ngẫu nhiên | `PlannerAgent` | Không | Thấp | S | **P1** | MA-006 |
| Model timeout | 600 giây × 3 | Timeout theo thời gian còn lại của task | `PlanningStep`, `AiOptions` | Không (đổi config) | Thấp | S | **P1** | MA-005 |
| Cooperative cancel | Theo job token | Theo dõi trạng thái task | Worker, Orchestrator | Không | Trung bình | M | **P1** | MA-008 |
| NOTIFY payload | Có thể > 8 KB | Bỏ hoặc cắt `Message` | `RealtimeChannel`, các handler | Không (frontend không đọc `message` của sự kiện realtime) | Thấp | S | P2 | MA-007 |
| Policy trên diff thật | Theo plan | Đánh giá lại trước publish | Coding/Publish step (mới) | Không | Trung bình | M | **P0 của Phase Coding** | MA-003 |
| Agent versions | Enum cộng prompt cứng | ADR-0001 | Domain/Agents, AgentRuntime, schema additive | Không | Trung bình | L | P2 | MA-009 |
| Execution events | Không có | Bảng append-only cộng SignalR hint | Domain/Executions, Realtime, frontend | Không | Trung bình | M | P2 | ARC-004 |
| Retention | Không có | Job dọn `jobs` Completed và audit cũ | Worker, Infrastructure | Không | Thấp | S | P3 | §K |

## O. Architecture Options

| Tiêu chí | **A · Minimal** | **B · Incremental (ADR-0001)** | **C · Restructure** |
| --- | --- | --- | --- |
| Nội dung | Sửa MA-001 tới MA-008, giữ pipeline | A, rồi thêm agent version, execution event, tool registry, giữ state machine | Thay bằng workflow engine hoặc framework agent mới |
| Khả thi | Cao | Cao | Trung bình |
| Tương thích ngược | Hoàn toàn | Additive | Thấp |
| Rủi ro regression | Thấp | Trung bình (có test baseline) | Cao |
| Công sức | Vài ngày | Vài tuần, theo milestone | Vài tháng |
| Đáp ứng multi-agent | Không | Có, từng bước | Có |

**Khuyến nghị: A ngay, rồi B.** C không có lý do, vì code hiện tại **không có vấn đề nền tảng** cần đập bỏ.

## P. Testing & Regression Strategy

Baseline đang có: 192 test backend (state machine, policy, budget, orchestrator, lease/dead-letter, realtime revoke, auth) và 59 test Vitest (theo audit 28/11).

**Test cần thêm trước khi đổi kiến trúc:**
1. Dead-letter với `LastError` 8000 ký tự (MA-001, hiện sẽ fail).
2. Approval quá TTL → task TimedOut (MA-004).
3. Bug report chứa `</bug_report>` (MA-006).
4. Model bị treo lâu hơn thời gian còn lại của task (MA-005, dùng FakeModelClient có độ trễ).
5. Hủy task khi cuộc gọi model đang chạy (MA-008).
6. Payload NOTIFY dài (MA-007).
7. Khi có Coding: diff thật chạm vùng nhạy cảm dù plan khai không chạm (MA-003).

## Q. Architecture Scorecard

Thang 0–10 theo tiêu chí trong yêu cầu. Điểm là đánh giá tĩnh, **không** phải bằng chứng production-ready.

| Hạng mục | Trọng số | Điểm | Lý do chính |
| --- | ---: | ---: | --- |
| Architecture & Modularity | 10% | 7 | Ranh giới được test kiến trúc. CQRS nhất quán. Module Repositories đặt tên lẫn với khái niệm repository của DDD |
| Agent Harness | 10% | 3 | Lifecycle, budget và một agent hoạt động. Không có tool, checkpoint hay registry |
| Operational Communication | 7% | 5 | Outbox, dedup, ordering và DLQ tốt. Thiếu vocabulary ở mức agent và tool |
| Semantic Communication | 5% | 3 | Plan có cấu trúc. Thiếu evidence, assumption và confidence |
| Meta-Communication | 5% | 3 | Có clarification và blocked reason. Không có capability hay routing |
| Agent Orchestration | 10% | 4 | Tập trung và bền vững, nhưng cố định theo status |
| Reliability & Recovery | 10% | 7 | Lease fencing và reconcile tốt. Bị trừ do MA-001, MA-004 và MA-010 |
| Governance & Human Control | 10% | 6 | Approval theo phiên bản, audit, quyền tại thời điểm hành động. Thiếu pause/emergency stop. Có rủi ro MA-003 |
| Security | 8% | 6 | Mã hóa secret, JWT rotation, revoke realtime. Có MA-006 |
| Performance & Scalability | 10% | Unknown | Chưa đo |
| Observability | 5% | 6 | Serilog, OpenTelemetry, execution record. Thiếu execution event |
| Testing & Maintainability | 5% | 7 | 192 test, có integration với PostgreSQL thật |
| Department Extensibility | 5% | 3 | Office chỉ là cấu hình trình bày. Task gắn chặt với repository |

Điểm tổng có trọng số (bỏ qua mục Unknown, chuẩn hóa trên 90%): **≈ 5.1 / 10** (463 / 90).

## R. Roadmap ưu tiên

| ID | Ưu tiên | Mục tiêu | Phụ thuộc | Effort | Tiêu chí chấp nhận | Rollback |
| --- | --- | --- | --- | --- | --- | --- |
| R-01 | P0 | Sửa MA-001 và MA-010 (cắt reason, trần hoặc backoff cho đối soát) | – | S | Test với `LastError` 8000 ký tự pass. Task chuyển FAILED | Revert commit |
| R-02 | P1 | Sweeper hết hạn approval (MA-004) | – | S | Approval quá TTL → Expired và task TimedOut, có audit | Tắt hosted service |
| R-03 | P1 | Escape input của Planner (MA-006) | – | S | Test injection pass. Snapshot prompt không đổi với input sạch | Revert |
| R-04 | P1 | Timeout theo thời gian còn lại của task và cooperative cancel (MA-005, MA-008) | – | M | Hủy task ngắt Fake model bị treo trong 5 giây. Execution đóng | Cờ cấu hình |
| R-05 | P0 (gate Phase Coding) | Policy trên diff thật (MA-003) | Sandbox/Coding | M | Diff chạm vùng nhạy cảm → WaitingForApproval dù plan không khai | – |
| R-06 | P2 | NOTIFY gọn (MA-007) | – | S | Payload < 1 KB với mọi reason | Revert |
| R-07 | P2 | AgentVersion và gắn execution với version (ADR-0001 bước 1–3) | ADR được duyệt | L | Planner chạy qua đường mới, tương đương test hiện có | Cờ chọn đường cũ |
| R-08 | P2 | Bảng `execution_events` và hiển thị trên timeline | R-07 | M | Reconnect replay đúng thứ tự | Additive, bỏ đọc |
| R-09 | P3 | Retention cho jobs, audit và transitions | – | S | Job dọn chạy theo cấu hình, không khóa bảng | Tắt job |
| R-10 | P4 | Intake GitHub Issue (webhook có chữ ký) | Gateway thật | M | Event trùng không tạo task trùng | Tắt route |

## S. Final Recommendation

1. **Có phù hợp với Multi-Agent Communication Protocol không?** Nền móng (giao hàng, idempotency, state, approval) phù hợp. Lớp giao tiếp agent–agent **chưa tồn tại**.
2. **Tái sử dụng được gì?** Hàng đợi PostgreSQL cùng lease và DLQ, outbox, `AgentTaskStateMachine`, `BudgetGuard`, `ChangePolicyEvaluator`, `Approval`, audit, realtime hint, `AgentExecution` và `ToolExecution`.
3. **Thực sự thiếu gì?** Agent version và registry, tool registry, sandbox, execution event, artifact, evidence schema, routing theo capability, sweeper cho approval.
4. **Ảnh hưởng flow nào?** Planning (thêm version và event), dead-letter (sửa lỗi), approval (sweeper), realtime (payload).
5. **Có breaking change không?** Không, nếu theo hướng additive. API hiện tại giữ nguyên.
6. **Có đổi schema không?** Có, nhưng chỉ thêm bảng và cột nullable. Không đổi phá vỡ.
7. **Có ảnh hưởng hiệu năng và chi phí LLM không?** Có khi thêm agent: mỗi agent là thêm lượt gọi và token. Kiểm soát bằng BudgetGuard hiện có, và chọn workflow theo độ phức tạp.
8. **Có cần refactor Agent Runtime không?** Cần mở rộng (step thành agent version) theo ADR-0001. Không cần viết lại.
9. **Có cần Communication Engine riêng không?** **Không** ở quy mô hiện tại. Dùng job queue, domain event và execution event.
10. **Có mở rộng sang phòng ban khác được không?** Được, nhưng phải tách task khỏi repository và tách role khỏi enum. Chưa nên làm trước khi có nhu cầu.
11. **Có nên giữ kiến trúc và cải tiến dần không?** **Có.**
12. **Ba việc quan trọng nhất tiếp theo:** (1) R-01: sửa vòng lặp dead-letter. (2) R-02 cộng R-04: approval TTL, timeout và cancel thật sự. (3) R-05: đặt "policy trên diff thật" làm cổng bắt buộc trước khi bật Coding.

*Báo cáo chỉ đề xuất. Chờ người quản lý phê duyệt trước khi triển khai bất kỳ mục nào.*
