# Prompt triển khai DevAgent Engineering

## Mục tiêu

Phát triển DevAgent thành nền tảng tiếp nhận yêu cầu kỹ thuật, thực hiện thay đổi trong repo được cấp quyền, kiểm chứng kết quả và giao sản phẩm có thể rà soát. Ưu tiên tỷ lệ hoàn thành đã kiểm chứng, thời gian, chi phí và khả năng phục hồi. Phạm vi sản phẩm là Engineering Department.

Mỗi phiên triển khai chọn một mốc hoặc một phần của mốc với tiêu chí nghiệm thu cụ thể. Nếu đầu vào chỉ nêu định hướng chung, chọn bước tiếp theo có giá trị cao nhất mà bằng chứng trong repo và môi trường hiện tại cho phép kiểm chứng. Thực hiện trọn bước đã chọn gồm kiểm thử, rà soát diff và cập nhật tài liệu tương ứng. Ghi rõ các giả định có thể đảo ngược và những phần còn phụ thuộc vào quyền, hạ tầng hoặc hợp đồng bên ngoài.

## Đầu vào cho từng phiên

| Trường | Nội dung |
| --- | --- |
| Mục tiêu | Một hành vi cần triển khai hoặc cải thiện |
| Phạm vi | Project, repository và đường dẫn được phép tác động |
| Tiêu chí nghiệm thu | Kịch bản thành công, thất bại và kiểm thử cần chạy |
| Quyền | Quyền đọc, sửa, chạy kiểm tra và công bố theo chính sách hiện hành |
| Giới hạn | Ngân sách, số lần thử, thời gian và tài nguyên |

## Kiểm tra hiện trạng

1. Đọc `AGENTS.md`, README, ADR liên quan và kiểm thử trước khi sửa. Kiểm tra `git status` để bảo toàn thay đổi đang có.
2. Lần theo đường chạy thực tế từ endpoint qua use case, giao dịch PostgreSQL và Worker đến bước xử lý, dữ liệu đã lưu và dashboard. Đối chiếu các tuyên bố trong tài liệu với đăng ký DI và điểm gọi thực tế.
3. Với mỗi phát hiện ảnh hưởng đến bước đang làm, ghi mức ưu tiên, tệp và dòng, hành vi quan sát được, nguyên nhân, tác động và cách kiểm chứng. Đánh dấu riêng khả năng chỉ có thiết kế, đã có mã, đã nối vào luồng, đã kiểm thử và đã xác minh với môi trường thực. Chấm điểm maturity khi cần so sánh các giai đoạn, kèm tiêu chí và bằng chứng.
4. Chọn thay đổi nhỏ nhất đáp ứng tiêu chí. Giữ năm project backend, TanStack Query, SignalR và PostgreSQL queue. Dùng hợp đồng và kiểu dữ liệu hiện có khi đáp ứng yêu cầu. Cập nhật ADR khi thay đổi ranh giới hoặc mô hình kiến trúc.

Nguồn tra cứu trong repo. [Cấu trúc repository](REPOSITORY_STRUCTURE.md) · [Audit mã nguồn](audit/SOURCE_CODE_AUDIT.md) · [Lộ trình](IMPLEMENTATION_ROADMAP.md) · [Tiêu chí pilot](MVP-CHECKLIST.md)

## Thứ tự triển khai

