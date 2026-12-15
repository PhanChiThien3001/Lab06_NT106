# DATABASE SCHEMA — Lab 6 Đề A: Kho hàng ngoại tuyến

| | |
|---|---|
| **Phiên bản** | `0.2.1-DRAFT` |
| **DBMS** | PostgreSQL 16+ — **`[ĐÃ CHỐT]` D-DB-1** |
| **Migrations** | `src/Inventory.Server/Db/Migrations/001_initial_schema.sql`, `002_v0_2_contract_and_ledger_fixes.sql`, `003_ledger_exact_payload_constraints.sql` |
| **Giao thức** | `docs/INTEGRATION_CONTRACT.md` |
| **Tác giả** | Thành viên 1 |

Nhãn: **`[ĐỀ]`** = yêu cầu đề bài (qua RTM/Test Cases) · **`[ĐX]`** = thiết kế đề xuất · **`[CHỜ]`** = chưa chốt.

> Nguồn `[ĐỀ]` là `requirements_traceability_matrix_lab_6_a.md` và `test_cases_lab_6_a.md`; PDF đề gốc chưa được cung cấp cho tác giả — cần đối chiếu.

---

## 1. Yêu cầu của đề ảnh hưởng tới schema `[ĐỀ]`

| Yêu cầu | Hệ quả thiết kế |
|---|---|
| Server dùng **CSDL thật** (REQ-ARCH-002) | Một RDBMS thật; không RAM/JSON làm DB trung tâm |
| Không mất / không nhân đôi phiếu, không ghi đè im lặng (REQ-SYNC-001) | `processed_operation` (idempotency), delta tồn, `conflict_log` + `audit_log` |
| D3: 45 − 5 − 3 = 37 | Cập nhật tồn bằng `stock_qty = stock_qty + delta` nguyên tử; sổ cái để đối soát |
| D4: xung đột phải có audit (`BaseValue`, `LocalValue`, `ServerValue`, thời điểm, người/quy tắc) | `conflict_log` giữ đủ các cột đó |
| D5: đúng 20 phiếu, đếm được bằng SQL | `document` + `test_run_id`; PK/UNIQUE trên `operation_id` |
| D6: client mới tải toàn bộ | `change_log` + `sync_state`, snapshot PRODUCT + DOCUMENT và chi tiết `document_line` |
| Test Plan: reset/đánh dấu đợt test | `test_run_id`, `data_epoch` |

Mọi chi tiết còn lại (tên bảng, kiểu cột, cách cấp `seq`...) là **`[ĐX]`**.

---

## 2. Sơ đồ quan hệ (ER)

```
branch ──< user_account
   │
   ├──< client_device ───────────────┐
   │                                 │
   ├──< processed_operation >────────┤ (branch_id, client_id)
   │        │ 1                      │
   │        │                        │
   │        ├── 0..1 ── document ──< document_line >── product
   │        │               │             │ 1            │ 1
   │        │               │             └── 0..1 ──┐   │
   │        │               └─────────────────< inventory_movement >┘
   │        ├── 0..1 ── conflict_log >── product       (operation_id, resolved_by_operation_id)
   │        └──< change_log (operation_id, nullable)
   │
sync_state (1 dòng: last_seq, data_epoch)        audit_log (nhật ký độc lập)
```

Ký hiệu: `──<` một-nhiều; `── 0..1 ──` một-không-hoặc-một.

---

## 3. Mô tả bảng, khoá và ràng buộc

### 3.1 `branch` — chi nhánh
| Cột | Kiểu | Ghi chú |
|---|---|---|
| `branch_id` | integer identity | **PK** |
| `branch_code` | text | **UNIQUE**, `^[A-Za-z0-9_-]{1,32}$` (vd `BR-A`) |
| `name`, `is_active`, `created_at` | | |

