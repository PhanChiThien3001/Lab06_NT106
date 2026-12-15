-- =============================================================================
-- 001_initial_schema.sql  —  Lab 6 Đề A: Kho hàng ngoại tuyến
-- DBMS đề xuất: PostgreSQL 16+ (quyết định [ĐX] D-DB-1, chờ nhóm xác nhận)
-- Tài liệu đi kèm: docs/DATABASE_SCHEMA.md   |   Giao thức: docs/INTEGRATION_CONTRACT.md
-- Chạy: psql -v ON_ERROR_STOP=1 -d <db> -f 001_initial_schema.sql
-- File tự chạy trong 1 transaction: lỗi giữa chừng => không để lại schema dở dang.
-- =============================================================================
BEGIN;

CREATE TABLE schema_migrations (
    version     text        PRIMARY KEY,
    description text        NOT NULL,
    applied_at  timestamptz NOT NULL DEFAULT now()
);

-- ---------------------------------------------------------------------------
-- Danh mục chi nhánh / tài khoản / thiết bị client
-- ---------------------------------------------------------------------------
CREATE TABLE branch (
    branch_id   integer     GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    branch_code text        NOT NULL UNIQUE CHECK (branch_code ~ '^[A-Za-z0-9_-]{1,32}$'),
    name        text        NOT NULL,
    is_active   boolean     NOT NULL DEFAULT true,
    created_at  timestamptz NOT NULL DEFAULT now()
);

CREATE TABLE user_account (
    user_id       integer     GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    username      text        NOT NULL UNIQUE CHECK (username = lower(username) AND length(username) BETWEEN 1 AND 64),
    password_hash text        NOT NULL,            -- PBKDF2 (định dạng do server quy định), KHÔNG lưu plaintext
    branch_id     integer     NOT NULL REFERENCES branch(branch_id),
    is_active     boolean     NOT NULL DEFAULT true,
    created_at    timestamptz NOT NULL DEFAULT now()
);

CREATE TABLE client_device (
    client_id      uuid        PRIMARY KEY,         -- ClientId do client tự sinh 1 lần, lưu bền ở máy client
    branch_id      integer     NOT NULL REFERENCES branch(branch_id),
    device_name    text,
    first_seen_at  timestamptz NOT NULL DEFAULT now(),
    last_seen_at   timestamptz NOT NULL DEFAULT now(),
    last_remote_ip text
);

-- ---------------------------------------------------------------------------
-- Sản phẩm
--   stock_version : tăng +1 mỗi lần tồn đổi        (client dùng chống event trùng/lệch thứ tự)
--   meta_version  : tăng +1 mỗi lần metadata đổi   (khóa lạc quan cho phát hiện xung đột tên - D4)
--   Hai version tách riêng để bán hàng (đổi tồn) KHÔNG gây xung đột với đổi tên.
-- stock_qty KHÔNG có CHECK >= 0: chính sách tồn âm là [CHỜ] D-OPEN-1 (xem contract).
-- ---------------------------------------------------------------------------
CREATE TABLE product (
    product_id    bigint      GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    sku           text        NOT NULL UNIQUE CHECK (sku ~ '^[A-Z0-9][A-Z0-9._-]{0,63}$'),
    name          text        NOT NULL CHECK (length(btrim(name)) BETWEEN 1 AND 200),
    stock_qty     integer     NOT NULL DEFAULT 0,
    stock_version bigint      NOT NULL DEFAULT 0 CHECK (stock_version >= 0),
    meta_version  bigint      NOT NULL DEFAULT 1 CHECK (meta_version >= 1),
    is_active     boolean     NOT NULL DEFAULT true,
    created_at    timestamptz NOT NULL DEFAULT now(),
    updated_at    timestamptz NOT NULL DEFAULT now()
);

