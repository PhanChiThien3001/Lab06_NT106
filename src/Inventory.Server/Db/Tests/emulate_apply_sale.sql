-- =============================================================================
-- emulate_apply_sale.sql (v0.2.1-DRAFT)
-- Test-only PL/pgSQL simulation. This is NOT the production Server implementation.
-- Requires pgcrypto to be created once by the test runner. SHA-256 is over canonical JSONB {type, body}.
-- =============================================================================
CREATE OR REPLACE FUNCTION pg_temp.smoke_operation_hash(
    p_op_type text, p_doc_id uuid, p_doc_no text, p_sku text, p_delta int, p_note text
) RETURNS bytea
LANGUAGE sql IMMUTABLE
AS $$
    SELECT digest(
        convert_to(
            jsonb_build_object(
                'type', p_op_type,
                'body', CASE
                    WHEN p_op_type = 'SALE_CREATE' THEN
                        jsonb_build_object(
                            'documentId', p_doc_id,
                            'documentNo', p_doc_no,
                            'note', p_note,
                            'lines', jsonb_build_array(jsonb_build_object(
                                'sku', p_sku, 'quantity', abs(p_delta)
                            ))
                        )
                    WHEN p_op_type = 'STOCK_ADJUST' THEN
                        jsonb_build_object(
                            'documentId', p_doc_id,
                            'documentNo', p_doc_no,
                            'reason', p_note,
                            'lines', jsonb_build_array(jsonb_build_object(
                                'sku', p_sku, 'quantityDelta', p_delta
                            ))
                        )
                    ELSE
                        jsonb_build_object('documentId', p_doc_id, 'documentNo', p_doc_no, 'sku', p_sku, 'delta', p_delta, 'note', p_note)
                END
            )::text,
            'UTF8'
        ),
        'sha256'
    );
$$;

CREATE OR REPLACE FUNCTION pg_temp.emulate_submit_operation(
    p_op_id        uuid,
    p_op_type      text,
    p_branch_id    int,
    p_client_id    uuid,
    p_client_seq   bigint,
    p_payload_hash bytea,
    p_doc_id       uuid,
    p_doc_no       text,
    p_sku          text,
    p_delta        int,
    p_note         text DEFAULT NULL,
    p_test_run_id  text DEFAULT NULL
) RETURNS jsonb
LANGUAGE plpgsql
AS $$
DECLARE
    v_inserted       int;
    v_existing_hash  bytea;
    v_existing_res   jsonb;
    v_pid            bigint;
    v_pname          text;
    v_is_active      boolean;
    v_new_stock      int;
    v_new_sver       bigint;
    v_meta_ver       bigint;
    v_doc_type       text;
    v_line_id        bigint;
    v_seq_prod       bigint;
    v_seq_doc        bigint;
    v_branch_code    text;
    v_warnings       jsonb := '[]'::jsonb;
    v_prod_state     jsonb;
    v_doc_state      jsonb;
    v_result         jsonb;