### 3.2 `user_account`
`user_id` (PK) · `username` (**UNIQUE**, chữ thường) · `password_hash` (PBKDF2, không lưu rõ) · `branch_id` (**FK → branch**) · `is_active`.
Mỗi tài khoản gắn đúng 1 chi nhánh `[CHỜ D-OPEN-4]`.

### 3.3 `client_device`
`client_id` uuid (**PK**, do client sinh) · `branch_id` (**FK → branch**) · `device_name` · `first_seen_at` · `last_seen_at` · `last_remote_ip`.
Server tạo dòng này ở lần `session.hello` đầu tiên của ClientId (ghi `audit_log CLIENT_REGISTERED`). Nếu ClientId đã gắn chi nhánh khác ⇒ `CLIENT_BRANCH_MISMATCH`.

### 3.4 `product`
| Cột | Kiểu | Ràng buộc / ý nghĩa |
|---|---|---|
| `product_id` | bigint identity | **PK** |
| `sku` | text | **UNIQUE NOT NULL**, `CHECK ^[A-Z0-9][A-Z0-9._-]{0,63}$` |
| `name` | text | `CHECK 1..200 ký tự sau trim` |
| `stock_qty` | integer | Tồn hiện tại. Cho phép âm (`D-OPEN-1`); khi `< 0` trả `NEGATIVE_STOCK_WARNING` trên wire và ghi `audit_log` (`NEGATIVE_STOCK`). |
| `stock_version` | bigint | +1 mỗi lần tồn đổi (client dùng để loại event cũ/trùng) |
| `meta_version` | bigint | ≥ 1, +1 mỗi lần tên/metadata đổi (**khoá lạc quan D4**) |
| `is_active`, `created_at`, `updated_at` | | |

*Vì sao hai version?* Nếu dùng một `version` chung thì mỗi phiếu bán sẽ làm hỏng điều kiện `baseVersion` của một thao tác đổi tên không liên quan ⇒ xung đột giả. Tách riêng thì bán hàng (stock) không bao giờ gây xung đột với đổi tên (meta), còn hai lần đổi tên đồng thời thì **luôn** phát hiện được.

### 3.5 `processed_operation` — bảng idempotency (trái tim chống trùng)
| Cột | Ghi chú |
|---|---|
| `operation_id` uuid | **PRIMARY KEY** — *đây* là "unique constraint ở DB" mà đề/prompt yêu cầu; không dựa vào bộ nhớ RAM |
| `op_type` | `CHECK IN (SALE_CREATE, STOCK_RECEIPT, STOCK_ADJUST, PRODUCT_CREATE, PRODUCT_RENAME, CONFLICT_RESOLVE)` |
| `branch_id`, `client_id` | **FK** (client_device, branch) |
| `client_seq` | thứ tự outbox (audit) |
| `payload_hash` | bytea(32): SHA-256 của `type + body` đã chuẩn hoá (khoá sắp xếp, bỏ khoảng trắng) do **server** tính ⇒ phát hiện `OPERATION_ID_REUSED` |
| `outcome` | `APPLIED` / `REJECTED` / `CONFLICT` |
| `result_json` | **nguyên văn** `result` lần đầu ⇒ replay chính xác khi client gửi lại |
| `first_change_seq`, `last_change_seq` | khoảng seq tạo ra (cùng NULL hoặc cùng có giá trị) |
| `created_at_client`, `received_at`, `test_run_id` | |

Cả `REJECTED` và `CONFLICT` đều được ghi (và commit) để gửi lại vẫn ra đúng kết quả cũ. **Lỗi tạm thời không ghi gì** (rollback) ⇒ gửi lại được xử lý như lần đầu.

