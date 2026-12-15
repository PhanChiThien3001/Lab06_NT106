-- =============================================================================
-- dev_seed.sql — dữ liệu mẫu cho DEV/TEST (KHÔNG chạy trên DB nghiệm thu nếu nhóm muốn tự nhập).
-- Tạo 3 chi nhánh (A, B, C) và SKU-100 "But bi" tồn 50 (trạng thái ban đầu của D1/D4).
-- Tài khoản đăng nhập KHÔNG seed ở SQL (băm mật khẩu do server làm): dùng lệnh server `--create-user`.
-- Chạy sau 001_initial_schema.sql và 002_v0_2_contract_and_ledger_fixes.sql.
-- =============================================================================
BEGIN;
INSERT INTO branch (branch_code, name) VALUES
  ('BR-A','Chi nhánh A'), ('BR-B','Chi nhánh B'), ('BR-C','Chi nhánh C')
ON CONFLICT (branch_code) DO NOTHING;

DO $$
DECLARE v_pid bigint; v_seq bigint;
BEGIN
  IF EXISTS (SELECT 1 FROM product WHERE sku = 'SKU-100') THEN
    RAISE NOTICE 'SKU-100 đã tồn tại, bỏ qua seed sản phẩm';
    RETURN;
  END IF;
  INSERT INTO product (sku, name, stock_qty, stock_version, meta_version)
  VALUES ('SKU-100', 'But bi', 50, 1, 1) RETURNING product_id INTO v_pid;

  INSERT INTO inventory_movement (product_id, movement_type, qty_delta, stock_after, stock_version_after)
  VALUES (v_pid, 'OPENING', 50, 50, 1);

  UPDATE sync_state SET last_seq = last_seq + 1 WHERE id = 1 RETURNING last_seq INTO v_seq;
  INSERT INTO change_log (seq, entity_type, entity_id, payload)
  SELECT v_seq, 'PRODUCT', p.product_id::text,
         jsonb_build_object('productId', p.product_id, 'sku', p.sku, 'name', p.name,
                            'stockQty', p.stock_qty, 'stockVersion', p.stock_version,
                            'metaVersion', p.meta_version, 'isActive', p.is_active, 'updatedAt', p.updated_at)
  FROM product p WHERE p.product_id = v_pid;
END $$;
COMMIT;
