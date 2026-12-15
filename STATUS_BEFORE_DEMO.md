# Trạng thái project trước khi demo/nộp

## Có trong gói
- Solution .NET 8 và hai project metadata (`Inventory.Contracts`, `Inventory.Server`).
- DTO/constants dùng chung.
- PostgreSQL migrations 001–003, seed, SQL logic smoke tests.
- Integration Contract, Database Schema, Local Storage specification.

## Chưa có — không được xem là hoàn thành
- TCP Listener/FrameCodec/Dispatcher thực thi.
- Kết nối Npgsql và MigrationRunner trong Server.
- OperationService, ConflictService, SyncService, ChangeBroadcaster.
- WinForms Client, SQLite thực thi và durable outbox.
- TCP integration tests, mất kết nối thật, kiểm thử đa máy D1–D7.

## Chạy trên Windows
1. Cài .NET 8 SDK và PostgreSQL 16.
2. Mở PowerShell tại thư mục `inventory-offline`.
3. Chạy `./scripts/build.ps1`.
4. Chạy console skeleton: `dotnet run --project src/Inventory.Server`. Kết quả chỉ xác nhận chương trình console khởi động; nó chưa lắng nghe TCP.
5. Chạy SQL tests: `./scripts/test-db.ps1 -DatabaseName inv_smoke`. Script chạy migrations 001–003, seed, logic smoke và concurrent same-payload test.

## Trạng thái kiểm chứng của gói sửa
- ZIP integrity + project XML + appsettings JSON + solution references: kiểm tra tĩnh trong môi trường tạo file.
- `dotnet build`: NOT_RUN (không có dotnet trong môi trường này).
- PostgreSQL migrations/smoke: NOT_RUN (không có psql/PostgreSQL trong môi trường này).