### 3.6 `document` — phiếu (bán / nhập / điều chỉnh)
| Cột | Ghi chú |
|---|---|
| `document_id` uuid | **PK** (client sinh) |
| `document_no` | số phiếu hiển thị; **không UNIQUE** — client offline tự đánh số, một lỗi đánh trùng số không được làm *mất* phiếu hợp lệ. Chỉ có index để tra cứu |
| `doc_type` | `SALE` / `RECEIPT` / `ADJUSTMENT` |
| `branch_id`, `client_id` | **FK** |
| `operation_id` | **UNIQUE NOT NULL, FK → processed_operation** ⇒ 1 operation ↔ tối đa 1 phiếu. Lưới an toàn thứ hai chống trùng phiếu |
| `UNIQUE (document_id, doc_type)` | để `document_line` tham chiếu tổ hợp |
| `created_at_client`, `received_at`, `note`, `test_run_id` | |

### 3.7 `document_line` — chi tiết phiếu
| Cột | Ghi chú |
|---|---|
| `line_id` | **PK** identity |
| `(document_id, doc_type)` | **FK tổ hợp → document**, `ON DELETE RESTRICT` |
| `line_no` | `> 0`, **UNIQUE (document_id, line_no)** |
| `product_id` | **FK → product**; **UNIQUE (document_id, product_id)** (1 SKU / phiếu) |
| `quantity_delta` | integer `≠ 0`, **đã có dấu** = tác động lên tồn |
| `CHECK` dấu theo loại | `SALE ⇒ delta < 0`, `RECEIPT ⇒ delta > 0`, `ADJUSTMENT` tuỳ ý. Dùng `doc_type` sao chép + FK tổ hợp để DB tự bảo đảm (không cần trigger) |

### 3.8 `inventory_movement` — sổ cái biến động tồn `[ĐX]` (khuyến nghị trong prompt)
`movement_id` (PK) · `product_id` (FK) · `document_id` (FK, NULL cho OPENING) · `line_id` (**UNIQUE**, FK, NULL cho OPENING) · `operation_id` (FK) · `branch_id` (FK) · `movement_type` (`OPENING/SALE/RECEIPT/ADJUSTMENT`) · `qty_delta` (≠ 0) · `stock_after` · `stock_version_after` · `occurred_at`.

* `chk_inventory_movement_doc_link` (Migration `002`) và `chk_inventory_movement_doc_link_v3` (Migration `003`): `OPENING` phải có document/line/operation/branch NULL và delta dương; các movement nghiệp vụ bắt buộc các liên kết này NOT NULL.
* `fk_inventory_movement_line_payload_exact` (Migration `003`): composite FK bao gồm cả `qty_delta`, bảo đảm movement trỏ đúng dòng, phiếu, sản phẩm, loại chứng từ **và đúng delta**.
* `fk_inventory_movement_document_owner_exact` (Migration `003`): bảo đảm document, operation và branch trên movement khớp cùng một phiếu.
* **Bất biến đối soát:** với mỗi sản phẩm, `product.stock_qty = Σ qty_delta`. Dùng làm bằng chứng cho D3 (`verify_queries.sql` Q4 phải trả 0 dòng).

### 3.9 `conflict_log` — xung đột (D4)
| Cột | Ghi chú |
|---|---|
| `conflict_id` | **PK** |
| `product_id` | **FK**; `field_name CHECK IN ('name')` (v1) |
| `operation_id` | **UNIQUE FK** → op gây xung đột |
| `branch_id`, `client_id` | **FK** — bên bị xung đột |
| `base_version`, `base_value` | điều client đã thấy |
| `local_value` | điều client muốn ghi |
| `server_value`, `server_version` | giá trị server tại thời điểm phát hiện (cập nhật khi `CONFLICT_REFRESHED`) |
| `status` | `OPEN` / `RESOLVED` |
| `resolution` | `KEEP_SERVER` / `KEEP_LOCAL` (Migration `002` bỏ `CUSTOM` theo `D-OPEN-2`) |
| `resolved_value`, `resolved_by_operation_id` (**UNIQUE FK**), `detected_at`, `resolved_at` | |
| `CHECK` trạng thái | `OPEN ⇒` các cột resolve đều NULL; `RESOLVED ⇒` đều NOT NULL |

