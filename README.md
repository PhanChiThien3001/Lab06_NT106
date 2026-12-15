# Inventory Offline — Lab 6 Đề A (Kho hàng ngoại tuyến)

Trạng thái: **giai đoạn thiết kế (`0.2.1-DRAFT`)** — đã chốt các quyết định kỹ thuật (`D-DB-1` PostgreSQL 16, `D-OPEN-1..3`), chờ TV2/TV3 review để đóng băng `FROZEN v1.0` trước khi triển khai TCP Server.

| Tài liệu | Nội dung |
|---|---|
| `docs/INTEGRATION_CONTRACT.md` | Giao thức TCP Client↔Server v0.2.1-DRAFT (framing, JSON, idempotency, conflict, bootstrap `PRODUCT` & `DOCUMENT`) |
| `docs/DATABASE_SCHEMA.md` | Schema PostgreSQL 16 v0.2.1-DRAFT, transaction, migrations `001`, `002` & `003`, trạng thái kiểm chứng |
| `docs/LOCAL_STORAGE.md` | Đặc tả SQLite cục bộ, WAL mode & durable outbox cho Thành viên 2 (WinForms Client) |
| `docs/ASSUMPTIONS.md` | Các giả định thiết kế & quyết định đã chốt của nhóm |
| `docs/AI_HANDOFF_MEMBER1.md` | Trạng thái/bàn giao của Thành viên 1 |
| `docs/WORK_LOG.md`, `docs/CHANGELOG.md` | Nhật ký công việc và lịch sử thay đổi |

## Cấu trúc
```
InventoryOffline.sln
src/Inventory.Contracts/   Hằng số & DTO giao thức dùng chung (net8.0)
src/Inventory.Server/      Server TCP (skeleton) + Db/{Migrations,Seed,Verification,Tests}
docs/
```

## Build & Kiểm thử SQL
```bash
dotnet build InventoryOffline.sln

createdb inv_smoke
psql -v ON_ERROR_STOP=1 -d inv_smoke -f src/Inventory.Server/Db/Migrations/001_initial_schema.sql
psql -v ON_ERROR_STOP=1 -d inv_smoke -f src/Inventory.Server/Db/Migrations/002_v0_2_contract_and_ledger_fixes.sql
psql -v ON_ERROR_STOP=1 -d inv_smoke -f src/Inventory.Server/Db/Migrations/003_ledger_exact_payload_constraints.sql
psql -v ON_ERROR_STOP=1 -d inv_smoke -f src/Inventory.Server/Db/Seed/dev_seed.sql
cd src/Inventory.Server/Db/Tests && psql -v ON_ERROR_STOP=1 -d inv_smoke -f smoke_d3_d5.sql
# Windows PowerShell: .\smoke_concurrent_same_op.ps1 -DatabaseName inv_smoke
# Git Bash/WSL: ./smoke_concurrent_same_op.sh inv_smoke
```

## Cấu hình (khi server được triển khai)
`src/Inventory.Server/appsettings.json`: `Server:Port` (mặc định 5600), `Database:ConnectionString` (PostgreSQL 16).
Client trên máy khác phải trỏ tới **IP LAN của máy server** (không dùng `localhost` khi nghiệm thu) và mở cổng trên firewall.

> **Phạm vi hiện tại:** Solution này build/chạy được ở mức console skeleton sau khi có .NET 8 SDK. TCP Listener, Npgsql Data Layer, nghiệp vụ Server và WinForms Client **chưa được triển khai**; vì vậy không thể dùng bản này để demo hoàn chỉnh D1–D7.

## Windows quick start
Xem `WINDOWS_RUN_GUIDE.md` để biết yêu cầu cài đặt, cách chạy DB test và giới hạn của bản skeleton.

Mở PowerShell tại thư mục chứa `InventoryOffline.sln`: `./scripts/build.ps1`. Để chạy console skeleton: `dotnet run --project src/Inventory.Server`. Chương trình sẽ nói rõ TCP Server chưa được triển khai.
