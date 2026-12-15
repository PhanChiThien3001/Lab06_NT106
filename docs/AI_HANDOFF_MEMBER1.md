# AI HANDOFF — Thành viên 1 (Backend / Server / DB / TCP)

> Cập nhật liên tục. Người/AI kế tiếp đọc file này TRƯỚC khi làm gì.
> **Cập nhật lần cuối:** 2026-12-15 — kết thúc phiên 3 (repair package `v0.2.1-DRAFT`; build/SQL NOT_RUN trong môi trường hiện tại).

## 1. Trạng thái hiện tại
| Hạng mục | Trạng thái |
|---|---|
| `docs/INTEGRATION_CONTRACT.md` | **DONE (`0.2.1-DRAFT`)** — đã chốt các quyết định nhóm; chờ TV2/TV3 review để đóng băng `FROZEN v1.0` |
| `docs/DATABASE_SCHEMA.md` + migrations `001`–`003` | **DONE (DRAFT 0.2.1)** — migration 001 từng chạy ở phiên 1; migration 002/003 `NOT_RUN` trong các phiên cập nhật |
| `docs/ASSUMPTIONS.md` & `docs/LOCAL_STORAGE.md` | **DONE (DRAFT 0.2.1)** — đặc tả giả định nhóm & SQLite outbox cho TV2 |
| `Inventory.Contracts` (`ProtocolConstants.cs`, `ProtocolDtos.cs`) | **DONE (DRAFT 0.2.1)** — build sau cập nhật chưa chạy trong môi trường không có dotnet |
| `Inventory.Server` (TCP / framing / dispatcher / services) | **NOT_STARTED** (Program.cs chỉ in trạng thái skeleton; chưa có TCP Listener hay xử lý nghiệp vụ) |
| Unit/integration test | **NOT_STARTED** (TV3 sở hữu test project; tích hợp sau khi có Server code) |

## 2. Phân biệt kết quả đã kiểm chứng THẬT vs `NOT_RUN`
* **Đã chạy thật ở Phiên 1 (trên PostgreSQL 16 + .NET 8 SDK):**
  * `001_initial_schema.sql` + `dev_seed.sql` chạy sạch (`ON_ERROR_STOP`).
  * `dotnet build InventoryOffline.sln` (bản `0.1.0`) → 0 warning, 0 error.
  * SQL smoke test bản `0.1.0` PASS.
* **Chưa chạy (`NOT_RUN` / `BLOCKED` do môi trường Phiên 2 không có `dotnet` và `psql`):**
  * `dotnet build InventoryOffline.sln` sau khi thêm `ProtocolDtos.cs` và sửa `ProtocolConstants.cs`.
  * Chạy migrations `002`/`003` và chạy lại `smoke_d3_d5.sql` + `smoke_concurrent_same_op.sh`/`.ps1` bản `0.2.1-DRAFT`.
  * Toàn bộ luồng qua TCP Socket, đa máy, D1–D7 end-to-end (chưa triển khai Server code).

## 3. Các quyết định đã ĐÃ CHỐT (không còn `[CHỜ]`)
* **D-DB-1:** **PostgreSQL 16** là Central Database duy nhất (`inventory_dev`, `inventory_test`, `inventory_demo`). Migrations chuẩn đặt tại `src/Inventory.Server/Db/Migrations/`.
* **D-OPEN-1:** Server chấp nhận phiếu bán hợp lệ kể cả khi tồn kho âm (`stock_qty < 0`) và trả cảnh báo **`NEGATIVE_STOCK_WARNING`** trong `warnings[]` (ghi audit `NEGATIVE_STOCK`). Không từ chối vì thiếu tồn.
* **D-OPEN-2:** Xung đột đổi tên sản phẩm (`PRODUCT_RENAME`) bắt buộc người dùng quyết định; v1 chỉ có **2 lựa chọn**: `KEEP_SERVER` và `KEEP_LOCAL` (không có `CUSTOM`). `KEEP_LOCAL` kiểm tra lại `metaVersion` trước khi commit; nếu lệch thì refresh conflict (`CONFLICT_REFRESHED`).
* **D-OPEN-3:** Snapshot D6 (`snapshot.begin` / `snapshot.page`) và change feed (`evt.changes` / `sync.pull`) bao gồm cả **`PRODUCT`** và lịch sử phiếu đã commit **`DOCUMENT`** (kèm `lines`).
* **Wire format:** Giữ nguyên envelope `{ v, type, id, replyTo, ok, payload, error }` cho Protocol v1.

## 4. Những gì đã sửa trong Phiên 2 (`0.1.0` → `0.2.0-DRAFT`)
1. Cập nhật `docs/INTEGRATION_CONTRACT.md` và `docs/DATABASE_SCHEMA.md` lên `0.2.1-DRAFT`.
2. Thêm `src/Inventory.Server/Db/Migrations/002_v0_2_contract_and_ledger_fixes.sql` (sửa `conflict_log`, mở rộng `change_log` cho `DOCUMENT`, siết composite FK trên `inventory_movement`).
3. Cập nhật `src/Inventory.Contracts/ProtocolConstants.cs` (bỏ `Custom`, thêm `Document`, `NegativeStockWarning`, bỏ `InsufficientStock`) và tạo `src/Inventory.Contracts/ProtocolDtos.cs`.
4. Tạo `docs/ASSUMPTIONS.md` và `docs/LOCAL_STORAGE.md`.
5. Nâng cấp `emulate_apply_sale.sql`, `smoke_d3_d5.sql`, `smoke_concurrent_same_op.sh` để kiểm thử `OPERATION_ID_REUSED` khi lệch `payload_hash`, nghiệp vụ `STOCK_ADJUST` thật, tồn âm `NEGATIVE_STOCK_WARNING` và ràng buộc ledger.