Có đủ `BaseValue / LocalValue / ServerValue`, thời điểm và quyết định — khớp "bằng chứng" của TC-D4-001.

### 3.10 `audit_log`
`audit_id` (PK) · `occurred_at` · `event_type` (`CLIENT_REGISTERED`, `CONFLICT_DETECTED`, `CONFLICT_REFRESHED`, `CONFLICT_RESOLVED`, `OP_REJECTED`, `DUPLICATE_REPLAY`, `NEGATIVE_STOCK`, `PAYLOAD_MISMATCH`) · `branch_id`, `client_id`, `operation_id` · `entity_type`, `entity_id` · `details` jsonb.
`DUPLICATE_REPLAY` cho phép đếm "client đã gửi lại bao nhiêu lần" — bằng chứng chống trùng cho D5/TC-PERSIST-001.

### 3.11 `sync_state` và `change_log` — change feed
* `sync_state`: **đúng 1 dòng** (`CHECK id = 1`): `last_seq` (bộ đếm toàn cục), `data_epoch` (uuid, đổi khi DB reset/restore).
* `change_log`: `seq` (**PK**, `> 0`) · `entity_type` (`PRODUCT` / `DOCUMENT` — Migration `002`, `D-OPEN-3`) · `entity_id` (`text`: `product_id::text` hoặc `document_id::text`) · `payload` jsonb (**trạng thái đầy đủ** sau thay đổi: `ProductState` hoặc `DocumentState`) · `operation_id` (FK) · `created_at`.
* Index `ix_document_snapshot_page ON document (received_at ASC, document_id ASC)` (Migration `002`) phục vụ phân trang keyset ổn định cho lịch sử phiếu trong D6 snapshot.

### 3.12 `schema_migrations`
`version` (PK) · `description` · `applied_at`.

---

## 4. Bản đồ bảng ↔ yêu cầu

| Yêu cầu | Bảng/ràng buộc chịu trách nhiệm |
|---|---|
| Chống trùng phiếu khi gửi lại | `processed_operation.operation_id` PK; `document.operation_id` UNIQUE |
| Không mất phiếu khi sync đứt | Giao dịch 1-operation-1-commit + ACK sau commit (§5); client giữ outbox đến khi có ACK |
| Hai chi nhánh cùng trừ tồn đúng | `UPDATE … stock_qty = stock_qty + delta` + `FOR UPDATE` + sổ cái |
| Xung đột tên | `product.meta_version` + `conflict_log` + `audit_log` |
| Client mới tải snapshot | `sync_state.last_seq` + `change_log` + `product` và `document`/`document_line` (keyset riêng cho PRODUCT và DOCUMENT) |
| Push event sau commit | `change_log` ghi PRODUCT và DOCUMENT **trong** transaction; broadcaster đọc từ `change_log` sau commit |

---

## 5. Giao dịch (transaction) — thuật toán chuẩn `[ĐX]`

Mức cô lập: **READ COMMITTED** (mặc định PostgreSQL) là đủ, vì mọi thay đổi tồn là `UPDATE` nguyên tử trên dòng đã khoá và chống trùng dựa vào PK. Mỗi operation = **một transaction** riêng. Nếu gặp `40P01` (deadlock) hoặc `40001` (serialization) ⇒ server tự thử lại tối đa 3 lần trước khi trả `INTERNAL retryable`.

**Thứ tự khoá cố định** (tránh deadlock): ① `processed_operation` (qua INSERT) → ② các dòng `product` `ORDER BY product_id` → ③ `sync_state` (cuối cùng, giữ đến commit).

### 5.1 `SALE_CREATE` / `STOCK_RECEIPT` / `STOCK_ADJUST`

