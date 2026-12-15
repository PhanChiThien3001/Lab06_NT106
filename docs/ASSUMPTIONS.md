# ASSUMPTIONS & ARCHITECTURAL DECISIONS — Lab 6 Đề A

Tài liệu ghi nhận các giả định thiết kế và quyết định đã chốt của nhóm để giải quyết các tình huống không quy định chi tiết trong đề bài gốc (`DeA - LTMCB.pdf`), phục vụ đối chiếu cho QA (Thành viên 3) và bảo vệ đồ án.

| Mã | Chủ đề | Quyết định chính thức | Lý do & Bảo đảm |
|---|---|---|---|
| **D-DB-1** | Hệ quản trị CSDL trung tâm | **PostgreSQL 16** | Hỗ trợ `FOR UPDATE`, `ON CONFLICT`, `jsonb`, khóa giao dịch nguyên tử; cô lập hoàn toàn giữa `inventory_dev`, `inventory_test`, `inventory_demo`. |
| **D-OPEN-1** | Chính sách tồn kho âm | **Chấp nhận giao dịch bán làm tồn âm và trả cảnh báo `NEGATIVE_STOCK_WARNING`** | Phiếu bán offline đã phát sinh thực tế tại chi nhánh; không được âm thầm từ chối gây mất doanh thu/phiếu. Server lưu sổ cái và cảnh báo rõ cho UI. |
| **D-OPEN-2** | Xung đột đổi tên sản phẩm (D4) | **Optimistic Concurrency (`metaVersion`) + Hộp thoại 2 lựa chọn (`KEEP_SERVER`, `KEEP_LOCAL`)** | Không dùng Last-Write-Wins im lặng. V1 chỉ có 2 lựa chọn (không có `CUSTOM`). Nếu `KEEP_LOCAL` gặp `metaVersion` mới hơn, Server trả lại `CONFLICT` (refresh) để người dùng quyết định lại. Mọi bước ghi `conflict_log` và `audit_log`. |
| **D-OPEN-3** | Phạm vi Snapshot D6 | **Bao gồm cả Danh mục/Tồn kho (`PRODUCT`) và Toàn bộ Lịch sử phiếu đã commit (`DOCUMENT` + `lines`)** | Máy khách C mới tham gia có đầy đủ số liệu tồn và lịch sử chứng từ như A, B. Phân trang keyset không khóa bảng, kết hợp `snapshotSeq` + `sync.pull` để không mất hay trùng dữ liệu phát sinh trong lúc tải. |
| **D-NET-1** | Wire Envelope & Framing | **4-byte Big-Endian Length + UTF-8 JSON `{v, type, id, replyTo, ok, payload, error}`** | Tự triển khai trên TCP Socket thuần; tách biệt `id` (RequestId) với `operationId` (Business Idempotency Key). |
| **D-SEC-1** | Xác thực trong mạng LAN demo | **Tài khoản gắn 1 chi nhánh, mật khẩu băm PBKDF2 trong DB** | Trên đường truyền TCP LAN phòng lab dùng bản rõ (không TLS) dưới giả định mạng lab cô lập; ghi nhận giới hạn bảo mật trong báo cáo và có thể nâng cấp `SslStream` nếu cần. |
