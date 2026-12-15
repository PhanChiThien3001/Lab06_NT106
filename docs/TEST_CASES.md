# TEST CASES — LAB 6 ĐỀ A: KHO HÀNG NGOẠI TUYẾN

> Trạng thái duy nhất: `NOT_RUN` / `PASS` / `FAIL` / `BLOCKED`. PASS chỉ khi đã chạy, khớp expected, có evidence và ghi commit/môi trường.
> ID giữ ổn định theo bộ test case ban đầu (`TC-D1-001`…); requirement dùng cả mã `RQ-*` (theo prompt QA) và `REQ-*` (theo RTM).
> Căn cứ: đề PDF gốc + `QUYET_DINH_KY_THUAT_CHUNG_LAB6_DE_A.md` v1.0 (PostgreSQL 16, tồn âm có cảnh báo, conflict do người dùng chọn, snapshot có lịch sử phiếu).

**Tổng: 41 | PASS 0 | FAIL 0 | BLOCKED 0 | NOT_RUN 41**

| Loại | Số TC |
|---|---|
| Acceptance | 7 |
| Boundary | 3 |
| Concurrency | 5 |
| Fault/recovery | 3 |
| Functional | 7 |
| Integration | 2 |
| Negative | 5 |
| Persistence | 3 |
| Process | 1 |
| Regression | 1 |
| Security | 2 |
| System/Manual | 1 |
| UI/Manual | 1 |

## TC-D1-001

- **Requirement:** RQ-D1, REQ-D1, REQ-TOP-001
- **Type:** Acceptance | **Priority:** Critical | **Level:** System/Manual
- **Precondition/Data:** 3 máy khác nhau cùng LAN (Server, A, B); A,B Online; SKU-100=50 trên Server/A/B (seed bằng seed_reset_test.sql hoặc script demo).
- **Steps:**
  1. Ghi độ lệch đồng hồ A/B/Server.
  2. Trên A sửa tồn SKU-100 từ 50 xuống 45, lưu.
  3. Quan sát B (KHÔNG bấm Refresh), đo thời gian từ lúc A lưu đến khi B hiện 45.
  4. Query DB: tồn SKU-100.
- **Expected:** B hiện 45 trong ≤2.0 s không refresh; A và B đều Online; DB = 45.
- **Actual:** _(chưa chạy)_
- **Status:** `NOT_RUN`
- **Evidence:** _(chưa có)_  → lưu tại `evidence/TC-D1-001/`
- **Bug ID:** —
- **Build/commit & môi trường:** _(điền khi chạy)_
- **Ghi chú:** Ghi host/máy, thời gian đo, log broadcast.

## TC-D2-001

- **Requirement:** RQ-D2, REQ-D2, REQ-BIZ-001
- **Type:** Acceptance | **Priority:** Critical | **Level:** System/Manual
- **Precondition/Data:** 3 máy khác nhau cùng LAN (Server, A, B); A,B Online; SKU-100=45.
- **Steps:**
  1. Tắt network adapter (hoặc rút cáp) máy A, bấm đồng hồ; không thao tác UI A.
  2. Ghi thời điểm A hiện Offline.
  3. Khi A Offline: tạo phiếu bán / sửa dữ liệu trên A.
  4. Trên B: xem tồn và tạo 1 giao dịch.
- **Expected:** A hiện Offline rõ ràng ≤5.0 s; A vẫn tạo/sửa/bán và lưu cục bộ; B vẫn Online, hoạt động bình thường.
- **Actual:** _(chưa chạy)_
- **Status:** `NOT_RUN`
- **Evidence:** _(chưa có)_  → lưu tại `evidence/TC-D2-001/`
- **Bug ID:** —
- **Build/commit & môi trường:** _(điền khi chạy)_
- **Ghi chú:** Dùng powershell/offline_timer.ps1 hoặc đo bằng video.

## TC-D3-001

- **Requirement:** RQ-D3, REQ-D3, REQ-SYNC-001
- **Type:** Acceptance | **Priority:** Critical | **Level:** System/Manual
- **Precondition/Data:** 3 máy khác nhau cùng LAN (Server, A, B); SKU-100=45 (tiếp sau D1).
- **Steps:**
  1. A Offline (xác nhận).
  2. A bán 5 SKU-100 (local hiện 40).
  3. B (Online) bán 3 SKU-100 (Server/B còn 42).
  4. Bật lại mạng A, chờ sync xong.
  5. Kiểm tra tồn trên A, B; chạy sql/verify_d3.sql.
