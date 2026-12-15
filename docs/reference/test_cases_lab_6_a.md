# BỘ TEST CASE CHI TIẾT – LAB 6 ĐỀ A

## Phần 1: Các Kịch Bản Acceptance Bắt Buộc (D1 – D7)

### TC-D1-001 – Lan truyền cập nhật tồn kho cơ bản giữa 2 client online
- **Requirement ID:** `REQ-D1`, `REQ-TOP-001`
- **Type:** Acceptance
- **Priority:** Critical
- **Test level:** System / Manual
- **Environment/topology:** 3 máy tính khác nhau trên cùng mạng LAN (1 Server + Client A + Client B).
- **Preconditions:** Server đang chạy và kết nối CSDL thật; Client A và Client B đã đăng nhập, cả hai hiển thị trạng thái `Online`.
- **Initial data:** Mặt hàng `SKU-100` có tồn kho = `50` trên Server, Client A và Client B.
- **Steps:**
  1. Đồng bộ đồng hồ hệ thống giữa máy A, máy B và Server (hoặc ghi nhận độ lệch đồng hồ).
  2. Trên Client A, thực hiện thao tác chỉnh tồn kho của `SKU-100` từ `50` xuống `45` và lưu.
  3. Quan sát màn hình Client B (không bấm nút Refresh/Làm mới) và đo thời gian từ lúc A hoàn tất lưu đến khi B hiển thị `45`.
  4. Truy vấn CSDL trên Server để kiểm tra giá trị tồn kho của `SKU-100`.
- **Expected result:**
  - Client B tự động cập nhật tồn kho `SKU-100` thành `45` trong vòng $\le 2.0$ giây mà không cần thao tác thủ công.
  - Cả Client A và Client B đều giữ trạng thái `Online`.
  - CSDL Server ghi nhận tồn kho `SKU-100` = `45`.
- **Actual result:** *(Chưa chạy)*
- **Status:** `NOT_RUN`
- **Evidence:** Timestamp log thao tác A, log broadcast Server, log nhận trên B, kết quả query DB và ảnh chụp UI A & B.
- **Related bug:** None
- **Tester/date:** QA Agent / 2026-12-15
- **Notes/assumptions:** Mạng LAN ổn định, không có packet loss nhân tạo.

---

### TC-D2-001 – Phát hiện mất kết nối mạng trong vòng 5 giây và tiếp tục thao tác offline
- **Requirement ID:** `REQ-D2`, `REQ-BIZ-001`
- **Type:** Acceptance
- **Priority:** Critical
- **Test level:** System / Manual
- **Environment/topology:** 3 máy tính khác nhau trên cùng mạng LAN (Server, Client A, Client B).
- **Preconditions:** Client A và Client B đang `Online`; `SKU-100` có tồn kho `45`.
- **Initial data:** `SKU-100` = `45`.
- **Steps:**
  1. Bấm đồng hồ đo thời gian đồng thời vô hiệu hóa Network Adapter (hoặc rút cáp mạng) trên máy chạy Client A. Không thực hiện bất kỳ thao tác click/nhập liệu nào trên giao diện Client A.
  2. Ghi nhận thời điểm giao diện Client A chuyển sang trạng thái `Offline`.
  3. Khi Client A đã ở trạng thái `Offline`, thực hiện tạo phiếu bán/sửa dữ liệu trên Client A.
  4. Trên Client B (vẫn đang nối mạng), thực hiện xem tồn kho và tạo 1 giao dịch bình thường.
- **Expected result:**
  - Client A chuyển sang chỉ báo trạng thái `Offline` rõ ràng trong vòng $\le 5.0$ giây kể từ lúc ngắt mạng vật lý.
  - Client A cho phép lưu giao dịch/sửa dữ liệu cục bộ thành công mà không treo ứng dụng hay báo lỗi chặn người dùng.
  - Client B vẫn giữ trạng thái `Online` và hoạt động hoàn toàn bình thường.