-- ---------------------------------------------------------------------------
-- Idempotency: mỗi OperationId được xử lý đúng 1 lần.  PRIMARY KEY = unique constraint bắt buộc.
-- result_json lưu NGUYÊN phản hồi lần đầu để replay y hệt khi client gửi lại.
-- ---------------------------------------------------------------------------
CREATE TABLE processed_operation (
    operation_id      uuid        PRIMARY KEY,
    op_type           text        NOT NULL CHECK (op_type IN
                        ('SALE_CREATE','STOCK_RECEIPT','STOCK_ADJUST','PRODUCT_CREATE','PRODUCT_RENAME','CONFLICT_RESOLVE')),
    branch_id         integer     NOT NULL REFERENCES branch(branch_id),
    client_id         uuid        NOT NULL REFERENCES client_device(client_id),
    client_seq        bigint,
    payload_hash      bytea       NOT NULL CHECK (octet_length(payload_hash) = 32),   -- SHA-256 body chuẩn hóa
    outcome           text        NOT NULL CHECK (outcome IN ('APPLIED','REJECTED','CONFLICT')),
    result_json       jsonb       NOT NULL,
    first_change_seq  bigint,
    last_change_seq   bigint,
    created_at_client timestamptz NOT NULL,
    received_at       timestamptz NOT NULL DEFAULT now(),
    test_run_id       text,
    CHECK ((first_change_seq IS NULL) = (last_change_seq IS NULL))
);
CREATE INDEX ix_processed_operation_client_seq ON processed_operation (client_id, client_seq);
CREATE INDEX ix_processed_operation_test_run   ON processed_operation (test_run_id) WHERE test_run_id IS NOT NULL;

-- ---------------------------------------------------------------------------
-- Phiếu (bán / nhập / điều chỉnh) và chi tiết
-- ---------------------------------------------------------------------------
CREATE TABLE document (
    document_id       uuid        PRIMARY KEY,                       -- client sinh
    document_no       text        NOT NULL,                          -- số phiếu hiển thị, client sinh; KHÔNG unique (xem DATABASE_SCHEMA.md)
    doc_type          text        NOT NULL CHECK (doc_type IN ('SALE','RECEIPT','ADJUSTMENT')),
    branch_id         integer     NOT NULL REFERENCES branch(branch_id),
    client_id         uuid        NOT NULL REFERENCES client_device(client_id),
    operation_id      uuid        NOT NULL UNIQUE REFERENCES processed_operation(operation_id),  -- 1 operation <-> tối đa 1 phiếu
    created_at_client timestamptz NOT NULL,
    received_at       timestamptz NOT NULL DEFAULT now(),
    note              text,
    test_run_id       text,
    UNIQUE (document_id, doc_type)                                   -- để document_line tham chiếu (document_id, doc_type)
);
CREATE INDEX ix_document_branch_received ON document (branch_id, received_at);
CREATE INDEX ix_document_test_run        ON document (test_run_id) WHERE test_run_id IS NOT NULL;
CREATE INDEX ix_document_no              ON document (document_no);

CREATE TABLE document_line (
    line_id        bigint   GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    document_id    uuid     NOT NULL,
    doc_type       text     NOT NULL,                                -- bản sao để CHECK dấu của delta
    line_no        smallint NOT NULL CHECK (line_no > 0),
    product_id     bigint   NOT NULL REFERENCES product(product_id),
    quantity_delta integer  NOT NULL CHECK (quantity_delta <> 0),    -- ĐÃ có dấu: tác động lên tồn (bán = âm)
    FOREIGN KEY (document_id, doc_type) REFERENCES document (document_id, doc_type) ON DELETE RESTRICT,
    UNIQUE (document_id, line_no),
    UNIQUE (document_id, product_id),                                -- 1 SKU / 1 dòng / 1 phiếu
    CHECK ( (doc_type = 'SALE'    AND quantity_delta < 0)
         OR (doc_type = 'RECEIPT' AND quantity_delta > 0)
         OR  doc_type = 'ADJUSTMENT' )
);
CREATE INDEX ix_document_line_product ON document_line (product_id);

-- ---------------------------------------------------------------------------
-- Sổ cái biến động tồn.  Đối soát: product.stock_qty = SUM(qty_delta) theo product.
-- OPENING = tồn đầu kỳ/seed (không thuộc phiếu).
-- ---------------------------------------------------------------------------
CREATE TABLE inventory_movement (
    movement_id         bigint      GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    product_id          bigint      NOT NULL REFERENCES product(product_id),
    document_id         uuid        REFERENCES document(document_id),
    line_id             bigint      UNIQUE REFERENCES document_line(line_id),
    operation_id        uuid        REFERENCES processed_operation(operation_id),
    branch_id           integer     REFERENCES branch(branch_id),
    movement_type       text        NOT NULL CHECK (movement_type IN ('OPENING','SALE','RECEIPT','ADJUSTMENT')),
    qty_delta           integer     NOT NULL CHECK (qty_delta <> 0),
    stock_after         integer     NOT NULL,
    stock_version_after bigint      NOT NULL,
    occurred_at         timestamptz NOT NULL DEFAULT now(),
    CHECK ((movement_type = 'OPENING') = (line_id IS NULL AND document_id IS NULL))
);
CREATE INDEX ix_inventory_movement_product ON inventory_movement (product_id, movement_id);