- **Expected:** Tồn SKU-100 = 37 trên A, B và DB (không phải 40, không phải 42). Đúng 2 phiếu / 2 InventoryMovement (-5, -3), mỗi OperationId áp dụng đúng 1 lần.
- **Actual:** _(chưa chạy)_
- **Status:** `NOT_RUN`
- **Evidence:** _(chưa có)_  → lưu tại `evidence/TC-D3-001/`
- **Bug ID:** —
- **Build/commit & môi trường:** _(điền khi chạy)_
- **Ghi chú:** Thành viên F3 phải giải thích được thiết kế delta+OperationId.

## TC-D4-001

- **Requirement:** RQ-D4, REQ-D4, REQ-SYNC-001
- **Type:** Acceptance | **Priority:** Critical | **Level:** System/Manual
- **Precondition/Data:** 3 máy khác nhau cùng LAN (Server, A, B); SKU-100 tên gốc 'But bi', cùng Version trên Server/A/B.
- **Steps:**
  1. A Offline.
  2. A đổi tên thành 'But bi xanh', lưu.
  3. B (Online) đổi thành 'But bi xanh Thien Long', lưu.
  4. Nối lại mạng A.
- **Expected:** Phát hiện CONFLICT (không ghi đè). Hiện hộp thoại cho người dùng chọn (theo D-OPEN-2). Có bản ghi ProductConflict/audit: giá trị gốc, local, server, người chọn, thời điểm, trạng thái. Không âm thầm chọn một bên.
- **Actual:** _(chưa chạy)_
- **Status:** `NOT_RUN`
- **Evidence:** _(chưa có)_  → lưu tại `evidence/TC-D4-001/`
- **Bug ID:** —
- **Build/commit & môi trường:** _(điền khi chạy)_
- **Ghi chú:** Theo QUYET_DINH §5, không dùng last-write-wins.

## TC-D5-001

- **Requirement:** RQ-D5, REQ-D5, REQ-SYNC-001
- **Type:** Acceptance | **Priority:** Critical | **Level:** System/Manual
- **Precondition/Data:** 3 máy khác nhau cùng LAN (Server, A, B); DB reset/gắn TestRunId; SKU-100=100; 0 phiếu của phiên test.
- **Steps:**
  1. A Offline.
  2. A tạo 20 phiếu xuất, mỗi phiếu 1 SKU-100.
  3. Nối mạng A; ~1 s sau khi sync bắt đầu thì ngắt (lần 1) — dùng powershell/flap_adapter.ps1.
  4. Chờ 2 s, nối, ~1 s sau ngắt (lần 2).
  5. Chờ 2 s, nối, ~1 s sau ngắt (lần 3).
  6. Nối ổn định, chờ outbox về 0.
  7. Chạy sql/verify_d5.sql và đối chiếu UI A.
- **Expected:** DB có đúng 20 phiếu, 20 OperationId duy nhất, tồn 100→80, outbox A = 0, UI A khớp DB.
- **Actual:** _(chưa chạy)_
- **Status:** `NOT_RUN`
- **Evidence:** _(chưa có)_  → lưu tại `evidence/TC-D5-001/`
- **Bug ID:** —
- **Build/commit & môi trường:** _(điền khi chạy)_
- **Ghi chú:** Ghi timeline ngắt/nối và log retry/ACK.

## TC-D6-001

- **Requirement:** RQ-D6, REQ-D6, REQ-TOP-001
- **Type:** Acceptance | **Priority:** Critical | **Level:** System/Manual
- **Precondition/Data:** 4 máy cùng LAN (Server, A, B, C); A,B Online; C chưa từng chạy, local DB trống.
- **Steps:**
  1. Chụp/ghi thư mục dữ liệu local của C đang trống.
  2. Chạy C, cấu hình Server, đăng nhập.
  3. Trong lúc C đang tải: tạo phiếu trên A và B liên tục.
  4. Chờ C xong, so sánh số liệu C/A/B/Server.
- **Expected:** C tải đủ dữ liệu và khớp A, B, Server (kể cả giao dịch phát sinh trong lúc tải); A, B không bị khóa.
- **Actual:** _(chưa chạy)_
- **Status:** `NOT_RUN`
- **Evidence:** _(chưa có)_  → lưu tại `evidence/TC-D6-001/`
- **Bug ID:** —
- **Build/commit & môi trường:** _(điền khi chạy)_
- **Ghi chú:** Nên seed 500–1000 SKU để thấy rõ quá trình tải.

## TC-D7-001

