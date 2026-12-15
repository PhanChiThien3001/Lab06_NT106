-- seed_reset_test.sql — RESET + SEED SKU-100 CHO inventory_test (KHÔNG BAO GIỜ chạy trên dev/demo)
-- MAP: products(product_id, sku, name, version) ; branch_inventory(branch_id, product_id, quantity)
-- Dùng: psql -v stock=100 -v name="But bi" -f seed_reset_test.sql
DO $$ BEGIN
  IF current_database() <> 'inventory_test' THEN RAISE EXCEPTION 'REFUSED: chỉ chạy trên inventory_test (đang ở %)', current_database(); END IF;
END $$;
\if :{?stock} \else \set stock 50 \endif
\if :{?name} \else \set name 'But bi' \endif
BEGIN;
TRUNCATE sales_receipt_lines, sales_receipts, inventory_movements, sync_operations, product_conflicts, server_events RESTART IDENTITY CASCADE;
UPDATE products SET name = :'name', version = 1 WHERE sku = 'SKU-100';
UPDATE branch_inventory SET quantity = :stock WHERE product_id = (SELECT product_id FROM products WHERE sku='SKU-100');
COMMIT;
SELECT p.sku, p.name, p.version, bi.branch_id, bi.quantity FROM products p JOIN branch_inventory bi USING(product_id) WHERE p.sku='SKU-100';
