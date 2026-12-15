# MA TRẬN TRUY VẾT YÊU CẦU (REQUIREMENTS TRACEABILITY MATRIX)

Tất cả yêu cầu dưới đây được trích xuất độc lập từ đề bài gốc `DeA - LTMCB.pdf`.

| Requirement ID | Nhóm | Mô tả yêu cầu từ đề bài | Ràng buộc / Tiêu chí đo lường | Test Case IDs |
| :--- | :--- | :--- | :--- | :--- |
| `REQ-ARCH-001` | Kiến trúc Client | Ứng dụng Client phải là Desktop C# trên .NET, sử dụng Windows Forms. | Không dùng Web, WPF, MAUI hay Console làm client chính. | `TC-ARCH-001` |
| `REQ-ARCH-002` | Kiến trúc Server | Server tự chọn ngôn ngữ, không bắt buộc UI, nhưng phải kết nối một CSDL thật. | Không dùng in-memory mock DB thay cho CSDL thật khi nghiệm thu. | `TC-ARCH-002` |
| `REQ-NET-001` | Tầng mạng | Tầng mạng phải tự viết trực tiếp trên socket TCP. | Cấm SignalR, gRPC, WebSocket có sẵn hoặc thư viện RPC sinh mã. | `TC-NET-001`, `TC-NET-002` |
| `REQ-TOP-001` | Hạ tầng Demo | Server và các Client chạy trên các máy tính khác nhau cùng mạng LAN, tối thiểu 2 client đồng thời. | Không chạy tất cả trên `localhost` khi demo nghiệm thu. | `TC-D1-001`..`TC-D7-001` |
| `REQ-GIT-001` | Quy trình Git | Mã nguồn nằm trên 1 Git repository, có lịch sử commit của tất cả thành viên. | Nhóm chỉ có 1 người commit bị chấm như 1 người. | `TC-AUDIT-001` |
| `REQ-BIZ-001` | Nghiệp vụ cốt lõi | Hỗ trợ nhập hàng, bán hàng, xem tồn kho; bán được hàng cả khi mất mạng. | Giao dịch offline không bị chặn bởi lỗi mất kết nối server. | `TC-D2-001`, `TC-D3-001` |
| `REQ-SYNC-001` | Toàn vẹn đồng bộ | Khi có mạng lại, số liệu server và chi nhánh phải khớp: không mất phiếu, không nhân đôi phiếu, không lặng lẽ ghi đè. | Idempotency theo Operation ID, cập nhật delta tồn kho, phát hiện xung đột. | `TC-D3-001`, `TC-D4-001`, `TC-D5-001` |
| `REQ-D1` | Acceptance D1 | Lan truyền cơ bản: A (online) sửa tồn SKU-100 từ 50 xuống 45. | B tự cập nhật thành 45 trong $\le 2$ giây không cần bấm Refresh; A & B báo Online. | `TC-D1-001` |
| `REQ-D2` | Acceptance D2 | Ngắt mạng: Tắt card mạng / rút dây máy A (không thao tác trên app). | A chuyển sang Offline rõ ràng trong $\le 5$ giây; A vẫn sửa/bán được; B bình thường. | `TC-D2-001` |
| `REQ-D3` | Acceptance D3 | Hai bên cùng trừ tồn: Tồn 45; A offline bán 5, B online bán 3; A nối mạng lại. | Tồn cuối trên A, B và CSDL server phải là **37** (không phải 40 hay 42). | `TC-D3-001` |
| `REQ-D4` | Acceptance D4 | Hai bên cùng đổi tên: A offline đổi SKU-100 thành `"But bi xanh"`; B online đổi thành `"But bi xanh Thien Long"`; A nối mạng. | Phát hiện conflict, hiện hộp thoại chọn hoặc áp dụng luật công bố + ghi audit log. Cấm ghi đè im lặng. | `TC-D4-001` |
| `REQ-D5` | Acceptance D5 | Ngắt giữa lúc đồng bộ: A offline tạo 20 phiếu xuất (mỗi phiếu 1 cái); nối mạng rồi ngắt sau ~1s, lặp lại 3 lần. | CSDL server có đúng **20** phiếu (không thiếu/trùng); UI A khớp số liệu truy vấn DB. | `TC-D5-001` |
| `REQ-D6` | Acceptance D6 | Client thứ ba chưa từng đồng bộ: Mở C trên máy khác (local DB trống) và đăng nhập. | C tải toàn bộ dữ liệu khớp A & B; trong lúc C tải, A & B vẫn thao tác bình thường. | `TC-D6-001` |
| `REQ-D7` | Acceptance D7 | Tắt chương trình còn hàng chờ: A offline tạo 5 phiếu, kill process bằng Task Manager, mở lại A và nối mạng. | 5 phiếu còn nguyên trong hàng chờ trên đĩa sau restart và đồng bộ đầy đủ lên server. | `TC-D7-001` |