-- verify_d6.sql — so sánh số liệu server để đối chiếu với local DB của Client C (D6, TC-D6-002)
SELECT 'products' AS entity, COUNT(*) AS n FROM products
UNION ALL SELECT 'branch_inventory', COUNT(*) FROM branch_inventory
UNION ALL SELECT 'sales_receipts', COUNT(*) FROM sales_receipts
UNION ALL SELECT 'sales_receipt_lines', COUNT(*) FROM sales_receipt_lines
UNION ALL SELECT 'max_event_sequence', COALESCE(MAX(event_sequence),0) FROM server_events;
SELECT p.sku, p.name, p.version, bi.branch_id, bi.quantity FROM products p JOIN branch_inventory bi USING(product_id) ORDER BY p.sku, bi.branch_id;