- **Actual result:** *(Chưa chạy)*
- **Status:** `NOT_RUN`
- **Evidence:** Thời điểm ngắt card mạng, log heartbeat/socket timeout của A, ảnh chụp UI Offline của A, log thao tác offline A và trạng thái B.
- **Related bug:** None
- **Tester/date:** QA Agent / 2026-12-15
- **Notes/assumptions:** Cơ chế heartbeat/keep-alive phải có chu kỳ đủ ngắn để phát hiện đứt kết nối vật lý dưới 5 giây.

---

### TC-D3-001 – Đồng bộ trừ tồn kho đồng thời (Offline A và Online B) không gây Lost Update
- **Requirement ID:** `REQ-D3`, `REQ-SYNC-001`
- **Type:** Acceptance
- **Priority:** Critical
- **Test level:** System / Manual
- **Environment/topology:** 3 máy tính khác nhau trên cùng mạng LAN (Server, Client A, Client B).
- **Preconditions:** Tiếp nối trạng thái `SKU-100` = `45` trên Server, A và B.
- **Initial data:** `SKU-100` = `45`.
- **Steps:**
  1. Ngắt kết nối mạng trên máy Client A; xác nhận A báo `Offline`.
  2. Trên Client A (đang `Offline`), tạo phiếu bán `5` sản phẩm `SKU-100` (tồn cục bộ tạm hiển thị `40`).
  3. Trên Client B (đang `Online`), tạo phiếu bán `3` sản phẩm `SKU-100` (Server và B cập nhật tồn còn `42`).
  4. Bật lại card mạng / cắm lại dây mạng cho máy Client A và chờ quá trình đồng bộ hoàn tất.
  5. Kiểm tra tồn kho `SKU-100` trên Client A, Client B và truy vấn trực tiếp CSDL Server.
- **Expected result:**
  - Tồn kho cuối cùng của `SKU-100` trên **Client A, Client B và CSDL Server đều bằng `37`** ($45 - 3 - 5 = 37$).
  - Tuyệt đối không ra `40` (ghi đè mất giao dịch của B) hoặc `42` (mất giao dịch của A).
- **Actual result:** *(Chưa chạy)*
- **Status:** `NOT_RUN`
- **Evidence:** Danh sách `OperationId` của A và B, transaction log trên Server chứng minh áp dụng delta `-5` lên `42`, kết quả query DB và ảnh chụp UI A & B.
- **Related bug:** None
- **Tester/date:** QA Agent / 2026-12-15
- **Notes/assumptions:** Hệ thống phải truyền command/delta (`-5`) kèm `OperationId`, không truyền snapshot tồn kho (`40`).

---

### TC-D4-001 – Phát hiện và xử lý xung đột khi hai chi nhánh cùng đổi tên mặt hàng
- **Requirement ID:** `REQ-D4`, `REQ-SYNC-001`
- **Type:** Acceptance
- **Priority:** Critical
- **Test level:** System / Manual
- **Environment/topology:** 3 máy tính khác nhau trên cùng mạng LAN (Server, Client A, Client B).
- **Preconditions:** `SKU-100` tồn tại với tên ban đầu (ví dụ `"But bi"`) và cùng `BaseVersion` trên Server, A, B.
- **Initial data:** `SKU-100`, tên gốc `"But bi"`.
- **Steps:**
  1. Ngắt mạng máy Client A; xác nhận A báo `Offline`.
  2. Trên Client A (`Offline`), đổi tên `SKU-100` thành `"But bi xanh"` và lưu.
  3. Trên Client B (`Online`), đổi tên `SKU-100` thành `"But bi xanh Thien Long"` và lưu.
  4. Kết nối lại mạng cho máy Client A để kích hoạt đồng bộ.
