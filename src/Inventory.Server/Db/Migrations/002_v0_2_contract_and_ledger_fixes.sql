-- =============================================================================
-- 002_v0_2_contract_and_ledger_fixes.sql  —  Lab 6 Đề A: Kho hàng ngoại tuyến
-- Phiên bản: 0.2.0-DRAFT
-- Giải quyết:
--   - [B1 / D-OPEN-2] Loại bỏ CUSTOM khỏi conflict_log.resolution (chỉ giữ KEEP_SERVER, KEEP_LOCAL)
--   - [B2 / D-OPEN-3] Mở rộng change_log hỗ trợ entity_type = 'DOCUMENT' và đổi entity_id sang text
--   - [B6] Siết chặt ràng buộc inventory_movement (OPENING vs phiếu nghiệp vụ + composite FK khớp document/line/product)
-- Chạy: psql -v ON_ERROR_STOP=1 -d <db> -f 002_v0_2_contract_and_ledger_fixes.sql
-- =============================================================================
BEGIN;

DO $$
BEGIN
    IF EXISTS (SELECT 1 FROM schema_migrations WHERE version = '002') THEN
        RAISE EXCEPTION 'Migration 002 has already been applied.';
    END IF;
END $$;

-- 1. [B1 / D-OPEN-2] V1 chỉ cho phép KEEP_SERVER và KEEP_LOCAL
ALTER TABLE conflict_log
    DROP CONSTRAINT IF EXISTS conflict_log_resolution_check;

ALTER TABLE conflict_log
    ADD CONSTRAINT conflict_log_resolution_check
    CHECK (resolution IS NULL OR resolution IN ('KEEP_SERVER', 'KEEP_LOCAL'));

-- 2. [B2 / D-OPEN-3] Mở rộng change_log hỗ trợ cả PRODUCT (product_id) và DOCUMENT (document_id UUID)
ALTER TABLE change_log
    ALTER COLUMN entity_id TYPE text USING entity_id::text;

ALTER TABLE change_log
    DROP CONSTRAINT IF EXISTS change_log_entity_type_check;

ALTER TABLE change_log
    ADD CONSTRAINT change_log_entity_type_check
    CHECK (entity_type IN ('PRODUCT', 'DOCUMENT'));

-- Index hỗ trợ truy vấn phân trang lịch sử phiếu ổn định cho D6 snapshot
CREATE INDEX IF NOT EXISTS ix_document_snapshot_page
    ON document (received_at ASC, document_id ASC);

-- 3. [B6] Siết chặt ràng buộc sổ cái inventory_movement
-- 3a. Thêm UNIQUE composite trên document_line để làm đích cho composite FK
ALTER TABLE document_line
    ADD CONSTRAINT uq_document_line_composite
    UNIQUE (line_id, document_id, product_id, doc_type);

-- 3b. Gỡ bỏ constraint lỏng lẻo ở migration 001
ALTER TABLE inventory_movement
    DROP CONSTRAINT IF EXISTS inventory_movement_check;

-- 3c. Bắt buộc OPENING có cả document_id và line_id NULL; các loại phiếu có cả 2 NOT NULL
ALTER TABLE inventory_movement
    ADD CONSTRAINT chk_inventory_movement_doc_link
    CHECK (
        (movement_type = 'OPENING' AND document_id IS NULL AND line_id IS NULL)
        OR
        (movement_type IN ('SALE', 'RECEIPT', 'ADJUSTMENT') AND document_id IS NOT NULL AND line_id IS NOT NULL)
    );

-- 3d. Composite FK bảo đảm movement trỏ đúng line_id thuộc đúng document_id, product_id và doc_type
ALTER TABLE inventory_movement
    ADD CONSTRAINT fk_inventory_movement_line_exact
    FOREIGN KEY (line_id, document_id, product_id, movement_type)
    REFERENCES document_line (line_id, document_id, product_id, doc_type)
    ON DELETE RESTRICT;

INSERT INTO schema_migrations (version, description)
VALUES ('002', 'v0.2.0-DRAFT: D-OPEN-2 (2 choices), D-OPEN-3 (DOCUMENT change_log), B6 strict movement FK');

COMMIT;