## 5. Việc tiếp theo (theo thứ tự)
1. **Tái hiện build & migrations `002`/`003` trên máy có .NET 8 + PostgreSQL 16** theo mục 6 bên dưới.
2. **Gửi gói `0.2.1-DRAFT` cho Thành viên 2 và Thành viên 3 review** (`ProtocolDtos.cs`, `LOCAL_STORAGE.md`, snapshot `DOCUMENT`, `NEGATIVE_STOCK_WARNING`, `KEEP_SERVER`/`KEEP_LOCAL`).
3. Sau khi TV2 & TV3 xác nhận tương thích → ghi **`FROZEN v1.0`** lên đầu `INTEGRATION_CONTRACT.md` và `DATABASE_SCHEMA.md`.
4. Triển khai `Inventory.Server` theo thứ tự: `FrameCodec` (+unit test sticky/partial) → `ClientConnection` + heartbeat (1s/3s/6s) → `SessionDispatcher` (`session.hello`) → Data layer (`Npgsql` + `MigrationRunner`) → `OperationService` (`SALE_CREATE`, `STOCK_RECEIPT`, `STOCK_ADJUST`, `PRODUCT_CREATE`, `PRODUCT_RENAME`, `CONFLICT_RESOLVE`) → `SyncService` (`snapshot.begin/page` cho `PRODUCT` + `DOCUMENT`, `sync.pull`) → `ChangeBroadcaster` → CLI `--create-user`.

## 6. Lệnh tái hiện build & kiểm thử SQL (chạy trên máy có .NET 8 & PostgreSQL 16)
```bash
# 1. Build .NET solution
dotnet restore InventoryOffline.sln
dotnet build InventoryOffline.sln

# 2. Tạo DB test và chạy cả 2 migration + seed
dropdb --if-exists inv_smoke
createdb inv_smoke
psql -v ON_ERROR_STOP=1 -d inv_smoke -f src/Inventory.Server/Db/Migrations/001_initial_schema.sql
psql -v ON_ERROR_STOP=1 -d inv_smoke -f src/Inventory.Server/Db/Migrations/002_v0_2_contract_and_ledger_fixes.sql
psql -v ON_ERROR_STOP=1 -d inv_smoke -f src/Inventory.Server/Db/Migrations/003_ledger_exact_payload_constraints.sql
psql -v ON_ERROR_STOP=1 -d inv_smoke -f src/Inventory.Server/Db/Seed/dev_seed.sql

# 3. Chạy SQL Logic Smoke Tests & Concurrent Same-Op Test
cd src/Inventory.Server/Db/Tests
psql -v ON_ERROR_STOP=1 -d inv_smoke -f smoke_d3_d5.sql
./smoke_concurrent_same_op.sh inv_smoke
# PowerShell trên Windows:
# .\smoke_concurrent_same_op.ps1 -DatabaseName inv_smoke
```

## 7. Lưu ý bắt buộc cho người/Agent kế tiếp
* Không sửa WinForms (TV2) hay test project (TV3). Mọi thay đổi sau khi đóng băng phải qua `CHANGELOG.md`.
* Server phải **commit đến cùng dù socket đóng** (contract §6.5) và **không gửi ACK/event trước commit**.
* Thứ tự khoá DB: `processed_operation` → `product` (`ORDER BY product_id`) → `sync_state` (cuối).


## 8.1 Phiên 3 — sửa package/build/test
* Đã thêm lại `InventoryOffline.sln`, `Inventory.Contracts.csproj`, `Inventory.Server.csproj`, `.gitignore`.
* Đã sửa `Program.cs` tham chiếu `ProtocolConstants`; console output vẫn ghi rõ TCP Server chưa triển khai.
* Đã thêm migration 003 siết movement khớp delta/document/operation/branch.
* Đã sửa SQL smoke helper dùng canonical SHA-256 và định danh ổn định; thêm assert DOCUMENT feed và ledger delta mismatch.
* Đã làm rõ bootstrap `dataEpoch`: xóa cache product/document/lines nhưng giữ outbox và dựng lại pending docs từ outbox.
* **NOT_RUN:** Không có `dotnet`/`psql` trong môi trường phiên 3; cần chạy `scripts\build.ps1` và `scripts\test-db.ps1` trên Windows có .NET 8 + PostgreSQL 16.
* **Cảnh báo phạm vi:** project vẫn là design/database skeleton, không phải ứng dụng kho hàng hoàn chỉnh. TCP server, Npgsql data layer, các operation services, WinForms Client và D1–D7 chưa triển khai.