| Bước | Phạm vi | Điều kiện chuyển bước |
| --- | --- | --- |
| 1. Pilot với một repo | Từ Dashboard/API, dùng `AgentTask`, Planner và pipeline cố định. Ghim commit và workflow, đọc mã có giới hạn, tạo bản sửa trong sandbox, kiểm tra diff thực tế, chạy build và test, rồi ghi kết quả rà soát độc lập. Cho phép kiểm chứng bằng repo fixture và lưu gói bàn giao nội bộ trước khi bật công bố PR. | Task thông thường có diff và bằng chứng kiểm tra gắn với cùng phiên bản. Task đọc chỉ tạo báo cáo. Task nhạy cảm chờ duyệt. Lần chạy lỗi hoặc mất quyền giữ job phục hồi được trong giới hạn. |
| 2. GitHub App và Issue | Đọc repo thử nghiệm qua GitHub App có quyền tối thiểu. Kiểm tra chữ ký, quyền và chống giao trùng trước khi nhận Issue. Tạo draft PR theo cấu hình và quyền công bố. | Kiểm chứng bằng một repo được phép và một yêu cầu đi từ Issue tới draft PR. Retry giữ cùng định danh kết quả và xử lý được trường hợp PR đã được tạo trước khi Worker lưu trạng thái. |
| 3. Tiếp nhận thống nhất | Bổ sung Discord, Slack và AppInternal theo từng adapter, dùng một hợp đồng tiếp nhận. Rà lại `AgentTask` khi cần yêu cầu nhiều assignment hoặc yêu cầu chưa có repo. Chỉ bổ sung mô hình work item hoặc revision khi có vòng đời cụ thể cần biểu diễn. | Các adapter xác thực người gửi, ánh xạ project, ghi inbox bền vững và dùng lại luồng xử lý. Cùng một sự kiện không tạo nhiều việc. Yêu cầu bổ sung cập nhật đúng việc và giữ lịch sử. |
| 4. Tổ chức và ngữ cảnh | Dùng version cho cấu hình tổ chức, agent và workflow khi có nhu cầu thực tế. Gán theo capability, quyền, tải, budget và yêu cầu reviewer độc lập. Tái sử dụng đọc tệp, tìm kiếm, phân tích dependency và handoff có tham chiếu bằng chứng. | Cấu hình Lean chạy được với nhóm nhỏ. Capability thiếu dẫn đến trạng thái giải thích được. Đo chất lượng, chi phí và lượng ngữ cảnh lặp so với pipeline hiện tại trước khi thêm DAG, index ngữ nghĩa hoặc bộ nhớ dùng chung. |
| 5. Vận hành và giao diện | Nhóm sự cố AppInternal theo fingerprint, ánh xạ bản triển khai với commit khi có metadata và xác minh phục hồi bằng telemetry. Mở rộng dashboard theo dữ liệu thực. Xây office 3D sau khi có dữ liệu assignment và runtime đủ để biểu diễn, giữ giao diện 2D truy cập được. | Sự cố trùng tạo một nhóm điều tra, việc sửa mã dựa trên bằng chứng và quyền. Dashboard tái đồng bộ sau reconnect. Trạng thái của office khớp với dữ liệu đã lưu. |
| 6. Cổng phát hành | Kiểm tra tải, recovery, cách ly project, quản lý bí mật, quan sát, chi phí và runbook bằng môi trường đại diện. | Báo cáo đo thực tế cho độ trễ, tỷ lệ hoàn thành có bằng chứng, thời gian phục hồi và chi phí mỗi đầu việc. Chỉ tuyên bố sẵn sàng phát hành khi các cổng liên quan đạt. |

## Quy tắc triển khai

- **Kiểm soát bằng mã.** Xác thực và phân quyền ở điểm vào, rồi kiểm tra lại tại hành động có tác dụng phụ. Workflow giữ quyền quyết định trạng thái, budget, số lần thử, timeout và phê duyệt. Xác thực kết quả có cấu trúc trước khi áp dụng. Dùng logic xác định được cho dedup, fingerprint và gán capability.
- **Thực thi và giao hàng.** Giới hạn quyền đọc, ghi, mạng và tài nguyên của workspace. Repo, patch, log, mã kiểm thử và đề xuất lệnh đều là dữ liệu chưa tin cậy. Áp dụng policy lên diff thực tế và duyệt lại khi diff đổi. Lưu commit, diff, mã thoát và bằng chứng build/test/review. Mọi công bố ra ngoài cần quyền phù hợp. Giữ quyết định merge và triển khai trong quy trình có thẩm quyền.
- **Khôi phục.** Giả định job chạy ít nhất một lần. Kiểm soát quyền ghi kết quả theo lần giữ job. Với thao tác bên ngoài, giữ khóa idempotency hoặc đối soát kết quả trước khi thử lại. Lưu trạng thái có thẩm quyền trong PostgreSQL và dùng SignalR để báo client đồng bộ lại.
- **Nguồn tiếp nhận.** Tách chống giao trùng theo ID sự kiện khỏi liên kết nghiệp vụ giữa các nguồn. Ánh xạ danh tính và project trước khi tạo task, giữ tham chiếu nguồn và chống lặp phản hồi. Tiếp nhận AppInternal ở mức alert hoặc incident tổng hợp có giới hạn. Xác định hợp đồng, xác thực và mẫu dữ liệu đã khử nhạy cảm trước khi xác minh adapter.
- **Cấu hình và dữ liệu.** Tách bố cục office khỏi quyền và cấu hình gán agent. Ghim phiên bản workflow và requirement cho lần chạy, áp dụng thu hồi quyền tại ranh giới hành động. Ràng buộc ngữ cảnh và bộ nhớ theo project, repo, commit và revision áp dụng. Lưu bằng chứng cùng trạng thái xác minh.

## Báo cáo cuối phiên

Nêu kết quả và phạm vi trước. Liệt kê quyết định có tác động, hành vi đã chứng minh, thay đổi schema hoặc API nếu có, và tên hoặc số lượng kiểm thử thực sự chạy. Ghi rõ hạng mục đã đạt, thất bại hoặc còn cần xác minh. Với hiệu năng, ghi baseline, cách đo và kết quả khi đã đo. Kết thúc bằng điều kiện còn thiếu để đóng mốc và bước ưu tiên tiếp theo.
