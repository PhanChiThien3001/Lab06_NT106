# LOCAL STORAGE & DURABLE OUTBOX SPECIFICATION — Thành viên 2 (WinForms Client)

| | |
|---|---|
| **Phiên bản** | `0.2.1-DRAFT` |
| **Người sở hữu triển khai** | Thành viên 2 (WinForms Client) |
| **Tài liệu liên quan** | `docs/INTEGRATION_CONTRACT.md` (v0.2.1-DRAFT), `docs/QUYET_DINH_KY_THUAT_CHUNG_LAB6_DE_A.md` |
| **Mục tiêu đáp ứng** | D2 (Offline mode), D3 (Delta sync), D4 (Conflict UI), D5 (Retry safety), D6 (Snapshot), D7 (Process kill persistence) |

---

## 1. Nguyên tắc lưu trữ cục bộ (Bắt buộc)

1. **Client tuyệt đối không kết nối PostgreSQL.** Mọi dữ liệu cục bộ lưu trong **SQLite** tại thư mục dữ liệu ứng dụng (ví dụ `%LocalAppData%\InventoryClient\<branch_or_profile>\client.db`).
2. **Bền vững khi tắt đột ngột (D7):** Mở kết nối SQLite với:
   ```sql
   PRAGMA journal_mode = WAL;
   PRAGMA synchronous = FULL;
   PRAGMA foreign_keys = ON;
   ```
3. **Mọi thao tác ghi của người dùng đi qua Outbox:** Dù đang `ONLINE` hay `OFFLINE`, khi bấm lưu phiếu/điều chỉnh/đổi tên, Client **sinh `operationId` (UUID v4) -> ghi vào bảng `local_outbox` + `COMMIT` xuống đĩa -> sau đó mới đưa cho worker gửi TCP**.
4. **Không bao giờ đổi `operationId` và `body_json` khi retry.**

---

## 2. Cấu trúc bảng SQLite đề xuất cho Client

### 2.1 `client_meta` (1 dòng duy nhất `id = 1`)
Lưu trạng thái phiên và con trỏ đồng bộ:

```sql
CREATE TABLE IF NOT EXISTS client_meta (
    id              INTEGER PRIMARY KEY CHECK (id = 1),
    client_id       TEXT NOT NULL,          -- UUID v4 sinh 1 lần duy nhất khi cài đặt
    branch_id       INTEGER NULL,
    branch_code     TEXT NULL,
    username        TEXT NULL,
    data_epoch      TEXT NULL,              -- UUID epoch từ Server; đổi => reset product/document cache (giữ outbox!)
    last_seq        INTEGER NOT NULL DEFAULT 0,
    bootstrap_done  INTEGER NOT NULL DEFAULT 0, -- 0 = chưa xong D6, 1 = đã xong
    updated_at      TEXT NOT NULL
);
```

### 2.2 `local_product` (Danh mục & tồn kho chuẩn từ Server)

```sql
CREATE TABLE IF NOT EXISTS local_product (
    product_id       INTEGER PRIMARY KEY,
    sku              TEXT NOT NULL UNIQUE,
    name             TEXT NOT NULL,
    server_stock_qty INTEGER NOT NULL,      -- Tồn kho xác nhận từ Server
    stock_version    INTEGER NOT NULL,
    meta_version     INTEGER NOT NULL,
    is_active        INTEGER NOT NULL DEFAULT 1,
    updated_at       TEXT NOT NULL
);
```

**Quy tắc cập nhật `local_product` (Version-Guard):**
* Chỉ cập nhật `server_stock_qty` khi `incoming.stockVersion > local.stock_version`.
* Chỉ cập nhật `name`, `is_active` khi `incoming.metaVersion > local.meta_version`.

### 2.3 `local_document` & `local_document_line` (Lịch sử phiếu cho D6 & tra cứu)

```sql
CREATE TABLE IF NOT EXISTS local_document (
    document_id       TEXT PRIMARY KEY,     -- UUID
    document_no       TEXT NOT NULL,
    doc_type          TEXT NOT NULL,        -- SALE | RECEIPT | ADJUSTMENT
    branch_id         INTEGER NOT NULL,
    branch_code       TEXT NOT NULL,
    operation_id      TEXT NOT NULL UNIQUE,
    created_at_client TEXT NOT NULL,
    received_at       TEXT NULL,            -- NULL nếu đang nằm trong outbox chưa sync
    sync_status       TEXT NOT NULL,        -- LOCAL_PENDING | SYNCED | REJECTED
    note              TEXT NULL
);

CREATE TABLE IF NOT EXISTS local_document_line (
    document_id     TEXT NOT NULL REFERENCES local_document(document_id) ON DELETE CASCADE,
    line_no         INTEGER NOT NULL,
    sku             TEXT NOT NULL,
    product_name    TEXT NOT NULL,
    quantity_delta  INTEGER NOT NULL,
    PRIMARY KEY (document_id, line_no)
);
```

