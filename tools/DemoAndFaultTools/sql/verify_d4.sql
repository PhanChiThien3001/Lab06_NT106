-- verify_d4.sql — D4: phải có bản ghi conflict + trạng thái cuối của SKU-100
-- MAP: product_conflicts(conflict_id, product_id, base_value, local_value, server_value, status, resolved_by, resolved_at, created_at)
SELECT c.*, p.name AS current_name, p.version AS current_version FROM product_conflicts c JOIN products p USING(product_id) ORDER BY c.created_at;
SELECT 'conflict_rows' AS check, COUNT(*) AS actual, '>=1' AS expected, COUNT(*)>=1 AS ok FROM product_conflicts;
