# WORK LOG — Thành viên 1

Quy ước: `IN_PROGRESS` trước khi làm; sau mỗi phần ghi file đổi, build/test đã chạy thật, kết quả, bug còn lại, bước tiếp.

## 2026-12-15 — Phiên 2: Cập nhật thiết kế v0.2.0-DRAFT theo quyết định nhóm & review

### T7 — Đồng bộ quyết định đã chốt & chuẩn hóa hợp đồng giao thức (B1, B2) — DONE
* Đọc: `QUYET_DINH_KY_THUAT_CHUNG_LAB6_DE_A.md`, `REVIEW_THANH_VIEN_1_LAB6_DE_A.md`, `XAC_NHAN_QUYET_DINH_REVIEW_AGENT_LAB6_DE_A.md`.
* Cập nhật `docs/INTEGRATION_CONTRACT.md` lên `0.2.0-DRAFT`:
  * Chốt `D-DB-1` (PostgreSQL 16), `D-OPEN-1` (cho phép tồn âm + cảnh báo `NEGATIVE_STOCK_WARNING`), `D-OPEN-2` (2 lựa chọn `KEEP_SERVER` / `KEEP_LOCAL`, bỏ `CUSTOM`), `D-OPEN-3` (snapshot D6 và change feed bao gồm cả `PRODUCT` và `DOCUMENT`).
  * Giữ nguyên wire envelope `{ v, type, id, replyTo, ok, payload, error }` và thêm bảng ánh xạ thuật ngữ khái niệm.
* Cập nhật `src/Inventory.Contracts/ProtocolConstants.cs` và tạo mới `src/Inventory.Contracts/ProtocolDtos.cs`.
* Tạo mới `docs/ASSUMPTIONS.md` và `docs/LOCAL_STORAGE.md` (đặc tả SQLite outbox bền vững cho Thành viên 2).

### T8 — Cập nhật Schema, Migration 002 & SQL Logic Smoke Tests (B2, B3, B4, B5, B6) — DONE
* Giữ nguyên `001_initial_schema.sql` (không sửa ngược migration cũ); tạo mới `src/Inventory.Server/Db/Migrations/002_v0_2_contract_and_ledger_fixes.sql`.
* Cập nhật `docs/DATABASE_SCHEMA.md` lên `0.2.0-DRAFT`.
* Sửa `src/Inventory.Server/Db/Tests/emulate_apply_sale.sql`, `smoke_d3_d5.sql` và `smoke_concurrent_same_op.sh`:
  * Kiểm thử `payload_hash` (`OPERATION_ID_REUSED` khi khác payload, replay nguyên văn `result_json` khi trùng payload).
  * Dùng nghiệp vụ `STOCK_ADJUST` thật cho bước chuẩn bị D1/D3 (không `UPDATE` trực tiếp).
  * Bổ sung test tồn âm `NEGATIVE_STOCK_WARNING`, test constraint `inventory_movement`, test `change_log` cho `PRODUCT` + `DOCUMENT`.
  * Ghi rõ phạm vi SQL logic smoke test (chạy trong transaction `ROLLBACK`) tách biệt với integration test TCP thật.
* **Trạng thái chạy thử phiên 2:** `NOT_RUN` (môi trường sandbox hiện tại không có `dotnet` SDK và `postgresql` server; người dùng chạy lại bằng các lệnh trong `AI_HANDOFF_MEMBER1.md` §6).

---

## 2026-12-15 — Phiên 1: Thiết kế contract + schema

### T1 — Đọc tài liệu đầu vào — DONE
* Đọc: `PROMPT_THANH_VIEN_1_SERVER_DB_TCP.md`, `requirements_traceability_matrix_lab_6_a.md`, `test_plan_lab_6_a.md`, `test_cases_lab_6_a.md`.
* Môi trường sandbox phiên 1: `dotnet-sdk-8.0` (8.0.134) và `postgresql` 16.

### T2 — Migration SQL — DONE
* Tạo: `src/Inventory.Server/Db/Migrations/001_initial_schema.sql`, `Db/Seed/dev_seed.sql`, `Db/Verification/verify_queries.sql`, `Db/Tests/{emulate_apply_sale.sql,smoke_d3_d5.sql,smoke_concurrent_same_op.sh}`.
* Chạy ở phiên 1: migration 001 + seed OK; `smoke_d3_d5.sql` PASS; `smoke_concurrent_same_op.sh` PASS.

### T3 — Integration Contract — DONE (DRAFT 0.1.0)
* Tạo `docs/INTEGRATION_CONTRACT.md` (16 mục). 29/29 khối JSON parse hợp lệ.

### T4 — DATABASE_SCHEMA.md — DONE (DRAFT 0.1.0)
* Tạo `docs/DATABASE_SCHEMA.md`.

### T5 — Cấu trúc project .NET 8 — DONE (skeleton)
* Tạo: `InventoryOffline.sln`, `src/Inventory.Contracts/ProtocolConstants.cs`, `src/Inventory.Server/{Program.cs,appsettings.json,Net|Protocol|Services|Data|Broadcast|Config/README.md}`, `.gitignore`, `README.md`.
* Build ở phiên 1: `dotnet build` → Build succeeded (0 warning, 0 error).

### T6 — Handoff/Changelog — DONE
* Tạo `docs/AI_HANDOFF_MEMBER1.md`, `docs/CHANGELOG.md`, `docs/WORK_LOG.md`.


## 2026-12-15 — Phiên 3: Sửa khả năng mở/build và test SQL

### R1 — Khôi phục project build metadata — DONE (static)
* Khôi phục `InventoryOffline.sln`, `Inventory.Contracts.csproj`, tạo `Inventory.Server.csproj` và `.gitignore` vào ZIP v0.2.
* Sửa `Program.cs` từ `ProtocolInfo` sang `ProtocolConstants`; thêm thông báo trung thực rằng TCP server chưa triển khai.
* Thêm `FrameHeaderBytes`, `HelloTimeoutMs`.

### R2 — Ledger integrity — DONE (migration authored; NOT_RUN)
* Tạo migration `003_ledger_exact_payload_constraints.sql` để yêu cầu movement khớp `document_line.quantity_delta`, document, operation và branch.

### R3 — SQL smoke tests — DONE (authored; NOT_RUN)
* Helper tính SHA-256 trên canonical `{type, body}`; đồng nhất DocumentId khi retry; kiểm tra payload mismatch, replay, DOCUMENT feed và ledger mismatch.
* Concurrent test script dùng document id và payload ổn định.

### R4 — Tài liệu và script Windows — DONE (static)
* Đồng bộ hành vi dataEpoch giữa contract/local storage; thêm PowerShell scripts build và SQL logic smoke.

### Kiểm chứng trong phiên này
* `dotnet` và `psql` không có trong môi trường hiện tại nên **không chạy được build/migration/test**.
* XML project, JSON appsettings, 32 JSON examples trong Contract, shell syntax, đường dẫn solution/project và ZIP integrity được kiểm tra tĩnh.
* TCP Server, Npgsql, Client WinForms và D1–D7 end-to-end vẫn NOT_STARTED.