### 2.4 `local_outbox` (Hàng chờ bền vững — Trái tim của D5, D7)

```sql
CREATE TABLE IF NOT EXISTS local_outbox (
    client_seq        INTEGER PRIMARY KEY AUTOINCREMENT,
    operation_id      TEXT NOT NULL UNIQUE, -- UUID v4 bất biến
    op_type           TEXT NOT NULL,        -- SALE_CREATE | STOCK_RECEIPT | STOCK_ADJUST | PRODUCT_CREATE | PRODUCT_RENAME | CONFLICT_RESOLVE
    document_id       TEXT NULL,            -- Có với SALE_CREATE / STOCK_RECEIPT / STOCK_ADJUST
    body_json         TEXT NOT NULL,        -- Nguyên văn JSON body gửi lên Server (không sửa khi retry)
    created_at_client TEXT NOT NULL,        -- ISO-8601 UTC
    status            TEXT NOT NULL,        -- PENDING | IN_FLIGHT | APPLIED | REJECTED | CONFLICT
    retry_count       INTEGER NOT NULL DEFAULT 0,
    last_error        TEXT NULL,
    result_json       TEXT NULL,            -- Lưu kết quả từ Server (warnings / reject / conflict)
    updated_at        TEXT NOT NULL
);

CREATE INDEX IF NOT EXISTS idx_outbox_pending ON local_outbox (status, client_seq);
```

---

## 3. Vòng đời trạng thái `local_outbox.status`

1. **`PENDING`**: Vừa lưu xuống đĩa hoặc vừa phục hồi sau khi app khởi động lại (D7) / rớt mạng (D5). Worker sẽ lấy theo `ORDER BY client_seq ASC` để gửi qua `op.submit` / `op.submitBatch`.
2. **`IN_FLIGHT`**: Đang gửi qua socket TCP. **Lưu ý D7:** Khi app khởi động lại, mọi dòng `IN_FLIGHT` phải được chuyển về `PENDING` ngay lập tức trước khi worker chạy.
3. **`APPLIED`**: Đã nhận `outcome = "APPLIED"` (kể cả `duplicate = true`). Cập nhật `local_product` + `local_document.sync_status = 'SYNCED'` trong cùng 1 transaction SQLite. Nếu `warnings` có `NEGATIVE_STOCK_WARNING`, hiển thị cảnh báo rõ ràng cho nhân viên.
4. **`REJECTED`**: Đã nhận `outcome = "REJECTED"`. **Không gửi lại.** Đánh dấu phiếu bị từ chối và hiển thị `reject.message`.
5. **`CONFLICT`**: Đã nhận `outcome = "CONFLICT"` (D4). **Không gửi lại.** Mở hộp thoại hiển thị `baseValue`, `localValue`, `serverValue` với đúng 2 nút:
   * **Giữ tên trên Server** → Tạo operation mới `CONFLICT_RESOLVE` (`decision = "KEEP_SERVER"`).
   * **Áp dụng tên của tôi** → Tạo operation mới `CONFLICT_RESOLVE` (`decision = "KEEP_LOCAL"`, `baseVersion = conflict.serverVersion`).

---

## 4. Công thức tính tồn kho hiển thị trên UI (Chống đếm đôi D3)

```text
Tồn hiển thị(sku) = local_product.server_stock_qty
                  + SUM(delta của các op trong local_outbox có status IN ('PENDING', 'IN_FLIGHT'))
```

* Khi nhận được `evt.changes` có `originOperationId` khớp với một dòng trong `local_outbox` (trường hợp event broadcast về nhanh hơn `op.submit.result`), Client đánh dấu dòng outbox đó đã được phản ánh (hoặc cập nhật `APPLIED`) trong cùng transaction cập nhật `server_stock_qty` để số tồn hiển thị không bao giờ bị trừ hai lần.

---

## 5. Quy trình Bootstrap D6 trên SQLite

1. Khi `session.hello.result` trả `needsBootstrap = true`:
   * Xóa sạch cache máy chủ trong `local_product`, `local_document`, `local_document_line`.
   * **TUYỆT ĐỐI KHÔNG XÓA `local_outbox`** (giữ lại các phiếu chưa đồng bộ nếu có). Sau khi tải snapshot và pull xong, dựng lại các bản ghi phiếu LOCAL_PENDING từ body trong outbox trước khi bật worker gửi.
   * Đặt `bootstrap_done = 0`.
2. Gọi `snapshot.begin` (`entities: ["PRODUCT", "DOCUMENT"]`) → lưu `snapshotSeq` và `dataEpoch`.
3. Tải hết các trang `snapshot.page` cho `"PRODUCT"`, rồi tải hết các trang `snapshot.page` cho `"DOCUMENT"`.
4. Chạy `sync.pull(sinceSeq = snapshotSeq)` cho đến khi `hasMore = false`.
5. Trong 1 transaction SQLite: lưu `last_seq = toSeq`, `bootstrap_done = 1`, sau đó mới bật worker xả `local_outbox`.