```
BEGIN;
-- 0. (ngoài DB) kiểm tra cú pháp body; sai => đường REJECTED (§5.5)

-- 1. Chiếm OperationId. Nếu transaction khác đang giữ cùng khoá, lệnh này CHỜ nó commit/rollback.
INSERT INTO processed_operation (operation_id, op_type, branch_id, client_id, client_seq, payload_hash,
                                 outcome, result_json, created_at_client, test_run_id)
VALUES ($op, $type, $branch, $client, $cseq, $hash, 'APPLIED', '{}'::jsonb, $created, $run)   -- outcome 'APPLIED' chỉ là TẠM TRONG TRANSACTION
ON CONFLICT (operation_id) DO NOTHING;
--   rows = 0  => DUPLICATE: SELECT payload_hash, result_json ...;
--                hash khác  => rollback, trả OPERATION_ID_REUSED (+ audit PAYLOAD_MISMATCH)
--                hash giống => ghi audit DUPLICATE_REPLAY, COMMIT, trả result_json với duplicate=true. KẾT THÚC.

-- 2. Khoá các dòng sản phẩm theo thứ tự cố định
SELECT product_id, sku, is_active FROM product WHERE sku = ANY($skus) ORDER BY product_id FOR UPDATE;
--   thiếu SKU/không active => ROLLBACK, rồi ghi REJECTED ở transaction riêng (§5.5)

-- 3. Phiếu + dòng
INSERT INTO document (document_id, document_no, doc_type, branch_id, client_id, operation_id, created_at_client, note, test_run_id) ...;
INSERT INTO document_line (document_id, doc_type, line_no, product_id, quantity_delta) ... RETURNING line_id;

-- 4. Cập nhật tồn bằng DELTA nguyên tử (không bao giờ SET stock_qty = <số tuyệt đối>)
UPDATE product SET stock_qty = stock_qty + $delta, stock_version = stock_version + 1, updated_at = now()
 WHERE product_id = $pid RETURNING stock_qty, stock_version, ...;
INSERT INTO inventory_movement (product_id, document_id, line_id, operation_id, branch_id, movement_type,
                                qty_delta, stock_after, stock_version_after) ...;
--   stock_qty < 0 => thêm warning NEGATIVE_STOCK_WARNING trên wire + audit event NEGATIVE_STOCK [ĐÃ CHỐT D-OPEN-1]

-- 5. Cấp seq cho N sản phẩm đổi + 1 phiếu mới (N + 1) + ghi change_log
UPDATE sync_state SET last_seq = last_seq + ($n + 1) WHERE id = 1 RETURNING last_seq; -- giữ khoá hàng này tới COMMIT
INSERT INTO change_log (seq, entity_type, entity_id, payload, operation_id) ...;        -- ProductState + DocumentState đầy đủ

-- 6. Chốt kết quả để replay
UPDATE processed_operation SET outcome='APPLIED', result_json=$result, first_change_seq=$s1, last_change_seq=$sN
 WHERE operation_id = $op;
COMMIT;
-- 7. CHỈ SAU COMMIT: gửi op.submit.result cho client; báo broadcaster có change mới.
```

Phần cốt lõi đã được **chạy thật** bằng PL/pgSQL mô phỏng (`Db/Tests/emulate_apply_sale.sql`) — xem §8.

### 5.2 `PRODUCT_CREATE`
`INSERT INTO product … ON CONFLICT (sku) DO NOTHING RETURNING …`; 0 dòng ⇒ `REJECTED DUPLICATE_SKU`. Sau đó cấp `seq` + `change_log` như bước 5. (Bước 1 và 6 vẫn áp dụng.)

### 5.3 `PRODUCT_RENAME` (D4)
```
BEGIN;
-- bước 1 (chiếm OperationId) như §5.1
SELECT product_id, name, meta_version FROM product WHERE sku = $sku FOR UPDATE;
IF base_version = meta_version THEN
    UPDATE product SET name=$new, meta_version=meta_version+1, updated_at=now() WHERE product_id=$pid;
    -- cấp seq, change_log, chốt result  => APPLIED
ELSIF $new = name THEN
    -- không xung đột thật: APPLIED, không đổi version
ELSE
    INSERT INTO conflict_log (...status 'OPEN', base/local/server value & version...);
    INSERT INTO audit_log (event_type='CONFLICT_DETECTED', ...);
    UPDATE processed_operation SET outcome='CONFLICT', result_json=$conflictResult WHERE operation_id=$op;
    -- KHÔNG đổi product, KHÔNG cấp seq
END IF;
COMMIT;
```