- **Requirement:** RQ-D7, REQ-D7, REQ-SYNC-001
- **Type:** Acceptance | **Priority:** Critical | **Level:** System/Manual
- **Precondition/Data:** 3 máy khác nhau cùng LAN (Server, A, B); A Online; SKU-100=80; outbox A rỗng.
- **Steps:**
  1. A Offline.
  2. A tạo 5 phiếu xuất (mỗi phiếu 1).
  3. Kill process A bằng Task Manager (End Task) — không đóng form.
  4. Mở lại A khi vẫn Offline, xem hàng chờ; chụp local DB/outbox.
  5. Nối mạng, chờ sync; chạy sql/verify_d7.sql.
- **Expected:** Sau restart: 5 phiếu còn trong outbox (trên đĩa). Sau sync: Server có đúng 5 phiếu không trùng; tồn 80→75 trên Server/A/B.
- **Actual:** _(chưa chạy)_
- **Status:** `NOT_RUN`
- **Evidence:** _(chưa có)_  → lưu tại `evidence/TC-D7-001/`
- **Bug ID:** —
- **Build/commit & môi trường:** _(điền khi chạy)_
- **Ghi chú:** Thu file local DB trước/sau kill.

## TC-ARCH-001

- **Requirement:** RQ-ENV-01, REQ-ARCH-001
- **Type:** Functional | **Priority:** High | **Level:** Static/Manual
- **Precondition/Data:** Có mã nguồn client.
- **Steps:**
  1. Kiểm tra .csproj client: TargetFramework net*-windows, UseWindowsForms=true.
  2. Xác nhận không dùng WPF/MAUI/Web/Console làm client chính.
- **Expected:** Client là WinForms C# .NET.
- **Actual:** _(chưa chạy)_
- **Status:** `NOT_RUN`
- **Evidence:** _(chưa có)_  → lưu tại `evidence/TC-ARCH-001/`
- **Bug ID:** —
- **Build/commit & môi trường:** _(điền khi chạy)_

## TC-ARCH-002

- **Requirement:** RQ-SRV-01, REQ-ARCH-002
- **Type:** Integration | **Priority:** Critical | **Level:** Integration
- **Precondition/Data:** Server chạy, PostgreSQL 16 thật.
- **Steps:**
  1. Đọc cấu hình Server (không in password).
  2. Gửi 1 phiếu bán; query trực tiếp inventory_test xác nhận bản ghi.
  3. Kiểm tra không có provider in-memory/mock trong build chạy nghiệm thu.
- **Expected:** Dữ liệu nằm trong PostgreSQL thật; không in-memory DB.
- **Actual:** _(chưa chạy)_
- **Status:** `NOT_RUN`
- **Evidence:** _(chưa có)_  → lưu tại `evidence/TC-ARCH-002/`
- **Bug ID:** —
- **Build/commit & môi trường:** _(điền khi chạy)_

## TC-TOP-001

- **Requirement:** RQ-DEMO-01, REQ-TOP-001
- **Type:** System/Manual | **Priority:** Critical | **Level:** System/Manual
- **Precondition/Data:** Các máy vật lý/ảo riêng cùng LAN.
- **Steps:**
  1. Ghi hostname/IP của Server, A, B (và C).
  2. Chụp ipconfig mỗi máy; xác nhận cùng subnet.
  3. Xác nhận Server không chạy chung máy với client khi demo.
- **Expected:** Server và ≥2 client trên các máy khác nhau cùng mạng.
- **Actual:** _(chưa chạy)_
- **Status:** `NOT_RUN`
- **Evidence:** _(chưa có)_  → lưu tại `evidence/TC-TOP-001/`
- **Bug ID:** —
- **Build/commit & môi trường:** _(điền khi chạy)_

## TC-AUDIT-001

- **Requirement:** RQ-GIT-01, REQ-GIT-001
- **Type:** Process | **Priority:** High | **Level:** Static
- **Precondition/Data:** Repo Git của nhóm.
- **Steps:**
  1. Chạy tools/DemoAndFaultTools/powershell/git_audit.ps1 hoặc `git shortlog -sne --all`.
  2. Đối chiếu danh sách thành viên.
- **Expected:** Có commit thật của mọi thành viên (QA, Server, Client).
- **Actual:** _(chưa chạy)_
- **Status:** `NOT_RUN`
- **Evidence:** _(chưa có)_  → lưu tại `evidence/TC-AUDIT-001/`
- **Bug ID:** —
- **Build/commit & môi trường:** _(điền khi chạy)_

## TC-NET-001

