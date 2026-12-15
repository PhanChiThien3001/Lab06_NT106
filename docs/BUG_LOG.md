# BUG LOG

## A. Bug sản phẩm
_Chưa có bug sản phẩm: chưa có bản build để chạy test (không phải "không có lỗi")._

Mẫu: `BUG-001 | TC-ID | Severity | Build commit | Precondition | Steps | Expected | Actual | Evidence | Owner (Server/Client/Integration) | Status (Open/In Progress/Fixed/Retest/Closed) | Fix commit | Retest`

## B. Phát hiện khi rà soát tài liệu (QA review)
| ID | Sev | Phát hiện | Owner | Trạng thái |
|---|---|---|---|---|
| DOC-01 | Low | Test plan dùng `Warehouse_Test`/`Warehouse.*`/P0-P1; quyết định chung dùng `inventory_test`, prompt dùng `Inventory.*`, severity Critical–Low | QA | Fixed (TEST_PLAN mới) |
| DOC-02 | Medium | TC-D4-001 cũ nhắc `ConflictLog`/`ASSUMPTIONS.md` và "hoặc luật công bố"; quyết định D-OPEN-2 đã chốt: hộp thoại người dùng chọn + `ProductConflict` | QA | Fixed (TC-D4-001/002) |
| DOC-03 | Medium | TC-BOUND-001 cũ để mở "chặn hoặc cho phép"; D-OPEN-1 chốt: chấp nhận + `NEGATIVE_STOCK_WARNING` | QA | Fixed |
| DOC-04 | Low | RTM cũ không có `RQ-*`, thiếu test cho Git/topology/forbidden tech/security | QA | Fixed (REQUIREMENTS.md, TC-TOP/AUDIT/NET-003/SEC) |
| DOC-05 | Medium | TC-D6-001 cũ chỉ kiểm danh mục + tồn; D-OPEN-3 yêu cầu snapshot có toàn bộ phiếu + chi tiết | QA | Fixed (TC-D6-002, TC-CONC-005) |
| DOC-06 | High | QA chưa nhận `INTEGRATION_CONTRACT.md`, `DATABASE_SCHEMA.md`, `LOCAL_STORAGE.md`, `ASSUMPTIONS.md`: payload test và tên bảng SQL là giả định → test đa phần BLOCKED đến khi chốt | Server+Client lead | Open |
| DOC-07 | Low | TC-D3 cũ giả định B thấy trung gian 42 trên Server/B; hợp lệ nhưng phụ thuộc thứ tự — không dùng 42 làm điều kiện PASS, chỉ dùng kết quả cuối 37 | QA | Fixed (ghi chú) |
