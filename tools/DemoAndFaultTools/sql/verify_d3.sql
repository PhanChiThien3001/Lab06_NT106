-- verify_d3.sql — D3: kỳ vọng tồn 37, 2 phiếu, 2 movement (-5, -3), mỗi OperationId đúng 1 lần
-- MAP: sales_receipts(receipt_id, operation_id, branch_id), sales_receipt_lines(receipt_id, product_id, quantity), inventory_movements(movement_id, operation_id, product_id, delta)
SELECT 'stock_total_SKU-100' AS check, SUM(bi.quantity) AS actual, 37 AS expected, (SUM(bi.quantity)=37) AS ok
FROM branch_inventory bi JOIN products p USING(product_id) WHERE p.sku='SKU-100';
SELECT 'receipt_count' AS check, COUNT(*) AS actual, 2 AS expected, COUNT(*)=2 AS ok FROM sales_receipts;
SELECT 'distinct_operation_ids' AS check, COUNT(DISTINCT operation_id) AS actual, 2 AS expected, COUNT(DISTINCT operation_id)=2 AS ok FROM sales_receipts;
SELECT 'movement_deltas' AS check, string_agg(delta::text, ',' ORDER BY delta) AS actual, '-5,-3' AS expected FROM inventory_movements;
SELECT operation_id, branch_id FROM sales_receipts ORDER BY receipt_id;   -- ghi vào evidence
