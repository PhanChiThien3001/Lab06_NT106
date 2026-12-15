-- =============================================================================
-- 003_ledger_exact_payload_constraints.sql — Lab 6 Đề A
-- Enforce exact agreement between inventory_movement, document_line and document.
-- This migration is additive; do not edit migrations 001/002 after they are applied.
-- Run: psql -v ON_ERROR_STOP=1 -d <db> -f 003_ledger_exact_payload_constraints.sql
-- =============================================================================
BEGIN;

DO $$
BEGIN
    IF EXISTS (SELECT 1 FROM schema_migrations WHERE version = '003') THEN
        RAISE EXCEPTION 'Migration 003 has already been applied.';
    END IF;
END $$;

-- A movement for a business document must match the exact line delta, type,
-- document, product, operation and branch. OPENING movements have no document.
ALTER TABLE document_line
    ADD CONSTRAINT uq_document_line_ledger_payload
    UNIQUE (line_id, document_id, product_id, doc_type, quantity_delta);

ALTER TABLE document
    ADD CONSTRAINT uq_document_operation_branch
    UNIQUE (document_id, operation_id, branch_id);

ALTER TABLE inventory_movement
    DROP CONSTRAINT IF EXISTS chk_inventory_movement_doc_link;

ALTER TABLE inventory_movement
    ADD CONSTRAINT chk_inventory_movement_doc_link_v3
    CHECK (
        (movement_type = 'OPENING'
            AND document_id IS NULL AND line_id IS NULL
            AND operation_id IS NULL AND branch_id IS NULL
            AND qty_delta > 0)
        OR
        (movement_type IN ('SALE', 'RECEIPT', 'ADJUSTMENT')
            AND document_id IS NOT NULL AND line_id IS NOT NULL
            AND operation_id IS NOT NULL AND branch_id IS NOT NULL)
    );

ALTER TABLE inventory_movement
    DROP CONSTRAINT IF EXISTS fk_inventory_movement_line_exact;

ALTER TABLE inventory_movement
    ADD CONSTRAINT fk_inventory_movement_line_payload_exact
    FOREIGN KEY (line_id, document_id, product_id, movement_type, qty_delta)
    REFERENCES document_line (line_id, document_id, product_id, doc_type, quantity_delta)
    ON DELETE RESTRICT;

ALTER TABLE inventory_movement
    ADD CONSTRAINT fk_inventory_movement_document_owner_exact
    FOREIGN KEY (document_id, operation_id, branch_id)
    REFERENCES document (document_id, operation_id, branch_id)
    ON DELETE RESTRICT;

INSERT INTO schema_migrations (version, description)
VALUES ('003', 'Enforce exact ledger delta and document/operation/branch ownership');

COMMIT;