- **Requirement:** RQ-NET-01, REQ-NET-001
- **Type:** Integration | **Priority:** High | **Level:** Integration
- **Precondition/Data:** Server chạy; 50 message hợp lệ.
- **Steps:**
  1. Gửi nhiều message dồn trong 1 lần Send (sticky).
  2. Gửi 1 message bị cắt 1–5 byte mỗi lần (fragmented) — có thể dùng fault_proxy --fragment.
- **Expected:** Giải mã đủ, đúng thứ tự 100%; không crash parser.
- **Actual:** _(chưa chạy)_
- **Status:** `NOT_RUN`
- **Evidence:** _(chưa có)_  → lưu tại `evidence/TC-NET-001/`
- **Bug ID:** —
- **Build/commit & môi trường:** _(điền khi chạy)_

## TC-NET-002

- **Requirement:** RQ-NET-01, REQ-NET-001
- **Type:** Negative | **Priority:** High | **Level:** Integration
- **Precondition/Data:** Server chạy bình thường.
- **Steps:**
  1. Gửi header length quá lớn (>1 MiB), length=0, JSON hỏng.
  2. Ngay sau đó kết nối client hợp lệ khác.
- **Expected:** Server đóng kết nối vi phạm, ghi log, không crash; client khác phục vụ bình thường.
- **Actual:** _(chưa chạy)_
- **Status:** `NOT_RUN`
- **Evidence:** _(chưa có)_  → lưu tại `evidence/TC-NET-002/`
- **Bug ID:** —
- **Build/commit & môi trường:** _(điền khi chạy)_

## TC-NET-003

- **Requirement:** RQ-NET-01, REQ-NET-001
- **Type:** Functional | **Priority:** Critical | **Level:** Static
- **Precondition/Data:** Có mã nguồn.
- **Steps:**
  1. Chạy powershell/scan_forbidden.ps1: tìm SignalR, Grpc, WebSocket, System.Net.WebSockets, ClientWebSocket, RPC codegen trong .csproj/.cs.
  2. Xác nhận dùng TcpClient/TcpListener/Socket thuần.
- **Expected:** Không có công nghệ bị cấm; framing do nhóm tự viết (4-byte BE length + UTF-8 JSON).
- **Actual:** _(chưa chạy)_
- **Status:** `NOT_RUN`
- **Evidence:** _(chưa có)_  → lưu tại `evidence/TC-NET-003/`
- **Bug ID:** —
- **Build/commit & môi trường:** _(điền khi chạy)_

## TC-NET-004

- **Requirement:** RQ-NET-01
- **Type:** Negative | **Priority:** High | **Level:** Integration
- **Precondition/Data:** Server chạy.
- **Steps:**
  1. Gửi header length=100 nhưng chỉ gửi 30 byte payload rồi đóng socket.
- **Expected:** Server dọn kết nối, không treo/crash, client khác không ảnh hưởng.
- **Actual:** _(chưa chạy)_
- **Status:** `NOT_RUN`
- **Evidence:** _(chưa có)_  → lưu tại `evidence/TC-NET-004/`
- **Bug ID:** —
- **Build/commit & môi trường:** _(điền khi chạy)_

## TC-NET-005

- **Requirement:** RQ-NET-01
- **Type:** Negative | **Priority:** High | **Level:** Integration
- **Precondition/Data:** Server chạy; 3 client hợp lệ.
- **Steps:**
  1. 1 client gửi dữ liệu rác liên tục; 2 client còn lại tiếp tục bán hàng.
- **Expected:** 2 client hợp lệ không bị treo/sập, giao dịch vẫn đúng.
- **Actual:** _(chưa chạy)_
- **Status:** `NOT_RUN`
- **Evidence:** _(chưa có)_  → lưu tại `evidence/TC-NET-005/`
- **Bug ID:** —
- **Build/commit & môi trường:** _(điền khi chạy)_

## TC-NET-006

- **Requirement:** REQ-D2 (heartbeat §7.4)
- **Type:** Functional | **Priority:** High | **Level:** Integration
- **Precondition/Data:** Server + client test.
- **Steps:**
  1. Chặn heartbeat/response (fault_proxy --blackhole) và đo thời gian client báo Offline.
- **Expected:** Offline ≤5 s; ngưỡng cấu hình được.
- **Actual:** _(chưa chạy)_
- **Status:** `NOT_RUN`
- **Evidence:** _(chưa có)_  → lưu tại `evidence/TC-NET-006/`
- **Bug ID:** —
- **Build/commit & môi trường:** _(điền khi chạy)_
- **Ghi chú:** Heartbeat ~1 s theo quyết định kỹ thuật.

## TC-NEG-001