-- ---------------------------------------------------------------------------
-- Xung đột metadata (D4) và audit
-- ---------------------------------------------------------------------------
CREATE TABLE conflict_log (
    conflict_id                uuid        PRIMARY KEY,
    product_id                 bigint      NOT NULL REFERENCES product(product_id),
    field_name                 text        NOT NULL CHECK (field_name IN ('name')),
    operation_id               uuid        NOT NULL UNIQUE REFERENCES processed_operation(operation_id),  -- op gây xung đột
    branch_id                  integer     NOT NULL REFERENCES branch(branch_id),
    client_id                  uuid        NOT NULL REFERENCES client_device(client_id),
    base_version               bigint      NOT NULL,
    base_value                 text,
    local_value                text        NOT NULL,
    server_value               text        NOT NULL,
    server_version             bigint      NOT NULL,
    status                     text        NOT NULL DEFAULT 'OPEN' CHECK (status IN ('OPEN','RESOLVED')),
    resolution                 text        CHECK (resolution IN ('KEEP_SERVER','KEEP_LOCAL','CUSTOM')),
    resolved_value             text,
    resolved_by_operation_id   uuid        UNIQUE REFERENCES processed_operation(operation_id),
    detected_at                timestamptz NOT NULL DEFAULT now(),
    resolved_at                timestamptz,
    CHECK (
        (status = 'OPEN' AND resolution IS NULL AND resolved_value IS NULL
                         AND resolved_by_operation_id IS NULL AND resolved_at IS NULL)
     OR (status = 'RESOLVED' AND resolution IS NOT NULL AND resolved_value IS NOT NULL
                         AND resolved_by_operation_id IS NOT NULL AND resolved_at IS NOT NULL)
    )
);
CREATE INDEX ix_conflict_log_open ON conflict_log (branch_id, detected_at) WHERE status = 'OPEN';

CREATE TABLE audit_log (
    audit_id     bigint      GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    occurred_at  timestamptz NOT NULL DEFAULT now(),
    event_type   text        NOT NULL CHECK (event_type IN
                   ('CLIENT_REGISTERED','CONFLICT_DETECTED','CONFLICT_REFRESHED','CONFLICT_RESOLVED',
                    'OP_REJECTED','DUPLICATE_REPLAY','NEGATIVE_STOCK','PAYLOAD_MISMATCH')),
    branch_id    integer     REFERENCES branch(branch_id),
    client_id    uuid,
    operation_id uuid,
    entity_type  text,
    entity_id    text,
    details      jsonb       NOT NULL DEFAULT '{}'::jsonb
);
CREATE INDEX ix_audit_log_event_time ON audit_log (event_type, occurred_at);
CREATE INDEX ix_audit_log_operation  ON audit_log (operation_id) WHERE operation_id IS NOT NULL;

-- ---------------------------------------------------------------------------
-- Change feed + bộ đếm seq toàn cục
--   sync_state: 1 dòng. UPDATE ... SET last_seq = last_seq + n khóa dòng đến khi commit
--   => thứ tự seq == thứ tự commit, không thủng số (rollback trả lại số).
--   data_epoch: đổi khi DB bị reset/restore => client biết phải bootstrap lại.
-- ---------------------------------------------------------------------------
CREATE TABLE sync_state (
    id         smallint PRIMARY KEY DEFAULT 1 CHECK (id = 1),
    last_seq   bigint   NOT NULL DEFAULT 0 CHECK (last_seq >= 0),
    data_epoch uuid     NOT NULL DEFAULT gen_random_uuid()
);
INSERT INTO sync_state (id) VALUES (1);

CREATE TABLE change_log (
    seq          bigint      PRIMARY KEY CHECK (seq > 0),
    entity_type  text        NOT NULL CHECK (entity_type IN ('PRODUCT')),
    entity_id    bigint      NOT NULL,
    payload      jsonb       NOT NULL,          -- trạng thái ĐẦY ĐỦ của entity sau thay đổi (upsert tuyệt đối)
    operation_id uuid        REFERENCES processed_operation(operation_id),
    created_at   timestamptz NOT NULL DEFAULT now()
);
CREATE INDEX ix_change_log_entity ON change_log (entity_type, entity_id, seq);

INSERT INTO schema_migrations (version, description)
VALUES ('001', 'initial schema: branch, product, document, ledger, idempotency, conflict, audit, change feed');

COMMIT;
