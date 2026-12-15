-- verify_d5.sql — D5: đúng 20 phiếu, 20 OperationId duy nhất, tồn 100 -> 80 (seed stock=100, reset trước test)
SELECT 'receipt_count' AS check, COUNT(*) AS actual, 20 AS expected, COUNT(*)=20 AS ok FROM sales_receipts;
SELECT 'distinct_operation_ids' AS check, COUNT(DISTINCT operation_id) AS actual, 20 AS expected, COUNT(DISTINCT operation_id)=20 AS ok FROM sales_receipts;
SELECT 'duplicate_operation_ids' AS check, COUNT(*) AS actual, 0 AS expected, COUNT(*)=0 AS ok
FROM (SELECT operation_id FROM sales_receipts GROUP BY operation_id HAVING COUNT(*)>1) d;
SELECT 'movement_count' AS check, COUNT(*) AS actual, 20 AS expected, COUNT(*)=20 AS ok FROM inventory_movements WHERE delta = -1;
SELECT 'stock_SKU-100' AS check, SUM(bi.quantity) AS actual, 80 AS expected, SUM(bi.quantity)=80 AS ok
FROM branch_inventory bi JOIN products p USING(product_id) WHERE p.sku='SKU-100';
SELECT 'half_receipts(no lines)' AS check, COUNT(*) AS actual, 0 AS expected, COUNT(*)=0 AS ok
FROM sales_receipts r LEFT JOIN sales_receipt_lines l USING(receipt_id) WHERE l.receipt_id IS NULL;
-- Câu lệnh giảng viên có thể chạy: SELECT COUNT(*) FROM sales_receipts;
