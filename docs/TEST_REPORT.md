# TEST REPORT — LAB 6 ĐỀ A

**Ngày lập:** 2026-12-15 | **Build/commit được test:** _chưa có_ | **Môi trường:** _chưa chạy trên LAN_

## 1. Tổng hợp trạng thái (nguồn: `docs/test_status.csv`)
| Total | PASS | FAIL | BLOCKED | NOT_RUN |
|---|---|---|---|---|
| 41 | 0 | 0 | 0 | 41 |

Tỷ lệ PASS: chưa tính được (chưa chạy test nào). BLOCKED/NOT_RUN không tính là PASS.

### Theo nhóm
| Nhóm | Số TC | PASS | FAIL | BLOCKED | NOT_RUN |
|---|---|---|---|---|---|
| Acceptance D1–D7 | 7 | 0 | 0 | 0 | 7 |
| Còn lại (functional, negative, boundary, integration, persistence, concurrency, fault, security, UI, process, regression) | 34 | 0 | 0 | 0 | 34 |

## 2. Automated tests
| Bộ | Lệnh | Đã chạy? | Lý do |
|---|---|---|---|
| Inventory.UnitTests | `dotnet test tests/Inventory.UnitTests` | **Chưa** | Môi trường soạn không có .NET SDK; code chưa được biên dịch. Test cần production binding sẽ SKIP (=BLOCKED) |
| Inventory.IntegrationTests | `dotnet test tests/Inventory.IntegrationTests` | **Chưa** | Chưa có Server + PostgreSQL `inventory_test` + contract v1 |

## 3. Tự kiểm tra công cụ QA (KHÔNG phải kiểm thử sản phẩm)
`python tools/DemoAndFaultTools/selftest_fault_proxy.py` → 4/4 kịch bản (fragment, drop-s2c, cut-after, flap) hoạt động đúng với server giả. Evidence: `evidence/tool_selftest_fault_proxy.txt`. Không tính vào bảng PASS ở mục 1.

## 4. Kiểm thử đa máy
**Chưa chạy.** Cần Server + A + B (+ C) trên máy riêng cùng LAN; xem `DEMO_RUNBOOK.md`.

## 5. Bug
Bug sản phẩm: 0 được ghi nhận (chưa có build). Phát hiện tài liệu: DOC-01..07 (DOC-06 mức High còn Open) — xem `BUG_LOG.md`.

## 6. Kết luận
Chưa thể kết luận D1–D7 đạt hay không. Không tuyên bố "vượt mọi hidden test". Việc tiếp theo: xem `AI_HANDOFF_MEMBER3.md`.