BEGIN
    IF p_op_type = 'SALE_CREATE' THEN
        v_doc_type := 'SALE';
        IF p_delta >= 0 THEN
            RAISE EXCEPTION 'SALE_CREATE requires negative delta, got %', p_delta;
        END IF;
    ELSIF p_op_type = 'STOCK_ADJUST' THEN
        v_doc_type := 'ADJUSTMENT';
        IF p_delta = 0 OR NULLIF(btrim(coalesce(p_note, '')), '') IS NULL THEN
            RAISE EXCEPTION 'STOCK_ADJUST requires non-zero delta and non-empty reason';
        END IF;
    ELSE
        RAISE EXCEPTION 'Unsupported op_type in smoke helper: %', p_op_type;
    END IF;

    IF octet_length(p_payload_hash) <> 32 THEN
        RAISE EXCEPTION 'payload_hash must be SHA-256 (32 bytes)';
    END IF;

    -- 1. Claim the idempotency key. A concurrent duplicate waits for the winner.
    INSERT INTO processed_operation (
        operation_id, op_type, branch_id, client_id, client_seq,
        payload_hash, outcome, result_json, created_at_client, test_run_id
    )
    VALUES (
        p_op_id, p_op_type, p_branch_id, p_client_id, p_client_seq,
        p_payload_hash, 'APPLIED', '{}'::jsonb, now(), p_test_run_id
    )
    ON CONFLICT (operation_id) DO NOTHING;

    GET DIAGNOSTICS v_inserted = ROW_COUNT;

    IF v_inserted = 0 THEN
        SELECT payload_hash, result_json
          INTO v_existing_hash, v_existing_res
          FROM processed_operation
         WHERE operation_id = p_op_id;

        IF v_existing_hash IS DISTINCT FROM p_payload_hash THEN
            INSERT INTO audit_log (event_type, branch_id, client_id, operation_id, entity_type, entity_id, details)
            VALUES ('PAYLOAD_MISMATCH', p_branch_id, p_client_id, p_op_id, 'OPERATION', p_op_id::text,
                    jsonb_build_object('reason', 'Same operationId submitted with different canonical SHA-256 payload'));
            RETURN jsonb_build_object(
                'ok', false,
                'error', jsonb_build_object(
                    'code', 'OPERATION_ID_REUSED',
                    'message', 'OperationId đã được sử dụng với nội dung khác.',
                    'retryable', false
                )
            );
        END IF;

        INSERT INTO audit_log (event_type, branch_id, client_id, operation_id, entity_type, entity_id, details)
        VALUES ('DUPLICATE_REPLAY', p_branch_id, p_client_id, p_op_id, 'OPERATION', p_op_id::text, '{}'::jsonb);

        RETURN jsonb_build_object(
            'ok', true,
            'result', jsonb_set(v_existing_res, '{duplicate}', 'true'::jsonb)
        );
    END IF;

    SELECT branch_code INTO v_branch_code FROM branch WHERE branch_id = p_branch_id;
    SELECT product_id, name, is_active, meta_version
      INTO v_pid, v_pname, v_is_active, v_meta_ver
      FROM product WHERE sku = p_sku FOR UPDATE;

    IF v_pid IS NULL OR NOT v_is_active THEN
        RAISE EXCEPTION 'Unknown or inactive SKU: %', p_sku;
    END IF;

    INSERT INTO document (
        document_id, document_no, doc_type, branch_id, client_id,
        operation_id, created_at_client, note, test_run_id
    )
    VALUES (p_doc_id, p_doc_no, v_doc_type, p_branch_id, p_client_id, p_op_id, now(), p_note, p_test_run_id);

    INSERT INTO document_line (document_id, doc_type, line_no, product_id, quantity_delta)
    VALUES (p_doc_id, v_doc_type, 1, v_pid, p_delta)
    RETURNING line_id INTO v_line_id;

    UPDATE product
       SET stock_qty = stock_qty + p_delta,
           stock_version = stock_version + 1,
           updated_at = now()
     WHERE product_id = v_pid
    RETURNING stock_qty, stock_version INTO v_new_stock, v_new_sver;

    INSERT INTO inventory_movement (
        product_id, document_id, line_id, operation_id, branch_id,
        movement_type, qty_delta, stock_after, stock_version_after
    )
    VALUES (v_pid, p_doc_id, v_line_id, p_op_id, p_branch_id, v_doc_type, p_delta, v_new_stock, v_new_sver);

    IF v_new_stock < 0 THEN
        v_warnings := jsonb_build_array(jsonb_build_object(
            'code', 'NEGATIVE_STOCK_WARNING', 'sku', p_sku, 'stockQty', v_new_stock
        ));
        INSERT INTO audit_log (event_type, branch_id, client_id, operation_id, entity_type, entity_id, details)
        VALUES ('NEGATIVE_STOCK', p_branch_id, p_client_id, p_op_id, 'PRODUCT', p_sku, jsonb_build_object('stockQty', v_new_stock));
    END IF;

    UPDATE sync_state SET last_seq = last_seq + 2 WHERE id = 1
    RETURNING last_seq - 1, last_seq INTO v_seq_prod, v_seq_doc;

    v_prod_state := jsonb_build_object(
        'productId', v_pid, 'sku', p_sku, 'name', v_pname, 'stockQty', v_new_stock,
        'stockVersion', v_new_sver, 'metaVersion', v_meta_ver, 'isActive', v_is_active, 'updatedAt', now()
    );

    v_doc_state := jsonb_build_object(
        'documentId', p_doc_id, 'documentNo', p_doc_no, 'docType', v_doc_type,
        'branchId', p_branch_id, 'branchCode', v_branch_code, 'operationId', p_op_id,
        'createdAtClient', now(), 'receivedAt', now(), 'note', p_note,
        'lines', jsonb_build_array(jsonb_build_object(
            'lineNo', 1, 'sku', p_sku, 'productName', v_pname, 'quantityDelta', p_delta
        ))
    );

    INSERT INTO change_log (seq, entity_type, entity_id, payload, operation_id)
    VALUES
        (v_seq_prod, 'PRODUCT', v_pid::text, v_prod_state, p_op_id),
        (v_seq_doc, 'DOCUMENT', p_doc_id::text, v_doc_state, p_op_id);

    v_result := jsonb_build_object(
        'operationId', p_op_id, 'outcome', 'APPLIED', 'duplicate', false,
        'processedAt', now(), 'documentId', p_doc_id,
        'firstSeq', v_seq_prod, 'lastSeq', v_seq_doc,
        'products', jsonb_build_array(v_prod_state), 'warnings', v_warnings,
        'reject', null, 'conflict', null
    );

    UPDATE processed_operation
       SET outcome = 'APPLIED', result_json = v_result,
           first_change_seq = v_seq_prod, last_change_seq = v_seq_doc
     WHERE operation_id = p_op_id;

    RETURN jsonb_build_object('ok', true, 'result', v_result);
END;
$$;

-- Wrapper for concurrent test. DocumentId is distinct but deterministic; the full payload is stable per OperationId.
CREATE OR REPLACE FUNCTION pg_temp.apply_sale(
    p_op_id uuid, p_sku text, p_qty int, p_branch_id int, p_client_id uuid, p_test_run_id text DEFAULT NULL
) RETURNS text
LANGUAGE plpgsql
AS $$
DECLARE
    v_doc_id uuid := md5(p_op_id::text || ':document')::uuid; -- deterministic and distinct from OperationId
    v_doc_no text := 'CONC-' || left(p_op_id::text, 8);
    v_delta int := -p_qty;
    v_hash bytea;
    v_res jsonb;
BEGIN
    v_hash := pg_temp.smoke_operation_hash('SALE_CREATE', v_doc_id, v_doc_no, p_sku, v_delta, NULL);
    v_res := pg_temp.emulate_submit_operation(
        p_op_id, 'SALE_CREATE', p_branch_id, p_client_id, 1, v_hash,
        v_doc_id, v_doc_no, p_sku, v_delta, NULL, p_test_run_id
    );
    IF (v_res->>'ok')::boolean = false THEN RETURN v_res->'error'->>'code'; END IF;
    IF (v_res->'result'->>'duplicate')::boolean THEN RETURN 'DUPLICATE'; END IF;
    RETURN v_res->'result'->>'outcome';
END;
$$;
