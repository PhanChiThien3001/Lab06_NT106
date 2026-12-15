# TEST PLAN — LAB 6 ĐỀ A (QA / Thành viên 3)

Hợp nhất `test_plan_lab_6_a.md` ban đầu với quyết định kỹ thuật v1.0. Thay đổi so với bản đầu: tên DB `inventory_test` (không phải `Warehouse_Test`), project `Inventory.*`, thang severity Critical/High/Medium/Low (P0/P1 ≈ Critical/High).

## 1. Phạm vi & nguyên tắc
Kiểm chứng độc lập dựa trên PDF đề + quyết định nhóm. Không mặc định code đúng. Không sửa production code. PASS chỉ khi đã chạy + khớp expected + có evidence + ghi commit/môi trường. `BLOCKED`/`NOT_RUN` không tính vào tỷ lệ PASS.

## 2. Tầng kiểm thử
| Tầng | Công cụ | Nội dung |
|---|---|---|
| Unit | `tests/Inventory.UnitTests` (xUnit) | Framing 4-byte BE, sticky/fragment/oversize/truncate, delta tồn (37/80/75/âm), idempotent applier |
| Integration | `tests/Inventory.IntegrationTests` (xUnit + Npgsql) | Server thật + PostgreSQL `inventory_test`: robustness TCP, OperationId trùng tuần tự/đồng thời, delta đồng thời, tồn âm, validation |
| Fault injection | `tools/DemoAndFaultTools/fault_proxy.py` | drop ACK, blackhole (heartbeat), cắt sau N ms, flap, fragment |
| Manual LAN | `docs/DEMO_RUNBOOK.md` | D1–D7 trên ≥3–4 máy; ngắt adapter thật, kill Task Manager |
| Static/Process | `powershell/scan_forbidden.ps1`, `git_audit.ps1` | Công nghệ cấm, secret, lịch sử Git |

Không dùng in-memory DB để tuyên bố "server nối CSDL thật". Test double chỉ ở unit test.

## 3. Môi trường & cô lập dữ liệu
- `inventory_test`: QA reset được; guard `current_database()` trong SQL và `TestEnv.OpenTestDb()`.
- `inventory_dev`/`inventory_demo`: QA **không** reset/chạy test phá hủy.
- Trước D5/D7: reset (`run_seed.sh`) hoặc dùng TestRunId; ghi commit hash từng lần chạy.
- Máy demo: Node-Server, Node-A, Node-B, Node-C (Windows), mỗi client có local SQLite/outbox riêng.

## 4. Thứ tự chạy (theo checkpoint Developer)
1 Review contract → 2 Server skeleton: TC-NET-* → 3 Client offline queue: TC-QUEUE-*, TC-D7 → 4 Sync tích hợp: TC-IDEMP/PERSIST/CONC → 5 UI: TC-UI, TC-D4 → 6 Trước demo: TC-REG-001 (D1–D7 đa máy).

## 5. Entry / Exit
- Entry: tài liệu contract/schema/assumptions, build biên dịch được, test DB cấu hình.
- Exit: không còn bug Critical/High mở (hoặc công bố rõ); TC-D1..D7 PASS trên topology đa máy với evidence; D3=37, D5 COUNT=20, D7 outbox trên đĩa có bằng chứng.

## 6. Rủi ro
Thiếu máy thứ ba/quyền tắt adapter (→ dùng cáp/Wi-Fi hoặc fault_proxy, ghi BLOCKED nếu không đủ); lệch đồng hồ khi đo 2 s/5 s (ghi offset, ưu tiên video có đồng hồ); contract chưa chốt (adapter giả định).