- **Expected result:**
  - Hệ thống phát hiện xung đột phiên bản (`Version/Concurrency Conflict`) trên trường tên của `SKU-100`.
  - Hiển thị hộp thoại cho người dùng chọn giá trị giữ lại HOẶC áp dụng đúng luật phân giải xung đột đã công bố trong đặc tả của nhóm, đồng thời **ghi nhận bản ghi Conflict/Audit Log** đầy đủ (`BaseValue`, `LocalValue`, `ServerValue`, thời điểm, người/quy tắc quyết định).
  - Tuyệt đối không âm thầm ghi đè mà không có thông báo hoặc vết log.
- **Actual result:** *(Chưa chạy)*
- **Status:** `NOT_RUN`
- **Evidence:** Screenshot hộp thoại conflict (nếu dùng UI resolution), bản ghi trong bảng `ConflictLog`/`AuditLog` của DB, trạng thái cuối của `SKU-100` trên A, B và Server.
- **Related bug:** None
- **Tester/date:** QA Agent / 2026-12-15
- **Notes/assumptions:** Cần đối chiếu với chính sách giải quyết xung đột mà Developer công bố trong `docs/ASSUMPTIONS.md`.

---

### TC-D5-001 – Toàn vẹn dữ liệu khi mạng ngắt/nối liên tục 3 chu kỳ ngay giữa lúc đồng bộ 20 phiếu
- **Requirement ID:** `REQ-D5`, `REQ-SYNC-001`
- **Type:** Acceptance
- **Priority:** Critical
- **Test level:** System / Manual
- **Environment/topology:** 3 máy tính khác nhau trên cùng LAN (Server, Client A, Client B).
- **Preconditions:** CSDL được làm sạch hoặc đánh dấu rõ mốc dữ liệu trước bài test; `SKU-100` có tồn kho ban đầu $\ge 50$ (ví dụ `100`).
- **Initial data:** `SKU-100` = `100`; số phiếu của phiên test = `0`.
- **Steps:**
  1. Ngắt mạng máy Client A.
  2. Trên Client A (`Offline`), tạo liên tiếp `20` phiếu xuất kho cho `SKU-100`, mỗi phiếu số lượng `1` cái.
  3. Nối lại mạng cho Client A; ngay khi quá trình đồng bộ bắt đầu (~1 giây sau khi nối mạng), ngắt mạng A lần 1.
  4. Chờ 2 giây, nối lại mạng A, sau ~1 giây ngắt mạng A lần 2.
  5. Chờ 2 giây, nối lại mạng A, sau ~1 giây ngắt mạng A lần 3.
  6. Bật lại mạng ổn định cho Client A và chờ hàng chờ (outbox) đồng bộ hết hoàn toàn.
  7. Chạy câu truy vấn SQL đếm số phiếu xuất thuộc batch kiểm thử này trên CSDL Server và đối chiếu với UI Client A.
- **Expected result:**
  - CSDL Server có **chính xác `20` phiếu xuất** thuộc đợt kiểm thử (không thiếu phiếu nào, không có phiếu nào bị nhân đôi).
  - Tồn kho `SKU-100` giảm đúng `20` đơn vị (từ `100` xuống `80`).
  - Hàng chờ trên Client A rỗng (`0` pending) và số liệu hiển thị trên UI Client A khớp 100% với kết quả truy vấn CSDL Server.
- **Actual result:** *(Chưa chạy)*
- **Status:** `NOT_RUN`
- **Evidence:** Danh sách 20 `OperationId`, log timeline 3 lần ngắt/nối mạng, kết quả câu lệnh SQL `COUNT(*)` và kiểm tra trùng lặp trên DB Server, screenshot UI A.
- **Related bug:** None
- **Tester/date:** QA Agent / 2026-12-15
- **Notes/assumptions:** Có thể kết hợp script bật/tắt network interface (`netsh interface set interface ...`) trên Windows để canh chuẩn khoảng thời gian 1 giây khi đồng bộ.

---