### 5.4 `CONFLICT_RESOLVE`
```
BEGIN;
-- bước 1 như §5.1
SELECT … FROM conflict_log WHERE conflict_id=$cid FOR UPDATE;   -- phải OPEN, cùng chi nhánh
SELECT … FROM product WHERE product_id=… FOR UPDATE;
KEEP_SERVER:   conflict_log -> RESOLVED (resolved_value = tên server); product không đổi.
KEEP_LOCAL:
   meta_version = $baseVersion ? UPDATE product SET name=…, meta_version+1; seq + change_log; conflict -> RESOLVED
                               : conflict_log.server_value/server_version làm mới + audit CONFLICT_REFRESHED; outcome 'CONFLICT'
audit_log CONFLICT_RESOLVED; chốt result; COMMIT;
```

### 5.5 Đường `REJECTED` (từ chối vĩnh viễn)
Transaction mới: `INSERT processed_operation (…outcome 'REJECTED', result_json=…)` + `audit_log OP_REJECTED`, `COMMIT`. Nhờ vậy gửi lại cùng `operationId` nhận lại đúng `REJECTED` (không phải xử lý lại). Race: nếu giữa hai bước có request khác cùng `operationId` thắng thì `ON CONFLICT` ⇒ đọc lại kết quả của nó.

### 5.6 Bốn tình huống bạn yêu cầu — trả lời bằng cơ chế nào

| Tình huống | Cơ chế |
|---|---|
| **Gửi lại sau khi mất kết nối ⇒ không tạo phiếu trùng** | `processed_operation.operation_id` PK + `document.operation_id` UNIQUE; replay trả `result_json` cũ |
| **Đồng bộ đứt giữa chừng ⇒ không mất phiếu** | 1 operation = 1 transaction; chỉ ACK sau commit; **client giữ outbox cho đến khi có ACK** ⇒ phiếu chưa ACK luôn được gửi lại |
| **Hai chi nhánh cùng trừ tồn** | Delta nguyên tử `stock_qty + delta` dưới khoá dòng; không ghi đè số tuyệt đối ⇒ −5 và −3 cộng dồn, không "lost update" |
| **Hai chi nhánh cùng sửa tên** | `meta_version` so khớp dưới khoá dòng; lệch ⇒ `conflict_log` + `audit_log`, **không** ghi đè |
| **Client mới tải snapshot** | `snapshotSeq` + phân trang keyset + `sync.pull` bù (§6.2) |

---

## 6. Change feed, thứ tự `seq`, snapshot

### 6.1 Vì sao dùng bộ đếm một dòng thay vì `bigserial`
Với `bigserial`/sequence, hai transaction có thể lấy `seq=10` và `seq=11` nhưng **11 commit trước 10**. Client đọc "seq > 10" sẽ **bỏ sót** 10 mãi mãi. Dùng `UPDATE sync_state SET last_seq = last_seq + n`:

* Hàng `sync_state` bị khoá từ lúc cấp `seq` đến lúc commit ⇒ các transaction ghi **tuần tự hoá** ở bước cuối ⇒ **thứ tự `seq` = thứ tự commit**.
* Rollback trả lại số ⇒ **không thủng số** (verify_queries Q9).
* Đánh đổi: thông lượng ghi bị giới hạn (mỗi transaction giữ khoá cuối vài ms). Với quy mô lab (vài client) là **chấp nhận được**; đặt cấp `seq` ở cuối transaction để khoá giữ ngắn nhất.

