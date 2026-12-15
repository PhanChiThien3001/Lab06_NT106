-- verify_idempotency.sql <operation_id>  — dùng cho TC-PERSIST-001 / TC-IDEMP-001 / TC-CONC-001
-- psql -v op=OP-TEST-999 -f verify_idempotency.sql
SELECT 'receipts_with_op' AS check, COUNT(*) AS actual, 1 AS expected, COUNT(*)=1 AS ok FROM sales_receipts WHERE operation_id = :'op';
SELECT 'movements_with_op' AS check, COUNT(*) AS actual, 1 AS expected, COUNT(*)=1 AS ok FROM inventory_movements WHERE operation_id = :'op';
SELECT 'sync_operation_rows' AS check, COUNT(*) AS actual, 1 AS expected, COUNT(*)=1 AS ok FROM sync_operations WHERE operation_id = :'op';
SELECT 'global_duplicate_operation_ids' AS check, COUNT(*) AS actual, 0 AS expected, COUNT(*)=0 AS ok
FROM (SELECT operation_id FROM sales_receipts GROUP BY 1 HAVING COUNT(*)>1) d;