### TC-D6-001 – Khởi tạo và đồng bộ toàn phần cho máy khách thứ ba (Client C) mới hoàn toàn
- **Requirement ID:** `REQ-D6`, `REQ-TOP-001`
- **Type:** Acceptance
- **Priority:** Critical
- **Test level:** System / Manual
- **Environment/topology:** 4 máy tính trên cùng LAN (Server, Client A, Client B, Client C).
- **Preconditions:** Server đang có dữ liệu danh mục và tồn kho hiện hành; Client A và Client B đang `Online` và thực hiện giao dịch liên tục.
- **Initial data:** Máy Client C chưa từng chạy ứng dụng, thư mục dữ liệu cục bộ / Local DB trống hoàn toàn.
- **Steps:**
  1. Xác minh local storage trên máy C đang trống.
  2. Khởi động ứng dụng Client C, cấu hình kết nối tới Server và thực hiện đăng nhập.
  3. Ngay trong lúc Client C đang tải dữ liệu ban đầu (full sync), thực hiện tạo phiếu bán/nhập hàng trên Client A và Client B.
  4. Chờ Client C hoàn tất quá trình tải và kiểm tra dữ liệu trên C, A, B và Server.
- **Expected result:**
  - Client C tải thành công toàn bộ danh mục mặt hàng và số liệu tồn kho mới nhất, khớp chính xác với Client A, Client B và Server.
  - Trong suốt quá trình Client C đồng bộ, Client A và Client B không bị khóa hay gián đoạn thao tác.
- **Actual result:** *(Chưa chạy)*
- **Status:** `NOT_RUN`
- **Evidence:** Ảnh/log thư mục local C trống trước khi chạy, log full sync trên Server & C, log thao tác song song của A & B, ảnh chụp màn hình so sánh số liệu A, B, C.
- **Related bug:** None
- **Tester/date:** QA Agent / 2026-12-15
- **Notes/assumptions:** Nếu danh mục ít, có thể seed trước 500–1.000 SKU để quan sát rõ trạng thái tải đồng thời với thao tác của A và B.

---

### TC-D7-001 – Độ bền hàng chờ trên đĩa khi tắt đột ngột tiến trình bằng Task Manager
- **Requirement ID:** `REQ-D7`, `REQ-SYNC-001`
- **Type:** Acceptance
- **Priority:** Critical
- **Test level:** System / Manual
- **Environment/topology:** 3 máy tính khác nhau trên cùng LAN (Server, Client A, Client B).
- **Preconditions:** Client A đang `Online`; `SKU-100` có tồn kho ban đầu `80`.
- **Initial data:** `SKU-100` = `80`; hàng chờ cục bộ trên A rỗng.
- **Steps:**
  1. Ngắt mạng máy Client A; xác nhận A chuyển sang `Offline`.
  2. Trên Client A, tạo `5` phiếu xuất kho (mỗi phiếu `1` cái `SKU-100`).
  3. Mở Windows Task Manager (hoặc dùng `taskkill /F /IM ...`) và kết thúc đột ngột (End Task) tiến trình của Client A ngay khi đang `Offline`.
  4. Khi mạng vẫn đang ngắt, mở lại ứng dụng Client A và kiểm tra danh sách hàng chờ chưa đồng bộ.
  5. Bật lại kết nối mạng cho máy Client A và chờ đồng bộ hoàn tất.
  6. Kiểm tra dữ liệu trên CSDL Server và UI Client A, Client B.
- **Expected result:**
  - Ngay sau khi mở lại Client A (trước khi nối mạng), toàn bộ `5` phiếu xuất vẫn hiển thị đầy đủ trong hàng chờ nhờ được lưu bền vững trên đĩa.
  - Sau khi nối mạng, cả `5` phiếu được gửi lên Server thành công, không thiếu, không trùng; tồn kho `SKU-100` giảm còn `75` trên Server, A và B.
- **Actual result:** *(Chưa chạy)*
- **Status:** `NOT_RUN`
- **Evidence:** File local DB/outbox trên đĩa trước khi kill, ảnh chụp Task Manager kill process, ảnh chụp UI hàng chờ của A sau khi mở lại, log đồng bộ và kết quả query DB Server.
- **Related bug:** None
- **Tester/date:** QA Agent / 2026-12-15
- **Notes/assumptions:** Hàng chờ phải được flush/commit xuống đĩa ngay tại thời điểm nhấn lưu phiếu offline, không giữ trong RAM.