### 6.2 Bảo đảm cho snapshot (D6)
* `snapshotSeq` = `last_seq` đã commit khi `snapshot.begin`.
* Giao dịch nào commit **trước** thời điểm đó: dữ liệu đã thấy được ở các trang đọc sau.
* Giao dịch nào commit **sau**: có `seq > snapshotSeq` (do §6.1) ⇒ nằm trong `sync.pull(snapshotSeq)`.
* Thấy cả hai: version-guard phía client bỏ bản cũ.
* PRODUCT: phân trang keyset `product_id > $afterId ORDER BY product_id LIMIT $n`. DOCUMENT: phân trang keyset theo `(received_at, document_id)` trên `document`, kèm `document_line` theo `document_id`. Mỗi trang đọc ngắn, **không khoá ghi**, A/B không bị chặn.

### 6.3 Broadcaster `[ĐX]` (cho Server code ở giai đoạn sau)
Sau mỗi commit có thay đổi, "đánh thức" một dispatcher duy nhất; dispatcher đọc `change_log WHERE seq > lastBroadcastSeq ORDER BY seq` rồi đẩy cho mọi session. Cách này (a) **không bao giờ phát dữ liệu chưa commit**, (b) giữ đúng thứ tự `seq`, (c) tự bù nếu lỡ một tín hiệu đánh thức. Tại khởi động, `lastBroadcastSeq = last_seq` hiện tại.

### 6.4 Dọn dữ liệu
v1 giữ `change_log` vô hạn (bài lab). Nếu sau này dọn, thêm `min_available_seq` vào `sync_state` và trả `RESYNC_REQUIRED` cho cursor cũ hơn.

---

## 7. Quyết định thiết kế đã cân nhắc

| Quyết định | Lý do | Phương án đã loại |
|---|---|---|
| PostgreSQL 16 `[ĐÃ CHỐT D-DB-1]` | Chạy được cả Windows/Linux/Docker; hỗ trợ khóa dòng và constraint phức hợp | SQL Server (hợp hệ Windows, nhưng chưa có môi trường để kiểm chứng; cần viết lại `IDENTITY`, `ON CONFLICT`→`MERGE`/`UPDLOCK`, `jsonb`→`nvarchar(max)`) |
| Delta, không snapshot tồn | Tránh lost update (D3) | Gửi tồn tuyệt đối + so version ⇒ khó đúng khi offline |
| 2 version (`stock`, `meta`) | Không để bán hàng gây xung đột đổi tên | 1 version chung |
| Lưu `result_json` | Replay chính xác, không phải suy diễn lại | Tính lại kết quả khi gửi lại |
| `document_no` không unique | Không để lỗi đánh số cục bộ làm mất phiếu | UNIQUE `(client_id, document_no)` |
| `quantity_delta` có dấu + CHECK theo `doc_type` | DB tự chặn phiếu bán có delta dương | Cột `quantity` dương + suy luận dấu ở code |
| Đếm `seq` bằng 1 dòng | Thứ tự seq = thứ tự commit (§6.1) | `bigserial` (có thể bỏ sót khi commit lệch thứ tự) |

---

## 8. Kết quả kiểm chứng & trạng thái môi trường

### 8.1 Kết quả đã chạy thật ở Phiên 1 (bản `0.1.0-DRAFT`, PostgreSQL 16)
* `Migrations/001_initial_schema.sql` + `Seed/dev_seed.sql`: **OK** (`ON_ERROR_STOP`).
* `Tests/smoke_d3_d5.sql` & `Tests/smoke_concurrent_same_op.sh` (bản `0.1.0-DRAFT`): **PASS** ở mức logic SQL.