- **Requirement:** RQ-D2, REQ-D2, REQ-BIZ-001
- **Type:** Negative | **Priority:** High | **Level:** System/Manual
- **Precondition/Data:** Server + Client A Online; SKU-100=50.
- **Steps:**
  1. Dừng tiến trình Server đột ngột.
  2. Đo thời gian A báo Offline; tạo 1 giao dịch offline.
  3. Khởi động lại Server; quan sát A tự reconnect + sync.
- **Expected:** A Offline ≤5 s, bán được offline, tự reconnect và sync đủ.
- **Actual:** _(chưa chạy)_
- **Status:** `NOT_RUN`
- **Evidence:** _(chưa có)_  → lưu tại `evidence/TC-NEG-001/`
- **Bug ID:** —
- **Build/commit & môi trường:** _(điền khi chạy)_

## TC-PERSIST-001

- **Requirement:** RQ-D3, REQ-SYNC-001
- **Type:** Persistence | **Priority:** Critical | **Level:** Integration
- **Precondition/Data:** Server + inventory_test; SKU-100=50.
- **Steps:**
  1. Gửi OP-TEST-999 (bán 2); Server commit (tồn 48) nhưng proxy chặn ACK (fault_proxy --drop-s2c).
  2. Client kết nối lại, gửi lại cùng OP-TEST-999.
- **Expected:** Server nhận ra OperationId đã xử lý, trả lại kết quả cũ; tồn vẫn 48; đúng 1 bản ghi OP-TEST-999.
- **Actual:** _(chưa chạy)_
- **Status:** `NOT_RUN`
- **Evidence:** _(chưa có)_  → lưu tại `evidence/TC-PERSIST-001/`
- **Bug ID:** —
- **Build/commit & môi trường:** _(điền khi chạy)_

## TC-IDEMP-001

- **Requirement:** REQ-SYNC-001
- **Type:** Functional | **Priority:** Critical | **Level:** Integration
- **Precondition/Data:** SKU-100=50.
- **Steps:**
  1. Gửi cùng OperationId 3 lần tuần tự.
- **Expected:** Chỉ áp dụng 1 lần (tồn đúng), lần 2,3 trả kết quả cũ.
- **Actual:** _(chưa chạy)_
- **Status:** `NOT_RUN`
- **Evidence:** _(chưa có)_  → lưu tại `evidence/TC-IDEMP-001/`
- **Bug ID:** —
- **Build/commit & môi trường:** _(điền khi chạy)_

## TC-CONC-001

- **Requirement:** REQ-SYNC-001
- **Type:** Concurrency | **Priority:** High | **Level:** Integration
- **Precondition/Data:** SKU-100=50.
- **Steps:**
  1. 5 kết nối TCP đồng thời gửi cùng OperationId OP-CONC-001 (bán 5).
- **Expected:** Tồn cuối 45; 1 phiếu; 4 request còn lại nhận phản hồi idempotent.
- **Actual:** _(chưa chạy)_
- **Status:** `NOT_RUN`
- **Evidence:** _(chưa có)_  → lưu tại `evidence/TC-CONC-001/`
- **Bug ID:** —
- **Build/commit & môi trường:** _(điền khi chạy)_

## TC-PERSIST-002

- **Requirement:** REQ-SYNC-001, REQ-D5
- **Type:** Fault/recovery | **Priority:** High | **Level:** Integration
- **Precondition/Data:** Outbox nhiều phiếu.
- **Steps:**
  1. Restart Server giữa lúc sync.
  2. Client reconnect, retry.
- **Expected:** Không mất/trùng phiếu; số phiếu = số OperationId duy nhất.
- **Actual:** _(chưa chạy)_
- **Status:** `NOT_RUN`
- **Evidence:** _(chưa có)_  → lưu tại `evidence/TC-PERSIST-002/`
- **Bug ID:** —
- **Build/commit & môi trường:** _(điền khi chạy)_

## TC-PERSIST-003

- **Requirement:** REQ-SYNC-001
- **Type:** Fault/recovery | **Priority:** High | **Level:** Integration
- **Precondition/Data:** Có hook gây lỗi giữa transaction (do Server owner cung cấp) hoặc kill kết nối DB.
- **Steps:**
  1. Gây lỗi giữa ghi phiếu/lines/movement/inventory.
  2. Query DB.
- **Expected:** Rollback toàn bộ: không phiếu nửa vời (receipt không có lines/movement); client không nhận ACK; retry thành công đúng 1 lần.
- **Actual:** _(chưa chạy)_
- **Status:** `NOT_RUN`
- **Evidence:** _(chưa có)_  → lưu tại `evidence/TC-PERSIST-003/`
- **Bug ID:** —
- **Build/commit & môi trường:** _(điền khi chạy)_
- **Ghi chú:** Có thể BLOCKED nếu chưa có hook.

