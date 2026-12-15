# Hướng dẫn mở/build/test trên Windows

## 1. Yêu cầu
- Windows 10/11.
- .NET 8 SDK (không chỉ Runtime).
- PostgreSQL 16 và command-line tools (`psql`, `createdb`, `dropdb`) trong PATH.
- Git Bash chỉ cần nếu muốn chạy script `.sh`; người dùng PowerShell có script `.ps1`.

## 2. Mở solution
1. Giải nén ZIP.
2. Mở `inventory-offline/InventoryOffline.sln` bằng Visual Studio 2022 có workload .NET desktop/.NET development.
3. Chọn `Inventory.Server` làm Startup Project.
4. Build Solution.

Có thể build bằng PowerShell:
```powershell
cd .\inventory-offline
.\scripts\build.ps1
```

## 3. Chạy console skeleton
```powershell
dotnet run --project .\src\Inventory.Server
```
Chương trình hiện tại chỉ xác nhận console skeleton khởi động và in trạng thái. Nó **chưa mở TCP listener**, chưa kết nối PostgreSQL, chưa xử lý phiếu bán.

## 4. Tạo DB và chạy SQL logic smoke
Nếu PostgreSQL yêu cầu tài khoản riêng, cấu hình `PGUSER`/`PGPASSWORD` cho phiên PowerShell hiện tại (không ghi mật khẩu vào file project/Git), hoặc cấu hình `%APPDATA%\postgresql\pgpass.conf`.

> Cảnh báo: script `test-db.ps1` xóa database có tên bạn truyền vào trước khi tạo lại. Chỉ dùng tên DB test, không dùng database đang chứa dữ liệu cần giữ.

```powershell
.\scripts\test-db.ps1 -DatabaseName inv_smoke
```

Script `test-db.ps1` cũng tự chạy kiểm tra 5 session đồng thời cùng OperationId và cùng payload. Có thể chạy riêng bằng:
```powershell
.\src\Inventory.Server\Db\Tests\smoke_concurrent_same_op.ps1 -DatabaseName inv_smoke
```

## 5. Giới hạn hiện tại
Gói này là nền tảng Member 1: contract, schema, migrations, smoke-test logic và skeleton. Chưa có TCP Server thực thi, Npgsql repositories, business services hay WinForms Client. Vì vậy chưa đủ điều kiện demo 7 kịch bản D1–D7.
