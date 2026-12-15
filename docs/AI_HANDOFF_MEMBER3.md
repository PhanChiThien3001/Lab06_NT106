# AI HANDOFF — THÀNH VIÊN 3 (QA)

## Đã làm
- `docs/`: REQUIREMENTS, TEST_PLAN, TEST_CASES (41 TC), test_status.csv, TEST_REPORT, BUG_LOG (DOC-01..07), REGRESSION_REPORT, DEMO_RUNBOOK, WORK_LOG; `docs/reference/` = đề + tài liệu gốc.
- `tests/Inventory.UnitTests`, `tests/Inventory.IntegrationTests` (xUnit, chưa biên dịch/chạy).
- `tools/DemoAndFaultTools`: `fault_proxy.py` (+selftest 4/4), `sql/` (seed/verify D3–D7, idempotency), `powershell/` (flap, offline timer, scan forbidden, git audit, collect evidence).
- Sinh lại TEST_CASES: `python tools/gen_test_cases.py` (chạy từ thư mục gốc repo; tạo `docs/TEST_CASES.md`, `docs/test_status.csv` — **sẽ ghi đè trạng thái**, chỉ dùng khi thêm TC mới).

## Trạng thái: 41 TC — PASS 0 / FAIL 0 / BLOCKED 0 / NOT_RUN 41
Chưa chạy gì trên sản phẩm. Chưa có commit hash (zip chưa nằm trong Git).

## Việc tiếp theo (theo thứ tự)
1. Xin/nhận `INTEGRATION_CONTRACT.md`, `DATABASE_SCHEMA.md`, `LOCAL_STORAGE.md`, `ASSUMPTIONS.md`; sửa `ContractAdapter.cs` (đặt `ContractVerified=true`) và phần `-- MAP` trong `sql/`.
2. Cài .NET 8 SDK → `dotnet build`/`dotnet test` sửa lỗi biên dịch (nếu có); nối `ProductionBindings.cs` khi có project production.
3. Tạo `inventory_test` + tài khoản `qa_test`; cấu hình `INV_TEST_DB` (không commit password).
4. Chạy TC-NET-*, TC-IDEMP/PERSIST/CONC; ghi evidence vào `evidence/<TC-ID>/`; cập nhật CSV + report.
5. Trước demo: chạy đa máy theo DEMO_RUNBOOK, rồi TC-REG-001.
6. Git: nhánh `feature/qa-integration`, commit bằng tài khoản của chính thành viên 3.

## Cảnh báo
- Không đổi trạng thái sang PASS nếu chưa có evidence. Không reset `inventory_dev`/`inventory_demo`.