## TC-QUEUE-001

- **Requirement:** REQ-D7
- **Type:** Persistence | **Priority:** Critical | **Level:** System/Manual
- **Precondition/Data:** A Offline, 3 phiếu pending.
- **Steps:**
  1. Đóng app bình thường, mở lại.
- **Expected:** 3 phiếu còn trong hàng chờ; sync đủ khi online.
- **Actual:** _(chưa chạy)_
- **Status:** `NOT_RUN`
- **Evidence:** _(chưa có)_  → lưu tại `evidence/TC-QUEUE-001/`
- **Bug ID:** —
- **Build/commit & môi trường:** _(điền khi chạy)_

## TC-QUEUE-002

- **Requirement:** REQ-SYNC-001
- **Type:** Persistence | **Priority:** Medium | **Level:** System/Manual
- **Precondition/Data:** A Offline.
- **Steps:**
  1. Tạo 200 phiếu pending, restart app, nối mạng.
- **Expected:** Đủ 200 phiếu, không trùng, thứ tự hợp lý.
- **Actual:** _(chưa chạy)_
- **Status:** `NOT_RUN`
- **Evidence:** _(chưa có)_  → lưu tại `evidence/TC-QUEUE-002/`
- **Bug ID:** —
- **Build/commit & môi trường:** _(điền khi chạy)_

## TC-QUEUE-003

- **Requirement:** REQ-SYNC-001
- **Type:** Negative | **Priority:** High | **Level:** Integration
- **Precondition/Data:** Outbox có 5 item, 1 item không hợp lệ (SKU lạ).
- **Steps:**
  1. Sync outbox.
- **Expected:** Item lỗi bị NACK vĩnh viễn và hiển thị/ghi vết; 4 item còn lại vẫn sync; không item nào bị mất âm thầm.
- **Actual:** _(chưa chạy)_
- **Status:** `NOT_RUN`
- **Evidence:** _(chưa có)_  → lưu tại `evidence/TC-QUEUE-003/`
- **Bug ID:** —
- **Build/commit & môi trường:** _(điền khi chạy)_

## TC-QUEUE-004

- **Requirement:** REQ-D7
- **Type:** Fault/recovery | **Priority:** Medium | **Level:** Analysis/Manual
- **Precondition/Data:** Local DB bị khóa/read-only/đầy đĩa (giả lập).
- **Steps:**
  1. Tạo phiếu khi không ghi được local DB.
- **Expected:** UI báo lỗi rõ, không hiển thị 'đã lưu' sai; không mất dữ liệu đã lưu trước đó.
- **Actual:** _(chưa chạy)_
- **Status:** `NOT_RUN`
- **Evidence:** _(chưa có)_  → lưu tại `evidence/TC-QUEUE-004/`
- **Bug ID:** —
- **Build/commit & môi trường:** _(điền khi chạy)_
- **Ghi chú:** Có thể chỉ phân tích code nếu không giả lập được.

## TC-CONC-002

- **Requirement:** RQ-D3, REQ-SYNC-001
- **Type:** Concurrency | **Priority:** High | **Level:** Integration
- **Precondition/Data:** SKU-100=45; 2 client test.
- **Steps:**
  1. Client 1 và 2 cùng gửi phiếu bán (5 và 3) đồng thời.
- **Expected:** Tồn 37; 2 phiếu; 2 movement.
- **Actual:** _(chưa chạy)_
- **Status:** `NOT_RUN`
- **Evidence:** _(chưa có)_  → lưu tại `evidence/TC-CONC-002/`
- **Bug ID:** —
- **Build/commit & môi trường:** _(điền khi chạy)_

## TC-CONC-003

- **Requirement:** RQ-D4, REQ-D4
- **Type:** Concurrency | **Priority:** Critical | **Level:** Integration
- **Precondition/Data:** SKU-100 Version=v1.
- **Steps:**
  1. Client 1 đổi tên với ExpectedVersion=v1 → OK, v2.
  2. Client 2 đổi tên với ExpectedVersion=v1.
- **Expected:** Client 2 nhận CONFLICT (kèm giá trị hiện tại/đề xuất/version/nguồn); DB không bị ghi đè; có ProductConflict PENDING.
- **Actual:** _(chưa chạy)_
- **Status:** `NOT_RUN`
- **Evidence:** _(chưa có)_  → lưu tại `evidence/TC-CONC-003/`
- **Bug ID:** —
- **Build/commit & môi trường:** _(điền khi chạy)_

