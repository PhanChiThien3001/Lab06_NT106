# REQUIREMENTS REVIEW & TRACEABILITY — LAB 6 ĐỀ A

Nguồn chuẩn: `DeA - LTMCB.pdf` (đề giảng viên). Quyết định nhóm (PostgreSQL 16, tồn âm cảnh báo, conflict do người dùng chọn, snapshot có phiếu) là **quyết định thiết kế của nhóm**, không phải câu chữ của giảng viên — test phân biệt rõ hai loại.

Hai hệ ID cùng tồn tại: `RQ-*` (theo prompt QA) và `REQ-*` (RTM cũ). Bảng dưới ánh xạ cả hai.

| RQ | REQ cũ | Yêu cầu (nguồn) | Tiêu chí đo | Test Case |
|---|---|---|---|---|
| RQ-ENV-01 | REQ-ARCH-001 | Client là desktop C# .NET WinForms (PDF: Máy khách) | csproj WinForms; không Web/WPF/MAUI/Console | TC-ARCH-001, TC-UI-001 |
| RQ-SRV-01 | REQ-ARCH-002 | Server tự chọn ngôn ngữ, nối CSDL thật (PDF: Máy chủ) | Dữ liệu nằm trong PostgreSQL thật; không in-memory | TC-ARCH-002, TC-SEC-002 |
| RQ-NET-01 | REQ-NET-001 | Tự viết trên TCP socket; cấm SignalR/gRPC/WebSocket/RPC codegen (PDF: Tầng mạng) | Quét mã không có công nghệ cấm; framing tự viết | TC-NET-001..006, TC-NEG-001 |
| RQ-DEMO-01 | REQ-TOP-001 | Server & client khác máy, cùng mạng; ≥2 client đồng thời | Ghi hostname/IP, cùng subnet | TC-TOP-001, mọi TC-Dx |
| RQ-GIT-01 | REQ-GIT-001 | Git, có commit của mọi thành viên | `git shortlog` đủ người | TC-AUDIT-001 |
| (nghiệp vụ) | REQ-BIZ-001 | Nhập hàng, bán hàng, xem tồn; bán được khi mất mạng | Giao dịch offline không bị chặn | TC-BIZ-001, TC-D2-001, TC-BOUND-001..003 |
| (toàn vẹn) | REQ-SYNC-001 | Khớp sau khi có mạng: không mất, không nhân đôi, không ghi đè lặng lẽ | OperationId idempotent, delta, conflict | TC-PERSIST-001..003, TC-IDEMP-001, TC-CONC-001..005, TC-QUEUE-001..004 |
| RQ-D1 | REQ-D1 | A sửa SKU-100 50→45; B tự hiện 45 ≤2 s, không refresh; cả hai Online | ≤2.0 s | TC-D1-001, TC-UI-001 |
| RQ-D2 | REQ-D2 | Ngắt mạng A, không thao tác; A Offline ≤5 s; A vẫn sửa được; B bình thường | ≤5.0 s | TC-D2-001, TC-NET-006, TC-NEG-001 |
| RQ-D3 | REQ-D3 | 45; A offline bán 5; B bán 3; A nối lại → 37 trên A, B, DB | =37 (không 40/42) | TC-D3-001, TC-CONC-002, TC-PERSIST-001 |
| RQ-D4 | REQ-D4 | Hai bên đổi tên khác nhau → phát hiện conflict, hộp thoại hoặc luật công bố + ghi vết; không im lặng | Có conflict + audit | TC-D4-001, TC-D4-002, TC-CONC-003 |
| RQ-D5 | REQ-D5 | 20 phiếu offline; nối, ngắt ~1 s, lặp 3 lần → đúng 20 phiếu; UI A khớp DB | COUNT=20, OperationId unique | TC-D5-001, TC-PERSIST-002 |
| RQ-D6 | REQ-D6 | C mới, local trống, đăng nhập → tải đủ, khớp A/B; A/B dùng được lúc đó | C = A = B = DB | TC-D6-001, TC-D6-002, TC-CONC-005 |
| RQ-D7 | REQ-D7 | A offline 5 phiếu, kill Task Manager, mở lại, nối → 5 phiếu còn trên đĩa và gửi đủ | outbox trên đĩa; DB = 5 | TC-D7-001, TC-QUEUE-001 |
| (bổ sung) | — | Robustness/bảo mật cơ bản | Không secret trong Git/log; client không chạm DB | TC-SEC-001, TC-SEC-002 |
| (bổ sung) | — | Hồi quy trước demo | D1–D7 PASS trên build cuối | TC-REG-001 |

## Ghi chú ánh xạ & tài liệu còn thiếu
- Mọi requirement có ≥1 test case (kiểm tra bằng `tools/gen_test_cases.py` → `TEST_CASES.md`).
- **Chưa nhận** `INTEGRATION_CONTRACT.md`, `DATABASE_SCHEMA.md`, `LOCAL_STORAGE.md`, `ASSUMPTIONS.md`, `ARCHITECTURE.md`. Payload message và tên bảng/cột trong SQL & test đang là **giả định có gắn nhãn** (xem BUG_LOG DOC-06).
- PDF nêu rõ F3 phải giải thích D3 tại chỗ: đã đưa vào runbook (câu hỏi vấn đáp).
