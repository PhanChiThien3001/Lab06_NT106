# DEMO RUNBOOK — D1–D7 (đa máy, cùng LAN)

## 0. Chuẩn bị (trước giờ demo)
1. Máy: **Server** (PostgreSQL 16 + TCP Server), **A**, **B**, **C** (WinForms). Cùng subnet; chạy `ipconfig` mỗi máy, lưu vào evidence. Không chạy tất cả trên 1 máy.
2. Đồng bộ giờ (`w32tm /resync`) hoặc ghi độ lệch. Mở đồng hồ ms (hoặc quay video có đồng hồ).
3. Firewall Server cho phép cổng TCP của server. Cấu hình connection string qua biến môi trường, **không commit password**.
4. Reset/seed DB demo **do owner phụ trách** (QA chỉ reset `inventory_test`): SKU-100, tên gốc "But bi", tồn 50, ≥2 chi nhánh. Với D6 seed thêm 500–1000 SKU.
5. Tên adapter: `Get-NetAdapter`. Script cần PowerShell **Admin**. Nếu không có quyền: rút cáp / bật Airplane mode / tắt Wi-Fi bằng tay (cũng hợp lệ theo đề) hoặc dùng `fault_proxy.py` (client trỏ vào proxy).
6. Mỗi TC: `.\collect_evidence.ps1 -Tc TC-Dx-001 -Repo <repo>` để lưu host/commit/ipconfig vào `evidence/TC-Dx-001/`.

## 1. Thứ tự và thao tác
| D | Thao tác | Số liệu phải thấy | Evidence cần thu |
|---|---|---|---|
| D1 | A,B Online. A sửa SKU-100 50→45. Không bấm Refresh trên B | B=45 ≤2 s; cả hai Online | Video 2 máy có đồng hồ; log Server broadcast; `SELECT` tồn |
| D2 | Tắt adapter A (`offline_timer.ps1 -Action down`), không chạm UI | A Offline ≤5 s; A vẫn sửa/bán; B bình thường | T0 từ script, thời điểm UI Offline, screenshot |
| D3 | (tồn 45) A Offline bán 5; B bán 3; bật mạng A | A=B=DB=**37**; 2 phiếu | `verify_d3.sql`, UI A/B, danh sách OperationId |
| D4 | Seed tên "But bi". A Offline đổi "But bi xanh"; B đổi "But bi xanh Thien Long"; nối A | Hộp thoại conflict, chọn được; audit | Screenshot hộp thoại, `verify_d4.sql` |
| D5 | Reset DB, SKU-100=100. A Offline tạo 20 phiếu ×1. Nối mạng, ngắt sau ~1 s, ×3 (`flap_adapter.ps1 -UpMs 1000 -DownMs 2000 -Cycles 3`), rồi nối ổn định | DB đúng **20** phiếu; tồn 80; outbox A=0; UI A khớp | `flap_log.csv`, `verify_d5.sql`, screenshot UI A |
| D6 | C chưa chạy, local trống. Đăng nhập; trong lúc tải A/B tạo phiếu | C khớp A/B/DB; A/B không đứng | Ảnh thư mục local C trống, `verify_d6.sql`, so sánh UI |
| D7 | (SKU-100=80) A Offline tạo 5 phiếu. Task Manager → End Task. Mở lại A (vẫn Offline) → xem hàng chờ → nối mạng | Hàng chờ 5 phiếu sau mở lại; DB đúng **5**, không trùng; tồn 75 | Copy file local DB/outbox trước & sau kill, ảnh Task Manager, `verify_d7.sql` |

Chạy SQL: `psql -h <server> -U qa_test -d inventory_test -f tools/DemoAndFaultTools/sql/verify_dX.sql` (demo cuối: dùng DB demo ở chế độ **chỉ đọc** do owner cung cấp).

## 2. Mất ACK / idempotency (bổ sung)
`python fault_proxy.py --listen 0.0.0.0:6000 --target <server>:5000 --drop-s2c` → client trỏ vào :6000, gửi phiếu, thấy lỗi ACK; chạy lại không `--drop-s2c`, retry cùng OperationId → `verify_idempotency.sql -v op=<id>` phải ra 1 phiếu.

## 3. Câu hỏi vấn đáp cần chuẩn bị (F3)
- Vì sao ra 37? (gửi **delta** + OperationId, server áp dụng lên giá trị hiện tại; không gửi số tồn tuyệt đối)
- Server commit rồi mất ACK thì sao? (retry cùng OperationId, unique constraint, trả kết quả cũ)
- Vì sao outbox phải trên đĩa? (kill process vẫn giữ)
- Conflict đổi tên: ai thắng? (không ai tự động; version check, người dùng chọn, có audit)

## 4. Sau demo
Điền `test_status.csv`, `TEST_REPORT.md`; chỉ PASS khi có evidence. Bảng phân công nộp sau buổi demo (đề nêu không sửa được sau đó).