## TC-CONC-004

- **Requirement:** REQ-SYNC-001
- **Type:** Concurrency | **Priority:** Medium | **Level:** Integration
- **Precondition/Data:** Client test đăng ký push.
- **Steps:**
  1. Phát event trễ, lặp, out-of-order (qua proxy/test harness).
- **Expected:** Client bỏ event trùng, phát hiện gap theo sequence và pull delta/snapshot; số liệu cuối đúng.
- **Actual:** _(chưa chạy)_
- **Status:** `NOT_RUN`
- **Evidence:** _(chưa có)_  → lưu tại `evidence/TC-CONC-004/`
- **Bug ID:** —
- **Build/commit & môi trường:** _(điền khi chạy)_

## TC-CONC-005

- **Requirement:** RQ-D6, REQ-D6
- **Type:** Concurrency | **Priority:** Critical | **Level:** Integration
- **Precondition/Data:** Server có ≥500 SKU; A/B tạo phiếu liên tục.
- **Steps:**
  1. Client C test yêu cầu snapshot trong lúc A/B ghi.
  2. So sánh C sau khi bắt kịp event > SnapshotRevision với DB.
- **Expected:** Không bỏ sót event giữa mốc snapshot và lúc nhận push; C khớp DB.
- **Actual:** _(chưa chạy)_
- **Status:** `NOT_RUN`
- **Evidence:** _(chưa có)_  → lưu tại `evidence/TC-CONC-005/`
- **Bug ID:** —
- **Build/commit & môi trường:** _(điền khi chạy)_

## TC-D4-002

- **Requirement:** RQ-D4, REQ-D4
- **Type:** Functional | **Priority:** High | **Level:** Integration/Manual
- **Precondition/Data:** Có 1 conflict PENDING.
- **Steps:**
  1. Chọn 'Giữ giá trị Server' ở 1 lần; 'Áp dụng giá trị của tôi' ở lần khác.
  2. Thử 'Áp dụng' khi version đã đổi tiếp trong lúc mở hộp thoại.
- **Expected:** Trạng thái RESOLVED_SERVER/RESOLVED_LOCAL đúng; resolve có OperationId riêng, idempotent; version đổi tiếp → conflict mới, không ghi đè.
- **Actual:** _(chưa chạy)_
- **Status:** `NOT_RUN`
- **Evidence:** _(chưa có)_  → lưu tại `evidence/TC-D4-002/`
- **Bug ID:** —
- **Build/commit & môi trường:** _(điền khi chạy)_

## TC-D6-002

- **Requirement:** RQ-D6, REQ-D6 (D-OPEN-3)
- **Type:** Functional | **Priority:** High | **Level:** Integration
- **Precondition/Data:** Server có phiếu và line đã commit.
- **Steps:**
  1. C bootstrap; so sánh danh sách phiếu + lines với DB (verify_d6.sql).
- **Expected:** Snapshot chứa chi nhánh, sản phẩm, tồn theo chi nhánh, TOÀN BỘ phiếu đã commit và chi tiết; không chứa outbox chưa commit hoặc secret/token.
- **Actual:** _(chưa chạy)_
- **Status:** `NOT_RUN`
- **Evidence:** _(chưa có)_  → lưu tại `evidence/TC-D6-002/`
- **Bug ID:** —
- **Build/commit & môi trường:** _(điền khi chạy)_

## TC-BOUND-001

- **Requirement:** REQ-BIZ-001 (D-OPEN-1)
- **Type:** Boundary | **Priority:** High | **Level:** Functional
- **Precondition/Data:** SKU-100=2 (local & server).
- **Steps:**
  1. A (Offline) bán 5; sync.
- **Expected:** Phiếu được ghi đúng 1 lần, tồn=-3, response accepted kèm NEGATIVE_STOCK_WARNING, UI hiện cảnh báo rõ; truy vết được bằng InventoryMovement.
- **Actual:** _(chưa chạy)_
- **Status:** `NOT_RUN`
- **Evidence:** _(chưa có)_  → lưu tại `evidence/TC-BOUND-001/`
- **Bug ID:** —
- **Build/commit & môi trường:** _(điền khi chạy)_
- **Ghi chú:** Cập nhật theo QUYET_DINH §4 (thay vì 'chặn hoặc cho phép').

## TC-BOUND-002

