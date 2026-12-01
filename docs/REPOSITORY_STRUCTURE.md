# Cấu trúc repository DevAgent

DevAgent gồm dashboard React, API ASP.NET Core và Worker .NET. Dashboard gọi API qua REST và nhận sự kiện qua SignalR. API và Worker chạy thành hai tiến trình riêng, cùng dùng PostgreSQL để lưu trạng thái và trao đổi công việc qua hàng đợi.

## Cây thư mục tổng quan

```text
DevAgent/
├── .github/workflows/         # GitHub Actions CI
├── backend/
│   ├── src/                   # Năm project .NET của ứng dụng
│   │   ├── DevAgent.Domain/
│   │   ├── DevAgent.Application/
│   │   ├── DevAgent.Infrastructure/
│   │   ├── DevAgent.Api/
│   │   └── DevAgent.Worker/
│   └── tests/                 # Sáu project kiểm thử backend
├── frontend/
│   ├── src/                   # Dashboard React và TypeScript
│   ├── public/                # Tệp tĩnh, gồm config.js mặc định
│   └── docker/                # Script tạo cấu hình dashboard khi container khởi động
├── docs/
│   ├── adr/                   # Quyết định và đề xuất kiến trúc
│   └── audit/                 # Báo cáo rà soát theo từng thời điểm
└── secrets/                   # Hướng dẫn cấu hình bí mật cục bộ
```

Ở thư mục gốc, `README.md` hướng dẫn chạy dự án, `AGENTS.md` ghi quy ước đóng góp, `.env.example` liệt kê biến cấu hình mẫu và `docker-compose.yml` ghép PostgreSQL, API, Worker, dashboard cùng dịch vụ telemetry tùy chọn. `docker-compose.github-app.yml` là cấu hình bổ sung để gắn private key cho GitHub App. Các thư mục sinh ra khi cài, build và kiểm thử như `bin/`, `obj/`, `node_modules/` và `dist/` được Git bỏ qua. [Hướng dẫn chạy](../README.md) · [Quy ước đóng góp](../AGENTS.md) · [Cấu hình bí mật](../secrets/README.md)

## Backend

`backend/DevAgent.slnx` tập hợp các project nguồn và kiểm thử. `global.json` chọn SDK .NET, `Directory.Build.props` chứa thiết lập build dùng chung và `Directory.Packages.props` quản lý phiên bản NuGet tập trung. [Solution](../backend/DevAgent.slnx) · [Thiết lập build](../backend/Directory.Build.props) · [Phiên bản NuGet](../backend/Directory.Packages.props)

### Phân lớp và điểm khởi động

| Project | Trách nhiệm và các thư mục cần biết |
| --- | --- |
| [DevAgent.Domain](../backend/src/DevAgent.Domain/) | Mô hình và quy tắc nghiệp vụ. Cấu trúc theo mô-đun, mỗi aggregate đặt hợp đồng lưu trữ trong `Repositories/` của mô-đun mình. |
| [DevAgent.Application](../backend/src/DevAgent.Application/) | `Features/` chứa use case, DTO và đăng ký DI theo mô-đun. `Authorization/` kiểm tra quyền theo project. `Abstractions/` khai báo hợp đồng với hệ thống bên ngoài. `AgentRuntime/` điều phối task trong Worker. `Common/` và `Options/` chứa kiểu kết quả, telemetry và cấu hình dùng chung ở tầng ứng dụng. |
| [DevAgent.Infrastructure](../backend/src/DevAgent.Infrastructure/) | `Persistence/` triển khai lưu trữ và hàng đợi PostgreSQL. `Ai/` chứa client Anthropic, client giả lập và bảng giá model. `Integrations/` chứa adapter GitHub, Discord và sandbox. `Events/` phân phối domain event, `Realtime/` trao đổi sự kiện qua PostgreSQL, `Security/` triển khai băm mật khẩu và mã hóa bí mật. `Observability/` và `Options/` thiết lập logging, telemetry và kiểm tra cấu hình. |
| [DevAgent.Api](../backend/src/DevAgent.Api/) | `Program.cs` đăng ký dịch vụ và host HTTP. `Endpoints/` ánh xạ route REST tới use case, `Auth/` phụ trách JWT và danh tính theo request, `Realtime/` quản lý SignalR và quyền kết nối, `Common/` xử lý lỗi, kết quả HTTP và rate limit. `DesignTimeDbContextFactory.cs` cung cấp DbContext cho công cụ EF. |
| [DevAgent.Worker](../backend/src/DevAgent.Worker/) | `Program.cs` đăng ký các handler chạy nền. `Jobs/` lấy job từ queue, quản lý lease, retry và đối soát job đã hết lượt thử. `Hosting/` chứa heartbeat, định danh Worker và tùy chọn chạy. |

