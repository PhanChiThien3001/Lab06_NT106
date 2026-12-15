-- ============================================================================
-- SQL LOGIC SMOKE TEST (v0.2.1-DRAFT)
-- Transaction is rolled back at the end: this checks SQL logic/constraints only.
-- It does NOT replace TCP integration tests or multi-machine D1-D7 tests.
-- ============================================================================
\set ON_ERROR_STOP on
CREATE EXTENSION IF NOT EXISTS pgcrypto;
\i emulate_apply_sale.sql

BEGIN;

DO $$
DECLARE
    v_client_a uuid := '11111111-1111-4111-8111-111111111111';
    v_client_b uuid := '22222222-2222-4222-8222-222222222222';
    v_res jsonb;
    v_first_result jsonb;
    v_stock int;
    v_doc_cnt int;
    v_doc_feed_cnt int;
    v_product_feed_cnt int;
    v_i int;
    v_op_id uuid;
    v_doc_id uuid;
    v_doc_no text;
    v_hash bytea;
    v_missing_seq int;
    v_pid bigint;
    v_bad_op uuid := 'eeee0000-0000-4000-8000-000000000001';
    v_bad_doc uuid := 'eeee0000-0000-4000-8000-000000000002';
    v_bad_line bigint;
BEGIN
    INSERT INTO client_device (client_id, branch_id, device_name)
    VALUES (v_client_a, 1, 'SMOKE-PC-A'), (v_client_b, 2, 'SMOKE-PC-B')
    ON CONFLICT (client_id) DO NOTHING;

    -- TEST 1 [D1/B4]: STOCK_ADJUST 50 -> 45 via an operation, not direct UPDATE.
    v_doc_id := 'dddd0000-0000-4000-8000-000000000001';
    v_doc_no := 'ADJ-001';
    v_hash := pg_temp.smoke_operation_hash('STOCK_ADJUST', v_doc_id, v_doc_no, 'SKU-100', -5, 'Kiem ke D1');
    v_res := pg_temp.emulate_submit_operation(
        'aaaa0000-0000-4000-8000-000000000001', 'STOCK_ADJUST', 1, v_client_a, 1,
        v_hash, v_doc_id, v_doc_no, 'SKU-100', -5, 'Kiem ke D1', 'SMOKE-V021'
    );
    ASSERT (v_res->'result'->>'outcome') = 'APPLIED', 'STOCK_ADJUST must be APPLIED';
    SELECT stock_qty INTO v_stock FROM product WHERE sku = 'SKU-100';
    ASSERT v_stock = 45, format('Expected 45 after STOCK_ADJUST, got %s', v_stock);

    -- TEST 2 [D3]: B sells 3 (45 -> 42), then A's offline sale of 5 (42 -> 37).
    v_doc_id := 'dddd0000-0000-4000-8000-000000000002'; v_doc_no := 'B-001';
    v_hash := pg_temp.smoke_operation_hash('SALE_CREATE', v_doc_id, v_doc_no, 'SKU-100', -3, NULL);
    v_res := pg_temp.emulate_submit_operation(
        'aaaa0000-0000-4000-8000-000000000002', 'SALE_CREATE', 2, v_client_b, 1,
        v_hash, v_doc_id, v_doc_no, 'SKU-100', -3, NULL, 'SMOKE-V021'
    );
    v_doc_id := 'dddd0000-0000-4000-8000-000000000003'; v_doc_no := 'A-001';
    v_hash := pg_temp.smoke_operation_hash('SALE_CREATE', v_doc_id, v_doc_no, 'SKU-100', -5, NULL);
    v_res := pg_temp.emulate_submit_operation(
        'aaaa0000-0000-4000-8000-000000000003', 'SALE_CREATE', 1, v_client_a, 2,
        v_hash, v_doc_id, v_doc_no, 'SKU-100', -5, NULL, 'SMOKE-V021'
    );
    v_first_result := v_res->'result';
    SELECT stock_qty INTO v_stock FROM product WHERE sku = 'SKU-100';
    ASSERT v_stock = 37, format('D3 expected 37, got %s', v_stock);

    -- TEST 3 [B3]: identical payload replays; different payload reusing OperationId is rejected.
    v_res := pg_temp.emulate_submit_operation(
        'aaaa0000-0000-4000-8000-000000000003', 'SALE_CREATE', 1, v_client_a, 2,
        pg_temp.smoke_operation_hash('SALE_CREATE', 'dddd0000-0000-4000-8000-000000000003', 'A-001', 'SKU-100', -5, NULL),
        'dddd0000-0000-4000-8000-000000000003', 'A-001', 'SKU-100', -5, NULL, 'SMOKE-V021'
    );
    ASSERT (v_res->>'ok')::boolean = true, 'Replay must return ok=true';
    ASSERT (v_res->'result'->>'duplicate')::boolean = true, 'Replay must set duplicate=true';
    ASSERT (v_res->'result' - 'duplicate') = (v_first_result - 'duplicate'), 'Replay must preserve original result fields';
    SELECT stock_qty INTO v_stock FROM product WHERE sku = 'SKU-100';
    ASSERT v_stock = 37, 'Replay must not deduct stock twice';

    v_res := pg_temp.emulate_submit_operation(
        'aaaa0000-0000-4000-8000-000000000003', 'SALE_CREATE', 1, v_client_a, 2,
        pg_temp.smoke_operation_hash('SALE_CREATE', 'dddd0000-0000-4000-8000-000000000003', 'A-001', 'SKU-100', -99, NULL),
        'dddd0000-0000-4000-8000-000000000003', 'A-001', 'SKU-100', -99, NULL, 'SMOKE-V021'
    );
    ASSERT (v_res->>'ok')::boolean = false, 'Payload mismatch must fail';
    ASSERT (v_res->'error'->>'code') = 'OPERATION_ID_REUSED', 'Expected OPERATION_ID_REUSED';

    -- TEST 4 [D5 SQL logic]: 20 unique documents submitted 4 times => 20 documents only.
    FOR round_idx IN 1..4 LOOP
        FOR v_i IN 1..20 LOOP
            v_op_id := format('d5000000-0000-4000-8000-%s', lpad(v_i::text, 12, '0'))::uuid;
            v_doc_id := format('d5d00000-0000-4000-8000-%s', lpad(v_i::text, 12, '0'))::uuid;
            v_doc_no := format('D5-%s', v_i);
            v_hash := pg_temp.smoke_operation_hash('SALE_CREATE', v_doc_id, v_doc_no, 'SKU-100', -1, NULL);
            v_res := pg_temp.emulate_submit_operation(
                v_op_id, 'SALE_CREATE', 1, v_client_a, 10 + v_i, v_hash,
                v_doc_id, v_doc_no, 'SKU-100', -1, NULL, 'SMOKE-D5'
            );
            ASSERT (v_res->>'ok')::boolean = true, format('D5 op %s failed', v_i);
        END LOOP;
    END LOOP;
    SELECT count(*) INTO v_doc_cnt FROM document WHERE test_run_id = 'SMOKE-D5';
    ASSERT v_doc_cnt = 20, format('D5 expected 20 docs, got %s', v_doc_cnt);
    SELECT stock_qty INTO v_stock FROM product WHERE sku = 'SKU-100';
    ASSERT v_stock = 17, format('D5 expected stock 17, got %s', v_stock);

    -- TEST 5 [D-OPEN-1]: a valid sale may make stock negative; warning is mandatory.
    v_doc_id := 'dddd0000-0000-4000-8000-000000000099'; v_doc_no := 'A-NEG-01';
    v_hash := pg_temp.smoke_operation_hash('SALE_CREATE', v_doc_id, v_doc_no, 'SKU-100', -20, NULL);
    v_res := pg_temp.emulate_submit_operation(
        'aaaa0000-0000-4000-8000-000000000099', 'SALE_CREATE', 1, v_client_a, 99,
        v_hash, v_doc_id, v_doc_no, 'SKU-100', -20, NULL, 'SMOKE-V021'
    );
    ASSERT (v_res->'result'->>'outcome') = 'APPLIED', 'Negative stock sale must be APPLIED';
    ASSERT (v_res->'result'->'warnings'->0->>'code') = 'NEGATIVE_STOCK_WARNING', 'Missing negative-stock warning';
    SELECT stock_qty INTO v_stock FROM product WHERE sku = 'SKU-100';
    ASSERT v_stock = -3, format('Expected stock -3, got %s', v_stock);

    -- TEST 6 [B6 + migration 003]: a movement with the wrong delta must be rejected.
    SELECT product_id INTO v_pid FROM product WHERE sku = 'SKU-100';
    INSERT INTO processed_operation (operation_id, op_type, branch_id, client_id, client_seq, payload_hash, outcome, result_json, created_at_client, test_run_id)
    VALUES (v_bad_op, 'SALE_CREATE', 1, v_client_a, 500, digest(convert_to('bad-ledger-op','UTF8'),'sha256'), 'APPLIED', '{}'::jsonb, now(), 'SMOKE-B6');
    INSERT INTO document (document_id, document_no, doc_type, branch_id, client_id, operation_id, created_at_client, test_run_id)
    VALUES (v_bad_doc, 'B6-BAD', 'SALE', 1, v_client_a, v_bad_op, now(), 'SMOKE-B6');
    INSERT INTO document_line (document_id, doc_type, line_no, product_id, quantity_delta)
    VALUES (v_bad_doc, 'SALE', 1, v_pid, -4) RETURNING line_id INTO v_bad_line;
    BEGIN
        INSERT INTO inventory_movement (product_id, document_id, line_id, operation_id, branch_id, movement_type, qty_delta, stock_after, stock_version_after)
        VALUES (v_pid, v_bad_doc, v_bad_line, v_bad_op, 1, 'SALE', -5, -8, 999);
        RAISE EXCEPTION 'B6 failed: movement qty_delta did not match document_line';
    EXCEPTION WHEN foreign_key_violation THEN
        NULL;
    END;

    -- TEST 7 [D6]: change feed has contiguous seq and a DOCUMENT event for every committed test document.
    SELECT count(*) INTO v_missing_seq
      FROM generate_series(1, (SELECT last_seq FROM sync_state)) s(seq)
      LEFT JOIN change_log c ON c.seq = s.seq
     WHERE c.seq IS NULL;
    ASSERT v_missing_seq = 0, format('Change feed has %s missing seq values', v_missing_seq);

    SELECT count(*) INTO v_doc_cnt FROM document WHERE test_run_id IN ('SMOKE-V021', 'SMOKE-D5');
    SELECT count(*) INTO v_doc_feed_cnt
      FROM change_log c JOIN processed_operation p ON p.operation_id = c.operation_id
     WHERE c.entity_type = 'DOCUMENT' AND p.test_run_id IN ('SMOKE-V021', 'SMOKE-D5');
    ASSERT v_doc_feed_cnt = v_doc_cnt, format('D6 DOCUMENT feed expected %s events, got %s', v_doc_cnt, v_doc_feed_cnt);

    SELECT count(*) INTO v_product_feed_cnt
      FROM change_log c JOIN processed_operation p ON p.operation_id = c.operation_id
     WHERE c.entity_type = 'PRODUCT' AND p.test_run_id IN ('SMOKE-V021', 'SMOKE-D5');
    ASSERT v_product_feed_cnt = v_doc_cnt, format('Expected one PRODUCT feed event per operation/document, got %s vs %s', v_product_feed_cnt, v_doc_cnt);

    RAISE NOTICE 'ALL SQL LOGIC SMOKE TESTS (v0.2.1-DRAFT) PASSED.';
END $$;

ROLLBACK;