- **Requirement:** REQ-BIZ-001 (D-OPEN-1 §4.4)
- **Type:** Boundary | **Priority:** Medium | **Level:** Functional
- **Precondition/Data:** SKU-100 tồn tại.
- **Steps:**
  1. Bán số lượng 0, âm, SKU không tồn tại, chi nhánh không hợp lệ.
- **Expected:** Từ chối (validation/NACK), không ghi phiếu, không đổi tồn.
- **Actual:** _(chưa chạy)_
- **Status:** `NOT_RUN`
- **Evidence:** _(chưa có)_  → lưu tại `evidence/TC-BOUND-002/`
- **Bug ID:** —
- **Build/commit & môi trường:** _(điền khi chạy)_

## TC-BOUND-003

- **Requirement:** D-OPEN-1 §4.4
- **Type:** Boundary | **Priority:** Medium | **Level:** Functional
- **Precondition/Data:** SKU-100=10.
- **Steps:**
  1. Bán 10 (tồn về đúng 0).
- **Expected:** Không cảnh báo tồn âm (chỉ cảnh báo khi thực sự <0).
- **Actual:** _(chưa chạy)_
- **Status:** `NOT_RUN`
- **Evidence:** _(chưa có)_  → lưu tại `evidence/TC-BOUND-003/`
- **Bug ID:** —
- **Build/commit & môi trường:** _(điền khi chạy)_

## TC-BIZ-001

- **Requirement:** REQ-BIZ-001
- **Type:** Functional | **Priority:** High | **Level:** System/Manual
- **Precondition/Data:** A Online.
- **Steps:**
  1. Nhập hàng SKU-100 (+20), bán (−5), xem tồn trên A và B.
- **Expected:** Nhập/bán/xem tồn đúng, đồng bộ lên Server.
- **Actual:** _(chưa chạy)_
- **Status:** `NOT_RUN`
- **Evidence:** _(chưa có)_  → lưu tại `evidence/TC-BIZ-001/`
- **Bug ID:** —
- **Build/commit & môi trường:** _(điền khi chạy)_

## TC-SEC-001

- **Requirement:** Robustness
- **Type:** Security | **Priority:** High | **Level:** Static/Manual
- **Precondition/Data:** Có repo + log.
- **Steps:**
  1. Grep repo/log tìm password/connection string/token.
  2. Kiểm tra .gitignore và file config mẫu.
- **Expected:** Không có secret trong Git hoặc log.
- **Actual:** _(chưa chạy)_
- **Status:** `NOT_RUN`
- **Evidence:** _(chưa có)_  → lưu tại `evidence/TC-SEC-001/`
- **Bug ID:** —
- **Build/commit & môi trường:** _(điền khi chạy)_

## TC-SEC-002

- **Requirement:** D-DB-1 §3.4
- **Type:** Security | **Priority:** High | **Level:** Static
- **Precondition/Data:** Có mã client.
- **Steps:**
  1. Tìm Npgsql/connection string PostgreSQL trong Client.
- **Expected:** Client không có kết nối/connection string tới Central DB; chỉ giao tiếp qua TCP.
- **Actual:** _(chưa chạy)_
- **Status:** `NOT_RUN`
- **Evidence:** _(chưa có)_  → lưu tại `evidence/TC-SEC-002/`
- **Bug ID:** —
- **Build/commit & môi trường:** _(điền khi chạy)_

## TC-UI-001

- **Requirement:** REQ-D1, REQ-D2
- **Type:** UI/Manual | **Priority:** High | **Level:** Manual
- **Precondition/Data:** Client chạy.
- **Steps:**
  1. Quan sát chỉ báo Online/Offline/Syncing khi nối, ngắt, đồng bộ.
- **Expected:** Trạng thái luôn rõ ràng và đúng.
- **Actual:** _(chưa chạy)_
- **Status:** `NOT_RUN`
- **Evidence:** _(chưa có)_  → lưu tại `evidence/TC-UI-001/`
- **Bug ID:** —
- **Build/commit & môi trường:** _(điền khi chạy)_

## TC-REG-001

- **Requirement:** RQ-D1..RQ-D7
- **Type:** Regression | **Priority:** Critical | **Level:** System/Manual
- **Precondition/Data:** Build release candidate trên các máy riêng.
- **Steps:**
  1. Chạy lại toàn bộ D1–D7 và các Critical/High từng FAIL.
- **Expected:** Tất cả PASS với evidence, ghi commit hash.
- **Actual:** _(chưa chạy)_
- **Status:** `NOT_RUN`
- **Evidence:** _(chưa có)_  → lưu tại `evidence/TC-REG-001/`
- **Bug ID:** —
- **Build/commit & môi trường:** _(điền khi chạy)_
