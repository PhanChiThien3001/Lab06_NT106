# Danh sách file đã chỉnh trong bản repair v0.2.1

## Sửa để mở/build solution
- `InventoryOffline.sln` — khôi phục từ v0.1 để có solution root.
- `src/Inventory.Contracts/Inventory.Contracts.csproj` — khôi phục project metadata.
- `src/Inventory.Server/Inventory.Server.csproj` — thêm project executable, reference Contracts và copy config/SQL khi build.
- `src/Inventory.Server/Program.cs` — sửa `ProtocolInfo` đã bị xóa thành `ProtocolConstants`; in rõ trạng thái server skeleton.
- `src/Inventory.Contracts/ProtocolConstants.cs` — thêm `FrameHeaderBytes`, `HelloTimeoutMs`.
- `.gitignore` — loại build output, local db và secret khỏi Git.

## Sửa database/test
- `src/Inventory.Server/Db/Migrations/003_ledger_exact_payload_constraints.sql` — bảo đảm movement khớp delta dòng phiếu, document, operation và branch.
- `src/Inventory.Server/Db/Tests/emulate_apply_sale.sql` — SHA-256 canonical payload, deterministic document id, replay/mismatch.
- `src/Inventory.Server/Db/Tests/smoke_d3_d5.sql` — D1/D3 qua STOCK_ADJUST, replay/mismatch, tồn âm, DOCUMENT feed và ledger mismatch.
- `src/Inventory.Server/Db/Tests/smoke_concurrent_same_op.sh` — 5 session dùng cùng operation + payload canonical.
- `src/Inventory.Server/Db/Tests/smoke_concurrent_same_op.ps1` — bản chạy concurrent trên Windows PowerShell.

## Sửa tài liệu/chạy trên Windows
- `docs/INTEGRATION_CONTRACT.md`, `docs/DATABASE_SCHEMA.md`, `docs/LOCAL_STORAGE.md` — version 0.2.1, D6/dataEpoch, ledger và snapshot.
- `docs/AI_HANDOFF_MEMBER1.md`, `docs/WORK_LOG.md`, `docs/CHANGELOG.md` — cập nhật tiến độ và trạng thái NOT_RUN.
- `scripts/build.ps1`, `scripts/test-db.ps1`, `WINDOWS_RUN_GUIDE.md`, `STATUS_BEFORE_DEMO.md`, `README.md`.

## Không thay đổi
- Migration `001_initial_schema.sql` và `002_v0_2_contract_and_ledger_fixes.sql` được giữ nguyên để không phá lịch sử migration.
- Không tự thêm Npgsql vì chưa có Server Data Layer sử dụng package này.