### 8.2 Trạng thái bản `0.2.1-DRAFT` (Phiên 2/3 — `NOT_RUN` trong sandbox)
Môi trường biên tập Phiên 2/3 không có PostgreSQL server, `psql` và .NET 8 SDK, do đó migrations 002/003 và các smoke test cập nhật có trạng thái **`NOT_RUN`**; cần chạy kiểm chứng trên máy có PostgreSQL 16:
* `Migrations/002_v0_2_contract_and_ledger_fixes.sql` và `Migrations/003_ledger_exact_payload_constraints.sql` (`NOT_RUN`)
* `Tests/emulate_apply_sale.sql`, `Tests/smoke_d3_d5.sql` (test `STOCK_ADJUST` D1/D3, `OPERATION_ID_REUSED` khi lệch `payload_hash`, tồn âm `NEGATIVE_STOCK_WARNING`, ràng buộc `inventory_movement`, `change_log` `PRODUCT` + `DOCUMENT` trong transaction rollback) (`NOT_RUN`)
* `Tests/smoke_concurrent_same_op.sh` / `smoke_concurrent_same_op.ps1` (assert số lượng `APPLIED=1` và `DUPLICATE=4` với cùng canonical SHA-256 payload) (`NOT_RUN`)

**Lưu ý phạm vi (`B5`):** `smoke_d3_d5.sql` chạy trong một transaction ngoài cùng và `ROLLBACK` ở cuối nên chỉ kiểm tra logic nghiệp vụ/ràng buộc DB, **không** thay thế Integration Test đa tiến trình / ngắt socket TCP thật khi có `Inventory.Server`.

Lệnh chạy lại đầy đủ trên máy có PostgreSQL 16:

```bash
dropdb --if-exists inv_smoke
createdb inv_smoke
psql -v ON_ERROR_STOP=1 -d inv_smoke -f src/Inventory.Server/Db/Migrations/001_initial_schema.sql
psql -v ON_ERROR_STOP=1 -d inv_smoke -f src/Inventory.Server/Db/Migrations/002_v0_2_contract_and_ledger_fixes.sql
psql -v ON_ERROR_STOP=1 -d inv_smoke -f src/Inventory.Server/Db/Migrations/003_ledger_exact_payload_constraints.sql
psql -v ON_ERROR_STOP=1 -d inv_smoke -f src/Inventory.Server/Db/Seed/dev_seed.sql
cd src/Inventory.Server/Db/Tests
psql -v ON_ERROR_STOP=1 -d inv_smoke -f smoke_d3_d5.sql
# Windows PowerShell: .\smoke_concurrent_same_op.ps1 -DatabaseName inv_smoke
# Git Bash/WSL: ./smoke_concurrent_same_op.sh inv_smoke
```

---

## 9. Vận hành

* **Tách DB:** `Warehouse_Test` (tự động hoá) tách hẳn DB phát triển (Test Plan §3).
* **Reset giữa các bài test:** `DROP DATABASE` → tạo lại → chạy migration + seed. `data_epoch` mới tự sinh ⇒ client biết phải bootstrap lại.
* **Quyền (khuyến nghị):** tài khoản ứng dụng chỉ cần `SELECT/INSERT/UPDATE`; thu hồi `DELETE` trên `processed_operation`, `document`, `document_line`, `inventory_movement`, `audit_log`, `conflict_log`, `change_log` để dữ liệu chỉ ghi thêm (append-only).
* **Truy vấn đối soát cho QA:** `src/Inventory.Server/Db/Verification/verify_queries.sql`.
* **Chạy migration trong server (sau này):** server đọc `Db/Migrations/*.sql` theo thứ tự tên, bỏ qua file đã có trong `schema_migrations`.

---

## 10. Lịch sử thay đổi

| Phiên bản | Ngày | Thay đổi |
|---|---|---|
| 0.1.0-DRAFT | 2026-12-15 | Schema đầu tiên + migration 001 |
| 0.2.0-DRAFT | 2026-12-15 | Chốt D-DB-1, D-OPEN-1..3; thêm migration 002 (DOCUMENT change_log, bỏ CUSTOM, liên kết movement) |
| 0.2.1-DRAFT | 2026-12-15 | Thêm migration 003 để kiểm soát đúng delta/phiếu/operation/branch; đồng bộ mô tả snapshot và kiểm thử |