---

## Phần 2: Test Case Bổ Sung (Framing, Concurrency, Crash & Boundary)

### TC-NET-001 – Xử lý TCP Sticky Packets và Fragmented Packets
- **Requirement ID:** `REQ-NET-001`
- **Type:** Integration
- **Priority:** High
- **Test level:** Integration
- **Environment/topology:** Automated Test Client ↔ TCP Server thật.
- **Preconditions:** Server đang chạy và lắng nghe kết nối TCP.
- **Initial data:** 50 thông điệp giao dịch hợp lệ.
- **Steps:**
  1. Gửi nhiều thông điệp dính liền nhau trong 1 lần gọi `Socket.Send` (sticky packets).
  2. Gửi 1 thông điệp lớn bị chia nhỏ thành từng đoạn 1–5 byte qua nhiều lần `Socket.Send` có độ trễ nhỏ (fragmented packets).
- **Expected result:** Bộ phân tách frame giải mã đủ và đúng thứ tự 100% thông điệp, không mất dữ liệu hay crash parser.
- **Actual result:** *(Chưa chạy)*
- **Status:** `NOT_RUN`
- **Evidence:** Automated test execution log.
- **Related bug:** None
- **Tester/date:** QA Agent / 2026-12-15

---

### TC-NET-002 – Chống chịu gói tin sai định dạng hoặc độ dài bất hợp lệ
- **Requirement ID:** `REQ-NET-001`
- **Type:** Negative
- **Priority:** High
- **Test level:** Integration
- **Environment/topology:** Automated Test Client ↔ TCP Server thật.
- **Preconditions:** Server đang hoạt động bình thường.
- **Initial data:** Payload rác (header length âm, header length vượt ngưỡng tối đa, hoặc JSON hỏng cú pháp).
- **Steps:**
  1. Mở kết nối TCP tới Server và gửi các gói tin lỗi nêu trên.
  2. Kiểm tra trạng thái Server và thử kết nối từ một Client hợp lệ khác ngay sau đó.
- **Expected result:** Server từ chối gói tin lỗi, ghi log cảnh báo và đóng kết nối client vi phạm an toàn; tiến trình Server không bị crash và vẫn phục vụ các client khác bình thường.
- **Actual result:** *(Chưa chạy)*
- **Status:** `NOT_RUN`
- **Evidence:** Server error log & automated test assertion.
- **Related bug:** None
- **Tester/date:** QA Agent / 2026-12-15

---

### TC-PERSIST-001 – Idempotency khi mất gói ACK sau khi Server đã commit
- **Requirement ID:** `REQ-SYNC-001`
- **Type:** Persistence
- **Priority:** Critical
- **Test level:** Integration
- **Environment/topology:** Test Client ↔ TCP Server thật + CSDL test thật.
- **Preconditions:** `SKU-100` có tồn kho = `50`.
- **Initial data:** `SKU-100` = `50`, 1 giao dịch bán `2` sản phẩm có `OperationId = OP-TEST-999`.
- **Steps:**
  1. Gửi giao dịch `OP-TEST-999` tới Server và xác nhận Server đã commit giao dịch vào CSDL (tồn còn `48`), nhưng mô phỏng ngắt kết nối trước khi Client nhận được ACK.
  2. Client kết nối lại và gửi lại (retry) chính giao dịch `OP-TEST-999` đó.
- **Expected result:** Server nhận diện `OP-TEST-999` đã tồn tại trong bảng lịch sử/dedupe, trả về phản hồi thành công (ACK) cho Client và **tồn kho vẫn giữ nguyên ở `48`** (không trừ lần thứ 2).
- **Actual result:** *(Chưa chạy)*
- **Status:** `NOT_RUN`
- **Evidence:** Kết quả truy vấn CSDL kiểm tra số lượng bản ghi `OP-TEST-999` và tồn kho `SKU-100`.
- **Related bug:** None
- **Tester/date:** QA Agent / 2026-12-15

