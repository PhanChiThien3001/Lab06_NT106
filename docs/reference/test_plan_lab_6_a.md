# KẾ HOẠCH KIỂM THỬ (TEST PLAN) – LAB 6 ĐỀ A: KHO HÀNG NGOẠI TUYẾN

## 1. Mục tiêu & Phạm vi
- **Nguồn chuẩn:** Đề bài gốc `DeA - LTMCB.pdf`.
- **Mục tiêu:** Đảm bảo ứng dụng WinForms Client (.NET) và TCP Server kết nối CSDL thật đạt 100% tính toàn vẹn dữ liệu ngoại tuyến (offline-first) và vượt qua 7 kịch bản nghiệm thu bắt buộc (`D1`–`D7`) trên mạng LAN nhiều máy tính.
- **Ràng buộc kỹ thuật bắt buộc kiểm chứng:**
  - Client: C# .NET Desktop dùng Windows Forms.
  - Server: Kết nối CSDL thật (không dùng in-memory mock DB khi nghiệm thu).
  - Tầng mạng: Tự viết trực tiếp trên TCP Socket (cấm SignalR, gRPC, WebSocket có sẵn hoặc thư viện RPC sinh mã).
  - Hạ tầng demo: Server và các Client chạy trên các máy tính vật lý/ảo tách biệt trong cùng mạng LAN (tối thiểu 2 client chạy đồng thời).
  - Quản lý mã nguồn: 1 Git repository chung có lịch sử commit của tất cả thành viên.

## 2. Chiến lược & Phân tầng Kiểm thử
1. **Unit Tests (`Warehouse.UnitTests`):**
   - Kiểm thử logic tính toán tồn kho theo delta (cộng/trừ), thuật toán phát hiện xung đột (version/vector), máy trạng thái kết nối (`Online` / `Offline` / `Syncing`), và bộ tách gói tin TCP (length-prefixed framing).
2. **Integration Tests (`Warehouse.IntegrationTests`):**
   - Khởi chạy TCP Server thật kết nối CSDL test thật (`Warehouse_Test`).
   - Mô phỏng các điều kiện mạng lỗi: sticky packets, fragmented packets, ngắt socket giữa frame, mất gói ACK sau khi Server đã commit, và gửi trùng `OperationId` đồng thời.
3. **System / Manual LAN Tests:**
   - Triển khai trên tối thiểu 3–4 máy tính khác nhau trong cùng dải mạng LAN (`Server`, `Client A`, `Client B`, `Client C`) để thực hiện ngắt card mạng vật lý và kết thúc tiến trình đột ngột bằng Task Manager.

## 3. Quản lý Môi trường & Cô lập Dữ liệu
- **Môi trường phát triển / tự động hóa:** Sử dụng CSDL test riêng biệt (`Warehouse_Test`), tuyệt đối không dùng chung dữ liệu phát triển của Developer.
- **Môi trường nghiệm thu (LAN):**
  - `Node-Server`: Chạy TCP Server + RDBMS thật.
  - `Node-Client-A`, `Node-Client-B`, `Node-Client-C`: Các máy Windows độc lập chạy WinForms Client, mỗi máy sở hữu cơ sở dữ liệu/hàng chờ cục bộ (outbox) trên ổ đĩa riêng.
- **Cô lập dữ liệu kiểm thử:** Trước các bài kiểm thử đếm số lượng giao dịch (`D5`, `D7`), CSDL phải được reset về trạng thái sạch hoặc gắn mã nhận diện đợt kiểm thử (`BatchId` / `TestRunId`) để đảm bảo câu lệnh SQL đếm phiếu chính xác tuyệt đối.

## 4. Tiêu chí Vào / Ra (Entry & Exit Criteria)
- **Entry Criteria (Điều kiện bắt đầu test):**
  - Developer bàn giao tài liệu kiến trúc (`docs/ARCHITECTURE.md`), các giả định nghiệp vụ (`docs/ASSUMPTIONS.md`), schema CSDL và mã nguồn biên dịch thành công.
- **Exit Criteria (Điều kiện nghiệm thu):**
  - Không còn bất kỳ lỗi mức độ `P0` hoặc `P1` nào đang mở trong `BUG_LOG.md`.
  - 100% kịch bản từ `TC-D1-001` đến `TC-D7-001` đạt trạng thái `PASS` trên topology nhiều máy thật với đầy đủ bằng chứng (timestamp log, kết quả truy vấn SQL trực tiếp trên DB, ảnh chụp UI).