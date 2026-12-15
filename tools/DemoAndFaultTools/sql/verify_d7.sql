-- verify_d7.sql — D7: đúng 5 phiếu, không trùng, tồn 80 -> 75
SELECT 'receipt_count' AS check, COUNT(*) AS actual, 5 AS expected, COUNT(*)=5 AS ok FROM sales_receipts;
SELECT 'distinct_operation_ids' AS check, COUNT(DISTINCT operation_id) AS actual, 5 AS expected, COUNT(DISTINCT operation_id)=5 AS ok FROM sales_receipts;
SELECT 'stock_SKU-100' AS check, SUM(bi.quantity) AS actual, 75 AS expected, SUM(bi.quantity)=75 AS ok
FROM branch_inventory bi JOIN products p USING(product_id) WHERE p.sku='SKU-100';
-- Outbox phía client (SQLite) kiểm tra bằng: sqlite3 <file>.db "SELECT COUNT(*) FROM <outbox_table>;" (tên bảng theo docs/LOCAL_STORAGE.md)
