# SQL QA — chỉ chạy trên `inventory_test`

Tên bảng/cột dưới đây dựa trên **tên entity chuẩn** trong QUYET_DINH_KY_THUAT_CHUNG §8, quy ước snake_case:
`products`, `branch_inventory`, `sales_receipts`, `sales_receipt_lines`, `inventory_movements`, `sync_operations`, `product_conflicts`, `server_events`.
**Chưa có `DATABASE_SCHEMA.md` / migration để đối chiếu** → khi schema v1 được chốt, sửa phần `-- MAP` ở đầu mỗi file cho khớp (chỉ 1 chỗ).

Chạy: `psql -h <server> -U qa_test -d inventory_test -f verify_d5.sql`
Mọi script reset có guard: từ chối chạy nếu `current_database() <> 'inventory_test'`.