Các tham chiếu project đi từ `API` và `Worker` tới `Infrastructure`, rồi tới `Application` và `Domain`. API gọi handler từ `Application/Features/`. Worker đăng ký thêm `AgentRuntime/`. Domain độc lập với EF Core, ASP.NET Core và SDK của nhà cung cấp. [Kiểm thử ranh giới các lớp](../backend/tests/DevAgent.ArchitectureTests/LayerDependencyTests.cs)

Trong `DevAgent.Application/Abstractions/`, các hợp đồng được nhóm theo `Ai/` (model), `Events/` (domain event), `Integrations/` (hệ thống bên ngoài), `Messaging/` (job), `Persistence/` (unit of work), `Realtime/` (sự kiện và thu hồi quyền truy cập) và `Security/` (danh tính, token, băm và mã hóa). [Hợp đồng ứng dụng](../backend/src/DevAgent.Application/Abstractions/)

`DevAgent.Api` và `DevAgent.Worker` có `appsettings.json`, tệp ghi đè theo môi trường và `Properties/launchSettings.json` riêng. Các host nhận bí mật qua biến môi trường hoặc kho bí mật. [Cấu hình môi trường](../README.md#configuration-and-secrets)

### Các mô-đun nghiệp vụ

Các tên trong hai cột tương ứng với thư mục dưới `DevAgent.Domain/` và `DevAgent.Application/Features/`.

| Domain | Application | Trách nhiệm |
| --- | --- | --- |
| `Projects/`, `Repositories/`, `Policies/` | `Projects/` | Project, thành viên và quyền, đăng ký repository mã nguồn và mô hình chính sách thay đổi theo đường dẫn. |
| `Tasks/` | `Tasks/` | Trạng thái và lịch sử task, tạo task, xem timeline, làm rõ yêu cầu, hủy và thử lại. |
| `Approvals/` | `Approvals/` | Yêu cầu và quyết định phê duyệt gắn với phiên bản kế hoạch hoặc diff. |
| `Agents/`, `Executions/` | `Executions/` | Domain mô hình hóa cấu hình và định danh agent, lần chạy, công cụ và mức sử dụng. `Features/Executions/` cung cấp dữ liệu đọc về các lần chạy. |
| `Workflows/` | `Workflows/` | Cấu hình workflow theo repository, quy tắc phê duyệt, model, thông báo và lịch sử phiên bản. |
| `Departments/` | `Departments/` | Phòng kỹ thuật theo project, bản nháp và phiên bản đã công bố. Domain nhóm bố cục, quy tắc và mẫu phòng trong `Layout/`, `Rules/` và `Templates/`. |
| `Users/` | `Auth/`, `Admin/` | Tài khoản, token làm mới, phiên đăng nhập, đổi mật khẩu và quản trị người dùng. |
| `Auditing/` | Các use case ghi audit | Kiểu dữ liệu và hợp đồng lưu nhật ký sự kiện nghiệp vụ. |
| `Common/` | | Kiểu nền dùng chung cho aggregate, entity, ID và domain event. |

`Features/Notifications/` tạo job thông báo từ sự kiện task và xử lý gửi thông báo trong Worker. Bên trong `Features/Departments/`, `Commands/` xử lý thao tác ghi, `Queries/` xử lý đọc, `Contracts/` chứa DTO và hợp đồng truy vấn, `Shared/` chứa logic truy cập, ánh xạ và ghi nhận thay đổi. [Use case Departments](../backend/src/DevAgent.Application/Features/Departments/) · [Thiết kế Departments](adr/0002-it-departments-module.md)

### Runtime và truy cập dữ liệu

| Thư mục dưới `backend/src/` | Nội dung |
| --- | --- |
| `DevAgent.Application/AgentRuntime/Jobs/` | `ProcessTaskJobHandler` nhận job task và gọi bộ điều phối. |
| `DevAgent.Application/AgentRuntime/Orchestration/` | `AgentOrchestrator` chọn bước xử lý theo trạng thái task. |
| `DevAgent.Application/AgentRuntime/Steps/` | Các bước bắt đầu task, lập kế hoạch và xử lý điểm dừng của phần triển khai mã. |
| `DevAgent.Application/AgentRuntime/` | `Planner/` tạo kế hoạch qua hợp đồng `IModelClient`. `Budget/` kiểm tra ngân sách trước khi gọi model. |
| `DevAgent.Infrastructure/Persistence/` | `DevAgentDbContext`, unit of work và khởi tạo cơ sở dữ liệu. `Configurations/` chứa ánh xạ EF Core. `Converters/` chuyển đổi ID và dữ liệu JSON. |
| `DevAgent.Infrastructure/Persistence/Repositories/` | Triển khai hợp đồng lưu aggregate. |
| `DevAgent.Infrastructure/Persistence/Queries/` | Truy vấn đọc dùng `AsNoTracking` và cache phiên bản đã công bố của Departments. |
| `DevAgent.Infrastructure/Persistence/Jobs/` | Lưu và điều phối hàng đợi PostgreSQL. |
| `DevAgent.Infrastructure/Persistence/Migrations/` | Migration EF Core và snapshot schema hiện tại. |

`DevAgent.Domain/Repositories/` là mô-đun quản lý repository mã nguồn, chứa `CodeRepository`. Thư mục con `DevAgent.Domain/Repositories/Repositories/` chứa hợp đồng lưu aggregate đó. Phần triển khai EF nằm ở `DevAgent.Infrastructure/Persistence/Repositories/`. [Mô-đun repository mã nguồn](../backend/src/DevAgent.Domain/Repositories/) · [Triển khai lưu trữ](../backend/src/DevAgent.Infrastructure/Persistence/Repositories/)

### Luồng tạo và xử lý task

1. `frontend/src/features/tasks/api.ts` gửi `POST /api/v1/tasks`. `TasksEndpoints.cs` gọi use case `CreateTask`.
2. `CreateTask` kiểm tra quyền và khóa idempotency, tạo task rồi lưu task cùng job xử lý qua unit of work.
3. Worker nhận job từ PostgreSQL. `AgentRuntime` chụp cấu hình workflow và commit gốc, sau đó lập kế hoạch, kiểm tra ngân sách và áp dụng chính sách phê duyệt. `PendingImplementationStep` chặn task khi nó tới phần triển khai mã đang chờ hiện thực.
4. Sự kiện đổi trạng thái được chuyển qua PostgreSQL `LISTEN/NOTIFY` rồi qua SignalR. Dashboard làm mới các truy vấn liên quan bằng TanStack Query. [Điểm vào HTTP](../backend/src/DevAgent.Api/Endpoints/TasksEndpoints.cs) · [Use case tạo task](../backend/src/DevAgent.Application/Features/Tasks/CreateTask.cs) · [Các bước runtime](../backend/src/DevAgent.Application/AgentRuntime/Steps/) · [Cập nhật realtime](../frontend/src/features/tasks/realtime.ts)

## Frontend

`index.html` nạp `config.js` và `src/main.tsx`. `main.tsx` kiểm tra cấu hình trước khi mount React. `app/App.tsx` cung cấp theme, phiên đăng nhập, TanStack Query và router. [Điểm vào React](../frontend/src/main.tsx) · [Cấu hình router](../frontend/src/app/router.tsx)

| Thư mục dưới `frontend/src/` | Trách nhiệm |
| --- | --- |
| `app/` | Router, guard đăng nhập và quản trị, trang 404 và các provider cấp ứng dụng. |
| `components/layout/` | Khung trang, sidebar, topbar, menu người dùng, breadcrumb và điều hướng. |
| `components/ui/` | Component nền của shadcn/ui như button, dialog, table và select. |
| `features/` | Trang, component nội bộ và mã lấy dữ liệu theo tính năng. `api.ts` thường giữ lời gọi API, query key và hook TanStack Query. |
| `shared/api/`, `shared/realtime/`, `shared/config/` | HTTP client và kiểu API dùng chung, kết nối SignalR và kiểm tra cấu hình dashboard. |
| `shared/ui/`, `shared/lib/` | Component dùng chung của dashboard như phân trang, trạng thái tải, tiêu đề trang và badge. `lib/` trong `shared/` chứa hàm định dạng, nhãn và hook media query. |
| `hooks/`, `lib/` | Vị trí theo cấu hình shadcn/ui. Hiện có `use-mobile.ts` cho sidebar và `utils.ts` xuất `cn` để ghép class. |
| `test/` | Thiết lập Vitest dùng chung. Các tệp `*.test.ts` và `*.test.tsx` nằm cạnh phần mã được kiểm thử. |

### Các tính năng trong `frontend/src/features/`

| Thư mục | Màn hình hoặc chức năng |
| --- | --- |
| `auth/` | Đăng nhập, đổi mật khẩu và quản lý phiên. Client phiên nằm trong `session.ts`. |
| `dashboard/` | Tổng quan tại `/`, dùng lại truy vấn task và approval. |
| `projects/` | Danh sách và chi tiết project, thành viên và đăng ký repository. |
| `tasks/` | Danh sách, bộ lọc, chi tiết, timeline và thao tác trên task. |
| `approvals/` | Hàng chờ phê duyệt và màn hình ra quyết định. |
| `executions/` | Chi tiết lần chạy agent và các lần gọi công cụ. |
| `workflows/` | Cấu hình workflow theo repository và lịch sử phiên bản. |
| `office/` | Giao diện cho backend `Departments`, nằm dưới route `/projects/:projectId/office`. `components/directory/`, `floor/`, `editor/` và `task/` phụ trách danh mục phòng, sơ đồ, trình chỉnh sửa và dữ liệu task. `model/` chuyển trạng thái task thành trạng thái hiển thị, còn `hooks/` quản lý lựa chọn, bản nháp và realtime. |
| `admin/` | Quản trị người dùng tại `/admin/users`. |

Cấu hình office quyết định cách nhóm và hiển thị task theo phòng. Workflow của repository và `AgentRuntime` quyết định cách các bước xử lý task chạy. [Giao diện office](../frontend/src/features/office/) · [Use case workflow](../backend/src/DevAgent.Application/Features/Workflows/)

### Cấu hình TypeScript, build và triển khai

| Tệp hoặc thư mục dưới `frontend/` | Vai trò |
| --- | --- |
| [`tsconfig.json`](../frontend/tsconfig.json) | Điểm vào của `tsc -b`, tham chiếu cấu hình app và Node. Khai báo alias `@/*` ở cấp project. |
| [`tsconfig.app.json`](../frontend/tsconfig.app.json) | Kiểm tra kiểu cho `src/` với JSX, DOM, `strict` và `noUncheckedIndexedAccess`. Cấu hình này tự khai báo `@/*` trỏ tới `src/` và dùng `noEmit`. |
| [`tsconfig.node.json`](../frontend/tsconfig.node.json) | Kiểm tra kiểu cho `vite.config.ts` với kiểu Node và chế độ module `nodenext`. |
| [`vite.config.ts`](../frontend/vite.config.ts) | Build frontend, phân giải `@` lúc chạy Vite, proxy `/api`, `/hubs` và `/health` khi phát triển, đồng thời cấu hình Vitest. |
| [`components.json`](../frontend/components.json) | Ánh xạ alias và vị trí sinh component của shadcn/ui. |
| [`package.json`](../frontend/package.json), `package-lock.json` | Khai báo script, dependency và phiên bản đã khóa để cài đặt. |
| [`public/`](../frontend/public/), [`docker/`](../frontend/docker/), [`nginx.conf`](../frontend/nginx.conf) | `public/config.js` cung cấp cấu hình mặc định. Khi container khởi động, script trong `docker/` tạo cấu hình từ `DEVAGENT_*` để Nginx phục vụ tại `/config.js`. Nginx phục vụ dashboard đã build và proxy REST, SignalR. |

`references` trong `tsconfig.json` liên kết các project cho `tsc -b`. Kế thừa `compilerOptions` giữa các tệp dùng `extends`. Khi sửa alias `@`, đối chiếu cấu hình TypeScript, Vite và shadcn/ui để import được phân giải nhất quán. Dashboard ưu tiên cấu hình runtime khi có giá trị, đồng thời dùng `VITE_*` cho các giá trị được hỗ trợ ở thời điểm build. Mọi giá trị gửi tới trình duyệt đều là cấu hình công khai. [Cách đọc cấu hình dashboard](../frontend/src/shared/config/env.ts)

## Kiểm thử, CI và tài liệu

| Vị trí | Nội dung |
| --- | --- |
| `backend/tests/DevAgent.Domain.Tests/` | Quy tắc nghiệp vụ và chuyển trạng thái của aggregate. |
| `backend/tests/DevAgent.Application.Tests/` | Use case, workflow, budget và điều phối. `Fakes/` có fixture và kho dữ liệu trong bộ nhớ. |
| `backend/tests/DevAgent.Infrastructure.Tests/` | Thành phần hạ tầng như chuyển đổi JSON của workflow và gửi thông báo Discord. |
| `backend/tests/DevAgent.Worker.Tests/` | Xử lý job và đối soát job hết lượt thử. |
| `backend/tests/DevAgent.Api.IntegrationTests/` | API, đăng nhập, phân quyền, realtime và lưu trữ với PostgreSQL qua Testcontainers. Cần Docker để chạy các bài tích hợp với DB. |
| `backend/tests/DevAgent.ArchitectureTests/` | Chiều phụ thuộc giữa các lớp, vị trí SDK AI và hợp đồng repository. |
| `.github/workflows/` | CI kiểm tra build, format, test, migration và build image Docker. |
| `docs/adr/`, `docs/audit/` | ADR ghi quyết định hoặc đề xuất kiến trúc. Audit ghi hiện trạng và phát hiện tại thời điểm rà soát. |
| `docs/MVP-CHECKLIST.md`, `docs/IMPLEMENTATION_ROADMAP.md`, `docs/ENGINEERING_OFFICE_PLAN.md` | Tiêu chí nghiệm thu MVP, lộ trình Agent Harness và kế hoạch mở rộng phòng kỹ thuật. |

## Tìm nơi sửa theo công việc

| Công việc | Điểm bắt đầu |
| --- | --- |
| Thêm hoặc sửa một thao tác trên task | Bắt đầu ở `DevAgent.Application/Features/Tasks/`. Đặt quy tắc chuyển trạng thái ở `DevAgent.Domain/Tasks/` và ánh xạ HTTP trong `DevAgent.Api/Endpoints/TasksEndpoints.cs` khi có thay đổi API. |
| Sửa dữ liệu hiển thị trên dashboard | Bắt đầu ở `frontend/src/features/<tính-năng>/`. Dùng query hiện có trong `api.ts` của tính năng và HTTP client trong `shared/api/`. |
| Sửa cách lập kế hoạch hoặc tính ngân sách | Xem `DevAgent.Application/AgentRuntime/`. Phần gọi SDK và bảng giá nằm trong `DevAgent.Infrastructure/Ai/`. |
| Sửa sơ đồ phòng hoặc màn hình cấu hình office | Xem `frontend/src/features/office/`. Quy tắc lưu bản nháp và công bố nằm trong `DevAgent.Domain/Departments/` và `DevAgent.Application/Features/Departments/`. |
| Sửa cấu hình chạy | Xem `appsettings*.json` trong host .NET tương ứng, `frontend/src/shared/config/env.ts` cho dashboard, và `docker-compose.yml` cho các biến được truyền vào container. |
