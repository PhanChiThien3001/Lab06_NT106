# CHANGELOG

## [0.2.1-DRAFT] — 2026-12-15 (repair package)
### Fixed
* Restored `InventoryOffline.sln`, `Inventory.Contracts.csproj`, `Inventory.Server.csproj` and `.gitignore` so the ZIP has build metadata.
* Fixed `Program.cs` to use `ProtocolConstants` rather than the removed `ProtocolInfo` API. Added explicit output that the TCP Server is still a skeleton.
* Added `FrameHeaderBytes` and `HelloTimeoutMs` constants.
* Added migration `003_ledger_exact_payload_constraints.sql` to enforce matching movement delta, document, operation and branch.
* Reworked SQL test helper to calculate SHA-256 over canonical operation type/body, use stable identifiers for retries, compare payload mismatch, and assert DOCUMENT feed coverage.
* Clarified `dataEpoch` bootstrap behavior: clear authoritative cache (products/documents/lines), preserve outbox, and reconstruct pending local documents from outbox after bootstrap.
* Added PowerShell build/database test scripts and a native PowerShell concurrent same-OperationId test.
### Validation
* Static checks only in this environment: project XML and JSON parse, solution/project references present, ZIP integrity checked.
* `dotnet build` and PostgreSQL migration/smoke execution were not run because `dotnet` and `psql` are unavailable here.

## [0.2.0-DRAFT] — 2026-12-15 (Thành viên 1)
### Changed
* **Chốt các quyết định kỹ thuật chung (`D-DB-1`, `D-OPEN-1`, `D-OPEN-2`, `D-OPEN-3`):**
  * `D-DB-1`: Chốt **PostgreSQL 16** làm Central Database; gỡ toàn bộ trạng thái `[CHỜ]` khỏi Contract, Schema, Handoff và README.
  * `D-OPEN-1`: Server chấp nhận phiếu bán hợp lệ ngay cả khi làm tồn kho âm và trả cảnh báo chuẩn hóa **`NEGATIVE_STOCK_WARNING`** trong `warnings[]` (ghi `audit_log` event `NEGATIVE_STOCK`). Loại bỏ cờ chặn `Inventory:AllowNegativeStock=false`.
  * `D-OPEN-2`: Xung đột đổi tên sản phẩm (`PRODUCT_RENAME`) bắt buộc người dùng chọn, v1 chỉ hỗ trợ **2 lựa chọn**: `KEEP_SERVER` và `KEEP_LOCAL` (loại bỏ `CUSTOM`). `KEEP_LOCAL` kiểm tra lại `metaVersion` trước khi commit; nếu lệch thì refresh conflict và ghi `CONFLICT_REFRESHED`.
  * `D-OPEN-3`: Snapshot bootstrap D6 (`snapshot.begin` / `snapshot.page`) và change feed (`evt.changes` / `sync.pull`) mở rộng để bao gồm cả **`PRODUCT`** và lịch sử phiếu đã commit **`DOCUMENT`** (kèm chi tiết `lines`).
* **Chuẩn hóa wire format & DTO (`Inventory.Contracts`):**
  * Giữ nguyên wire envelope duy nhất `{ v, type, id, replyTo, ok, payload, error }` kèm bảng ánh xạ thuật ngữ khái niệm sang wire field.
  * Bổ sung `ProtocolDtos.cs` (`WireEnvelope`, `ProductStateDto`, `DocumentStateDto`, `DocumentLineDto`, `OperationResultDto`, `ConflictInfoDto`, `OperationWarningDto`, `OperationRejectDto`) vào `Inventory.Contracts`.
* **Siết chặt Schema, Migration & SQL Logic Smoke Tests:**
  * Thêm migration `002_v0_2_contract_and_ledger_fixes.sql`: bỏ `CUSTOM` khỏi `conflict_log`; mở rộng `change_log` hỗ trợ `entity_type IN ('PRODUCT', 'DOCUMENT')` với `entity_id text`; bổ sung composite `UNIQUE` và `FOREIGN KEY` trên `inventory_movement` để đảm bảo `OPENING` có `(document_id, line_id)` cùng NULL, còn `SALE`/`RECEIPT`/`ADJUSTMENT` có cả hai NOT NULL và khớp đúng `(line_id, document_id, product_id, movement_type)`.
  * Cập nhật `emulate_apply_sale.sql` và `smoke_d3_d5.sql`: kiểm thử đối chiếu `payload_hash` (`OPERATION_ID_REUSED` khi khác payload, replay nguyên văn `result_json` khi trùng payload), dùng nghiệp vụ `STOCK_ADJUST` thật cho D1/D3, test tồn âm `NEGATIVE_STOCK_WARNING`, test constraint `inventory_movement` và phân biệt rõ SQL logic smoke test (rollback) với integration test TCP thật.
### Added
* `docs/ASSUMPTIONS.md`: Tài liệu hóa các giả định thiết kế và quyết định đã chốt của nhóm cho QA và bảo vệ đồ án.
* `docs/LOCAL_STORAGE.md`: Đặc tả SQLite local storage, WAL mode, durable outbox (`local_outbox`) và chống đếm đôi `originOperationId` cho Thành viên 2.

## [0.1.0-DRAFT] — 2026-12-15 (Thành viên 1)
### Added
* `docs/INTEGRATION_CONTRACT.md` v0.1.0-DRAFT (protocol v1): framing, envelope, session/heartbeat, operations, ACK/NACK, conflict, push/pull/bootstrap, mã lỗi, nghĩa vụ client, gợi ý test.
* `docs/DATABASE_SCHEMA.md` v0.1.0-DRAFT và migration `001_initial_schema.sql`, seed dev, truy vấn đối soát, smoke test SQL.
* Solution .NET 8: `Inventory.Contracts` (hằng số giao thức), `Inventory.Server` (skeleton).
### Ghi chú
* Contract CHƯA đóng băng v1.0. Chờ Thành viên 2 và Thành viên 3 review bản `0.2.0-DRAFT` trước khi đóng băng.