---

### TC-CONC-001 – Gửi trùng đồng thời cùng một OperationId
- **Requirement ID:** `REQ-SYNC-001`
- **Type:** Concurrency
- **Priority:** High
- **Test level:** Integration
- **Environment/topology:** Nhiều luồng gửi đồng thời ↔ TCP Server thật + CSDL test thật.
- **Preconditions:** `SKU-100` có tồn kho = `50`.
- **Initial data:** `OperationId = OP-CONC-001` (bán `5` cái).
- **Steps:**
  1. Kích hoạt 5 kết nối TCP gửi đồng thời gói tin chứa cùng `OperationId = OP-CONC-001` tới Server tại cùng thời điểm.
- **Expected result:** Nhờ ràng buộc `UNIQUE` trên CSDL và transaction isolation, chỉ duy nhất 1 giao dịch làm thay đổi tồn kho (tồn cuối = `45`), 4 yêu cầu còn lại nhận phản hồi idempotent mà không làm sai lệch số liệu.
- **Actual result:** *(Chưa chạy)*
- **Status:** `NOT_RUN`
- **Evidence:** Kết quả truy vấn DB và log xử lý đồng thời.
- **Related bug:** None
- **Tester/date:** QA Agent / 2026-12-15

---

### TC-NEG-001 – Server tắt đột ngột khi Client đang Online
- **Requirement ID:** `REQ-D2`, `REQ-BIZ-001`
- **Type:** Negative
- **Priority:** High
- **Test level:** System / Manual
- **Environment/topology:** Máy Server + Máy Client A.
- **Preconditions:** Client A đang kết nối `Online` với Server.
- **Initial data:** `SKU-100` = `50`.
- **Steps:**
  1. Dừng tiến trình Server đột ngột.
  2. Đo thời gian Client A chuyển sang trạng thái `Offline`, thực hiện 1 giao dịch offline trên A.
  3. Khởi động lại Server và quan sát khả năng tự động kết nối lại của Client A.
- **Expected result:** Client A phát hiện mất kết nối trong $\le 5$ giây, cho phép bán hàng offline, và tự động reconnect + đồng bộ phiếu khi Server hoạt động trở lại.
- **Actual result:** *(Chưa chạy)*
- **Status:** `NOT_RUN`
- **Evidence:** Log timestamp Client A & Server.
- **Related bug:** None
- **Tester/date:** QA Agent / 2026-12-15

---

### TC-BOUND-001 – Kiểm thử biên: Bán hàng offline khi tồn kho bằng 0 hoặc vượt tồn hiện tại
- **Requirement ID:** `REQ-BIZ-001`
- **Type:** Boundary
- **Priority:** Medium
- **Test level:** Functional
- **Environment/topology:** Client A đang `Offline`.
- **Preconditions:** `SKU-100` có tồn kho cục bộ = `0` (hoặc `2`).
- **Initial data:** `SKU-100` = `2`.
- **Steps:**
  1. Trên Client A (`Offline`), thử tạo phiếu bán `5` sản phẩm `SKU-100` (vượt tồn cục bộ `2`).
- **Expected result:** Hệ thống thực thi đúng quy tắc nghiệp vụ mà nhóm công bố trong `docs/ASSUMPTIONS.md` (chặn bán âm kho tại UI hoặc cho phép bán âm và cảnh báo khi đồng bộ).
- **Actual result:** *(Chưa chạy)*
- **Status:** `NOT_RUN`
- **Evidence:** Screenshot thông báo/kết quả trên UI Client A.
- **Related bug:** None
- **Tester/date:** QA Agent / 2026-12-15
- **Notes/assumptions:** `ASSUMPTION/Policy test` – quy tắc bán vượt tồn không quy định cứng trong PDF gốc, cần đối chiếu với đặc tả của nhóm.