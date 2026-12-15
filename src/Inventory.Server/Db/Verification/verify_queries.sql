-- =============================================================================
-- verify_queries.sql — truy vấn đối soát cho QA/Demo (TC-D3, TC-D5, TC-D7, TC-PERSIST, TC-CONC)
-- Chạy: psql -d <db> -v run_id="'RUN-D5-01'" -f verify_queries.sql      (run_id = test_run_id; bỏ nếu không dùng)
-- =============================================================================

-- Q1. Tồn hiện tại + version của 1 SKU                           (D1, D3, D5, D7)
SELECT sku, name, stock_qty, stock_version, meta_version FROM product WHERE sku = 'SKU-100';

-- Q2. Số phiếu theo loại / theo chi nhánh trong 1 đợt test        (D5: kỳ vọng SALE = 20)
SELECT b.branch_code, d.doc_type, count(*) AS so_phieu, count(DISTINCT d.operation_id) AS so_operation_duy_nhat
FROM document d JOIN branch b USING (branch_id)
WHERE d.test_run_id = :run_id
GROUP BY b.branch_code, d.doc_type ORDER BY 1, 2;

-- Q3. Phát hiện trùng (PHẢI trả 0 dòng)
SELECT operation_id, count(*) FROM document GROUP BY operation_id HAVING count(*) > 1;
SELECT document_id,  count(*) FROM document GROUP BY document_id  HAVING count(*) > 1;

-- Q4. Đối soát sổ cái: tồn sản phẩm phải = tổng biến động (PHẢI trả 0 dòng)
SELECT p.sku, p.stock_qty, COALESCE(sum(m.qty_delta),0) AS tong_bien_dong
FROM product p LEFT JOIN inventory_movement m USING (product_id)
GROUP BY p.product_id, p.sku, p.stock_qty
HAVING p.stock_qty <> COALESCE(sum(m.qty_delta),0);

-- Q5. Mỗi phiếu có đủ dòng + movement (PHẢI trả 0 dòng)
SELECT d.document_id FROM document d
LEFT JOIN document_line l USING (document_id)
LEFT JOIN inventory_movement m ON m.line_id = l.line_id
GROUP BY d.document_id HAVING count(l.line_id) = 0 OR count(m.movement_id) <> count(l.line_id);

-- Q6. Danh sách OperationId của đợt test (đưa vào evidence D3/D5/D7)
SELECT operation_id, op_type, outcome, client_seq, received_at
FROM processed_operation WHERE test_run_id = :run_id ORDER BY client_id, client_seq;

-- Q7. Xung đột + audit (D4)
SELECT conflict_id, status, resolution, base_value, local_value, server_value, base_version, server_version, detected_at, resolved_at
FROM conflict_log ORDER BY detected_at;
SELECT occurred_at, event_type, branch_id, operation_id, details FROM audit_log
WHERE event_type IN ('CONFLICT_DETECTED','CONFLICT_REFRESHED','CONFLICT_RESOLVED') ORDER BY audit_id;

-- Q8. Số lần client gửi lại (replay) — bằng chứng chống trùng ở D5/TC-PERSIST
SELECT operation_id, count(*) AS so_lan_replay FROM audit_log
WHERE event_type = 'DUPLICATE_REPLAY' GROUP BY operation_id ORDER BY 2 DESC;

-- Q9. Change feed liên tục, không thủng số (PHẢI trả 0 dòng)
SELECT s.seq AS seq_thieu FROM generate_series(1, (SELECT last_seq FROM sync_state)) s(seq)
LEFT JOIN change_log c ON c.seq = s.seq WHERE c.seq IS NULL;
