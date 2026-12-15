# INTEGRATION CONTRACT — Lab 6 Đề A: Kho hàng ngoại tuyến

| | |
|---|---|
| **Phiên bản tài liệu** | `0.2.1-DRAFT` (chờ review TV2/TV3 trước khi đóng băng `FROZEN v1.0`) |
| **Protocol version (`v`)** | `1` |
| **Tác giả** | Thành viên 1 (Backend/Server/DB/TCP) |
| **Cần review bởi** | Thành viên 2 (WinForms Client), Thành viên 3 (QA/Integration Test) |
| **Tài liệu liên quan** | `docs/DATABASE_SCHEMA.md`, `docs/ASSUMPTIONS.md`, `docs/LOCAL_STORAGE.md`, `src/Inventory.Server/Db/Migrations/001_initial_schema.sql`, `src/Inventory.Server/Db/Migrations/002_v0_2_contract_and_ledger_fixes.sql`, `src/Inventory.Server/Db/Migrations/003_ledger_exact_payload_constraints.sql` |
| **Ngày** | 2026-12-15 |

---

## 0. Cách đọc tài liệu này — phân biệt "đề bài" và "thiết kế đề xuất"

> **Lưu ý nguồn:** file đề gốc `DeA - LTMCB.pdf` **chưa được cung cấp** cho Thành viên 1 khi viết bản này. Các mục gắn `[ĐỀ]` được trích từ *Requirements Traceability Matrix* và *Test Cases* mà QA đã trích xuất từ đề gốc. **Cần một người cầm PDF gốc đối chiếu lại mục 1** trước khi đóng băng contract.

| Nhãn | Ý nghĩa |
|---|---|
| **`[ĐỀ]`** | Yêu cầu có trong đề bài (qua RTM/Test Cases). Không được tự ý đổi. |
| **`[ĐX]`** | **Đề xuất thiết kế** của Thành viên 1. Không phải yêu cầu của giảng viên; có thể thảo luận và thay đổi nếu cả nhóm đồng ý. |
| **`[ĐÃ CHỐT]`** | Quyết định thiết kế đã được nhóm thống nhất tại `QUYET_DINH_KY_THUAT_CHUNG_LAB6_DE_A.md` và `docs/ASSUMPTIONS.md`. |

---

## 1. Yêu cầu gốc ràng buộc giao thức `[ĐỀ]`

| ID | Yêu cầu | Ảnh hưởng tới contract |
|---|---|---|
| REQ-ARCH-001 | Client là Desktop C# .NET Windows Forms | Contract không phụ thuộc UI; client dùng `Inventory.Contracts` (net8.0) |
| REQ-ARCH-002 | Server kết nối CSDL **thật** | Không dùng RAM/JSON làm DB trung tâm (§DATABASE_SCHEMA) |
| REQ-NET-001 | Tầng mạng tự viết trên **TCP Socket**; cấm SignalR, gRPC, WebSocket có sẵn, thư viện RPC sinh mã | §2 framing tự viết; JSON dùng `System.Text.Json` là **serializer**, không phải thư viện RPC |
| REQ-TOP-001 | Server và client ở **các máy khác nhau**, cùng LAN, ≥ 2 client đồng thời | Server nghe `0.0.0.0`, port cấu hình được |
| REQ-BIZ-001 | Nhập hàng, bán hàng, xem tồn; **bán được khi mất mạng** | Mọi thao tác ghi đi qua *outbox* cục bộ (§11) |
| REQ-SYNC-001 | Khi có mạng lại: không mất phiếu, không nhân đôi, không lặng lẽ ghi đè | §6 (idempotency), §7 (conflict) |
| REQ-D1 | A sửa tồn SKU-100 50→45; B tự thấy 45 trong **≤ 2 s**, không Refresh | §8.1 push event |
| REQ-D2 | Ngắt mạng A: A báo Offline trong **≤ 5 s**; A vẫn sửa/bán; B bình thường | §5.3 heartbeat |
| REQ-D3 | 45; A offline bán 5, B online bán 3 → **37** ở A, B, DB | §6 gửi **delta**, không gửi tồn tuyệt đối |
| REQ-D4 | A offline đổi tên → "But bi xanh"; B online → "But bi xanh Thien Long"; A nối lại → phát hiện conflict, hộp thoại **hoặc** luật công bố, **có audit log**, cấm ghi đè im lặng | §7 |
| REQ-D5 | A tạo 20 phiếu offline; nối rồi ngắt sau ~1 s, lặp 3 lần → DB có đúng **20** phiếu | §6.4 + §10 |
| REQ-D6 | Client C trống, đăng nhập, tải toàn bộ dữ liệu; A & B vẫn thao tác | §8.3 bootstrap |
| REQ-D7 | A offline tạo 5 phiếu, kill process, mở lại, nối mạng → đủ 5 phiếu, hàng chờ nằm trên đĩa | §11 (nghĩa vụ client) |

Mọi thứ còn lại trong tài liệu này (độ dài header, tên message, số version, bảng…) là **`[ĐX]`**.

---

## 2. Transport và framing `[ĐX]`

TCP là *byte stream*: một lần `Receive` có thể chứa nửa message, hoặc nhiều message dính nhau. Vì vậy mọi message được đóng khung như sau.

### 2.1 Định dạng frame

```
+----------------------+--------------------------------------+
| 4 byte: LENGTH       | LENGTH byte: BODY                    |
| uint32, BIG-ENDIAN   | JSON, UTF-8, KHÔNG có BOM            |
+----------------------+--------------------------------------+
```

* `LENGTH` = số byte của BODY (**không** tính 4 byte header).
* **Hợp lệ:** `1 ≤ LENGTH ≤ 1 048 576` (1 MiB) — `limits.maxFrameBytes`.
* Byte order: **big-endian** (network order). Trong C#: `BinaryPrimitives.ReadUInt32BigEndian` / `WriteUInt32BigEndian`.
* BODY là đúng **một** JSON object (envelope §3). Không NDJSON, không dấu phân cách khác.

Ví dụ thực (đã tính bằng máy): message

```
{"v":1,"type":"ping","id":"c-2","payload":{"clientTime":"2026-12-15T08:30:01.000Z"}}
```

dài 84 byte UTF-8 → trên dây là:

```
00 00 00 54  7b 22 76 22 3a 31 2c 22 74 79 70 65 ...(còn 72 byte)
^^^^^^^^^^^  ^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^
LENGTH = 84  '{' '"' 'v' '"' ':' '1' ',' '"' 't' 'y' 'p' 'e' ...
```

### 2.2 Quy tắc đọc (cả client lẫn server)

1. Đọc **đủ 4 byte** header (vòng lặp `ReceiveAsync` đến khi đủ; `0` byte trả về = peer đóng kết nối).
2. Kiểm tra `LENGTH` hợp lệ **trước khi cấp phát bộ nhớ**. Sai → vi phạm framing (§2.3).
3. Đọc **đủ `LENGTH` byte** body (lặp tương tự).
4. Parse UTF-8 → JSON. Sai → vi phạm framing.
5. Một lần `Receive` có thể trả nhiều frame hoặc nửa frame — bộ đệm phải giữ phần dư cho vòng sau.
6. **Không** dùng `Encoding.UTF8.GetString` trên buffer chưa đủ frame; **không** giả định 1 `Send` = 1 `Receive`.

### 2.3 Vi phạm framing → đóng kết nối `[ĐX]` (khớp TC-NET-002)

| Tình huống | Hành vi server |
|---|---|
| `LENGTH = 0`, hoặc `> maxFrameBytes` (kể cả giá trị "âm" khi đọc như int32 ⇒ ≥ 2³¹) | Ghi log WARN, **đóng kết nối** (có thể gửi `error` `FRAME_INVALID` best-effort trước khi đóng) |
| BODY không phải UTF-8 hợp lệ / không phải JSON object | Như trên (`FRAME_INVALID`) |
| Đứt kết nối giữa chừng frame | Hủy frame dở, cleanup session; **không** ảnh hưởng client khác |
| JSON hợp lệ nhưng thiếu field/sai kiểu | **Không đóng**: trả `error` `BAD_REQUEST` (§3.3) |

Server **không bao giờ crash** vì dữ liệu từ client; mỗi connection chạy trong `try/catch` riêng.

### 2.4 Tuỳ chọn socket `[ĐX]`

* `NoDelay = true` (tắt Nagle) ở cả 2 phía — giảm độ trễ cho D1.
* Server: lắng nghe `0.0.0.0:<Port>` (mặc định **5600**, cấu hình được).
* Client: timeout kết nối TCP 2 s; mọi I/O mạng chạy nền, **không chặn UI thread**.
* Mỗi connection có hàng đợi gửi tuần tự (không 2 luồng cùng `Send` trên một socket).
* Gửi **đầy đủ** 1 frame (header + body) bằng một thao tác ghi tuần tự để tránh xen kẽ.

---

## 3. Envelope (vỏ message) `[ĐX]`

Giữ nguyên wire envelope duy nhất dưới đây làm chuẩn cho Protocol v1 (không thêm song song field thừa trên wire):

```
{ "v": 1, "type": "...", "id": "...", "replyTo": "...", "ok": true, "payload": { ... }, "error": { ... } }
```

| Field | Kiểu | Có trong | Mô tả |
|---|---|---|---|
| `v` | int | mọi message | Phiên bản giao thức. Hiện là `1`. |
| `type` | string | mọi message | Loại message (§3.2). |
| `id` | string ≤ 64 | **request** | **RequestId**: do client sinh, duy nhất trong 1 connection (vd `"c-17"` hoặc UUID). |
| `replyTo` | string | **response / error** | `id` của request tương ứng (**CorrelationId**). |
| `ok` | bool | response / error | `true` = thành công ở mức giao thức; `false` kèm `error`. |
| `payload` | object | hầu hết | Dữ liệu theo `type`. Luôn là object (có thể `{}`). |
| `error` | object | khi `ok=false` | `{ "code", "message", "retryable" }` (§3.3). |

Event do server đẩy (`evt.*`) **không** có `id`/`replyTo`/`ok`.

**Ánh xạ thuật ngữ khái niệm (trong `QUYET_DINH_KY_THUAT_CHUNG_LAB6_DE_A.md`) sang wire field v1:**

| Thuật ngữ khái niệm | Tên field wire chuẩn |
|---|---|
| `protocolVersion` | `v` |
| `messageType` | `type` |
| `requestId` | `id` |
| `correlationId` / reply id | `replyTo` |
| protocol-level success | `ok` |
| business operation identifier | `payload.operation.operationId` (request) / `payload.result.operationId` (result) |

### 3.1 RequestId ≠ OperationId — đừng nhầm

| | **RequestId** (`id`) | **OperationId** (`operationId`) |
|---|---|---|
| Phạm vi | 1 request trên 1 connection | 1 thao tác nghiệp vụ, **vĩnh viễn** |
| Mục đích | ghép response với request | **chống xử lý trùng** (idempotency) |
| Khi gửi lại sau mất kết nối | **sinh mới** (không bắt buộc giữ) | **GIỮ NGUYÊN** — bắt buộc |
| Lưu bền | không | **có** (trong outbox trên đĩa client, trong DB server) |

### 3.2 Danh sách `type`

| Chiều | `type` | Phản hồi | Mục |
|---|---|---|---|
| C→S | `session.hello` | `session.hello.result` | §5.1 |
| C→S | `ping` | `pong` | §5.3 |
| C→S | `op.submit` | `op.submit.result` | §6 |
| C→S | `op.submitBatch` | `op.submitBatch.result` | §6.6 |
| C→S | `sync.pull` | `sync.pull.result` | §8.2 |
| C→S | `snapshot.begin` | `snapshot.begin.result` | §8.3 |
| C→S | `snapshot.page` | `snapshot.page.result` | §8.3 |
| C→S | `conflict.list` | `conflict.list.result` | §7.5 |
| C→S | `session.bye` (tuỳ chọn) | — (server đóng) | §5.4 |
| S→C | `evt.changes` | — | §8.1 |
| S→C | `evt.server.shutdown` | — | §5.4 |
| cả hai | `error` | — | §3.3 |

Quy ước: response thành công có `type = <type request> + ".result"` (riêng `ping` → `pong`). Lỗi ở mức giao thức luôn là `type: "error"`.

Server nhận `type` không biết ⇒ `error` `UNKNOWN_TYPE` (không đóng kết nối). Client **phải bỏ qua** field lạ trong JSON (cho phép mở rộng tương thích ngược).

### 3.3 Lỗi mức giao thức (`type: "error"`)

```json
{
  "v": 1,
  "type": "error",
  "replyTo": "c-18",
  "ok": false,
  "error": {
    "code": "DB_UNAVAILABLE",
    "message": "Không kết nối được cơ sở dữ liệu. Thử lại sau.",
    "retryable": true
  }
}
```

* `retryable=true` ⇒ client **giữ nguyên** thao tác trong outbox và gửi lại (cùng `operationId`) sau backoff.
* `retryable=false` ⇒ không gửi lại y nguyên.
* Kết quả nghiệp vụ **không** đi qua `error`: *từ chối nghiệp vụ* (`REJECTED`) và *xung đột* (`CONFLICT`) nằm trong `op.submit.result` (§6.3, §7) để luôn kèm `operationId`.

Bảng mã lỗi đầy đủ: §10.

### 3.4 Quy ước dữ liệu `[ĐX]`

| Loại | Quy ước |
|---|---|
| Tên field | `camelCase` |
| Thời gian | ISO-8601 **UTC** có `Z`, ms: `"2026-12-15T08:30:01.123Z"` |
| UUID | chữ thường, dạng `8-4-4-4-12` |
| Số nguyên | JSON number; `seq`, version là int64 (< 2⁵³) |
| Số lượng | **số nguyên** (đơn vị cái). Không số thập phân ở v1 |
| `sku` | `^[A-Z0-9][A-Z0-9._-]{0,63}$` — **chữ HOA**; server **không** tự đổi hoa/thường, sai ⇒ `REJECTED VALIDATION_FAILED` |
| `name` | 1–200 ký tự sau khi trim |
| Null | field không áp dụng ghi `null` (đừng bỏ field) trong **response**; trong **request** field tuỳ chọn có thể bỏ |

**Đối tượng dùng chung — `ProductState`** (trạng thái đầy đủ của 1 sản phẩm tại server):

```json
{
  "productId": 1,
  "sku": "SKU-100",
  "name": "But bi",
  "stockQty": 45,
  "stockVersion": 2,
  "metaVersion": 1,
  "isActive": true,
  "updatedAt": "2026-12-15T08:30:01.050Z"
}
```

* `stockVersion`: +1 mỗi lần **tồn** đổi. `metaVersion`: +1 mỗi lần **tên/metadata** đổi. Hai bộ đếm **độc lập** (bán hàng không gây xung đột với đổi tên).
* Client áp dụng `ProductState` nhận được **theo từng nhóm**: chỉ ghi đè `stockQty` nếu `stockVersion` đến **lớn hơn** bản cục bộ; chỉ ghi đè `name`/`isActive` nếu `metaVersion` đến lớn hơn. Nhờ vậy event **trùng** hoặc **sai thứ tự** vô hại. (REQ: "client có cách phát hiện version" — prompt §6.)

**Đối tượng dùng chung — `DocumentState`** (phiếu đã commit trên server, dùng trong D6 snapshot & change feed `[ĐÃ CHỐT D-OPEN-3]`):

```json
{
  "documentId": "d0000000-0000-4000-8000-000000000001",
  "documentNo": "A-20261215-0017",
  "docType": "SALE",
  "branchId": 1,
  "branchCode": "BR-A",
  "operationId": "a0000000-0000-4000-8000-000000000001",
  "createdAtClient": "2026-12-15T08:31:02.100Z",
  "receivedAt": "2026-12-15T08:36:10.250Z",
  "note": null,
  "lines": [
    {
      "lineNo": 1,
      "sku": "SKU-100",
      "productName": "But bi",
      "quantityDelta": -5
    }
  ]
}
```

* `DocumentState` là **bất biến** sau khi commit (`documentId` là khóa chính). Client dùng `INSERT OR IGNORE` / `UPSERT` theo `documentId` nên nhận lại qua snapshot hoặc change feed đều idempotent.

---

## 4. Định danh `[ĐX]`

| ID | Ai sinh | Dạng | Vòng đời / ý nghĩa |
|---|---|---|---|
| **ClientId** | Client, lần chạy đầu | UUID | Lưu bền cục bộ; định danh **cài đặt**. Cài lại/xoá local DB ⇒ ClientId mới (D6). Gắn với đúng 1 chi nhánh. |
| **BranchId / branchCode** | Server (bảng `branch`) | int / `"BR-A"` | Server xác định theo tài khoản đăng nhập; client **không** tự khai trong operation. |
| **SessionId** | Server | string | 1 per TCP connection; chỉ để log. |
| **RequestId** | Client | string ≤ 64 | §3.1 |
| **OperationId** | Client, **lúc người dùng bấm lưu** (trước khi ghi outbox) | UUID v4 | **Bất biến**. Là khóa chống trùng toàn hệ thống. |
| **DocumentId** | Client | UUID v4 | Định danh phiếu; 1 operation tạo tối đa 1 phiếu. |
| **documentNo** | Client | string (vd `"A-20261215-0017"`) | Số phiếu hiển thị cho người dùng; **không** dùng làm khóa. |
| **clientSeq** | Client | int64 tăng dần mỗi client | Thứ tự trong outbox; chỉ để audit/debug. Server **không** dựa vào nó để sắp xếp. |
| **seq** | Server | int64 | Con trỏ **change feed** toàn cục (§8). |
| **dataEpoch** | Server | UUID | Đổi khi DB bị reset/restore ⇒ client phải bootstrap lại (§8.4). |
| **testRunId** | Test/QA (tuỳ chọn) | string ≤ 64 | Gắn nhãn đợt test vào phiếu/operation để đếm bằng SQL (Test Plan §3). |

---

## 5. Phiên làm việc, heartbeat, ngắt kết nối

### 5.1 Handshake `session.hello` `[ĐX]`

Sau khi TCP connect, client **phải** gửi `session.hello` trong **5 s**, nếu không server đóng kết nối. Trước khi hello thành công, server chỉ chấp nhận `session.hello` (và `ping`).

Request:

```json
{
  "v": 1,
  "type": "session.hello",
  "id": "c-1",
  "payload": {
    "protocolVersion": 1,
    "clientId": "a1111111-1111-4111-8111-111111111111",
    "username": "branch.a",
    "password": "demo-password",
    "deviceName": "PC-LAB-A",
    "appVersion": "0.1.0",
    "lastSeq": null,
    "dataEpoch": null
  }
}
```

* `lastSeq` / `dataEpoch`: giá trị client đã lưu từ lần đồng bộ trước (`null` nếu máy mới).
* Xác thực tối thiểu cho demo (`D-OPEN-4` — đã ghi nhận giả định kiểm soát tại `docs/ASSUMPTIONS.md`): tài khoản gắn với 1 chi nhánh. **Mật khẩu đi dạng rõ trên LAN** (không TLS) — chấp nhận cho bài lab trong mạng cô lập, phải ghi rõ vào báo cáo.

Response thành công:

```json
{
  "v": 1,
  "type": "session.hello.result",
  "replyTo": "c-1",
  "ok": true,
  "payload": {
    "sessionId": "s-000017",
    "branchId": 1,
    "branchCode": "BR-A",
    "serverTime": "2026-12-15T08:30:00.000Z",
    "dataEpoch": "5c1d7a52-0e0b-4f0e-9d6e-0a1b2c3d4e5f",
    "serverLastSeq": 1,
    "needsBootstrap": true,
    "heartbeat": {
      "clientPingIntervalMs": 1000,
      "clientLivenessTimeoutMs": 3000,
      "serverIdleTimeoutMs": 6000
    },
    "limits": {
      "maxFrameBytes": 1048576,
      "maxBatchOps": 50,
      "maxLinesPerOp": 200,
      "maxPullLimit": 500,
      "maxSnapshotPageSize": 500
    }
  }
}
```

* `needsBootstrap = true` khi: `lastSeq` null, **hoặc** `dataEpoch` khác epoch server, **hoặc** `lastSeq > serverLastSeq`. Khi đó client phải chạy §8.3 (giữ nguyên outbox!).
* Từ lúc nhận `session.hello.result`, connection **tự động** nhận `evt.changes`. Không cần đăng ký.
* `serverTime` giúp client ước lượng lệch đồng hồ (hữu ích khi đo D1 giữa các máy).

Lỗi hello (`error`, server **đóng** sau khi gửi): `UNSUPPORTED_VERSION`, `AUTH_FAILED`, `CLIENT_BRANCH_MISMATCH` (ClientId đã đăng ký cho chi nhánh khác).

### 5.2 Mỗi ClientId một kết nối `[ĐX]`

Nếu một `clientId` hello khi kết nối cũ của nó còn sống (thường do cáp bị rút, server chưa phát hiện), server **đóng kết nối cũ** và chấp nhận kết nối mới. Điều này cần cho D2/D5 (nối lại nhanh).

### 5.3 Heartbeat — phát hiện offline `[ĐX]` (đáp ứng REQ-D2 ≤ 5 s)

| Bên | Quy tắc | Giá trị mặc định |
|---|---|---|
| Client | Gửi `ping` mỗi `clientPingIntervalMs` (kể cả khi đang gửi op) | **1000 ms** |
| Server | Trả `pong` ngay, **độc lập** với việc đang xử lý operation/batch (đọc & trả ping không được bị khối bởi DB) | — |
| Client | **Mọi frame nhận được** (pong, result, event) reset đồng hồ liveness. Nếu `now − lastInboundFrame > clientLivenessTimeoutMs` ⇒ chuyển **Offline**, đóng socket | **3000 ms** |
| Server | Không nhận frame nào trong `serverIdleTimeoutMs` ⇒ đóng connection, dọn session | **6000 ms** |

Phân tích worst-case (rút cáp ngay sau khi vừa nhận frame): phát hiện sau ≤ **3 s** + sai số lập lịch timer ⇒ nằm trong ngưỡng 5 s của D2 với biên ~2 s. Nếu `send` ném lỗi / peer RST thì Offline ngay lập tức.

`ping`:

```json
{ "v": 1, "type": "ping", "id": "c-2", "payload": { "clientTime": "2026-12-15T08:30:01.000Z" } }
```

`pong`:

```json
{ "v": 1, "type": "pong", "replyTo": "c-2", "ok": true, "payload": { "serverTime": "2026-12-15T08:30:01.004Z", "serverLastSeq": 1 } }
```

`serverLastSeq` trong pong cho client biết nếu mình đang tụt phía sau (thấy `serverLastSeq > lastSeq` mà không có event ⇒ nên `sync.pull`).

### 5.4 Đóng kết nối

* Client chủ động: có thể gửi `session.bye` rồi đóng; hoặc đóng thẳng (server xử lý như disconnect).
* Server tắt có kế hoạch: gửi `evt.server.shutdown` rồi đóng:

```json
{ "v": 1, "type": "evt.server.shutdown", "payload": { "reason": "SERVER_RESTART", "reconnectAfterMs": 3000 } }
```

* Client rớt (đột ngột/timeout) **không** làm server hay client khác bị ảnh hưởng. Operation đang xử lý dở của client đó **vẫn hoàn tất & commit** (xem §6.5).

### 5.5 Backoff kết nối lại (khuyến nghị client) `[ĐX]`

`500 ms → 1 s → 2 s → 3 s → 3 s …` (trần 3 s, có jitter ±20%). Trần thấp để D5 (ngắt/nối 3 chu kỳ cách nhau ~2 s) vẫn kịp đồng bộ.

---

## 6. Gửi thao tác ghi (operation) — lõi chống trùng & mất dữ liệu

### 6.1 Nguyên tắc `[ĐX]` (phục vụ REQ-SYNC-001, D3, D5)

1. Client **không bao giờ** gửi "tồn mới = X". Chỉ gửi **biến động (delta)**: bán 5, nhập 10, điều chỉnh −5. (Test Case D3 ghi chú đúng điều này.)
2. Mỗi thao tác có **`operationId`** duy nhất do client sinh **trước khi ghi outbox**, bất biến qua mọi lần gửi lại.
3. Server áp dụng mỗi `operationId` **đúng một lần** (DB có `PRIMARY KEY` trên `operationId` — chống trùng kể cả khi 2 request đồng thời).
4. **ACK chỉ được gửi SAU KHI transaction đã COMMIT.** Do đó ACK = "đã nằm bền trong DB".
5. Gửi lại cùng `operationId` luôn nhận **cùng kết quả** (server lưu nguyên phản hồi lần đầu).
6. Mọi thao tác ghi — kể cả khi đang online — đi qua **cùng một đường** outbox → `op.submit` (không có "đường tắt online"). Nhờ vậy D3 (B online) và A (offline) dùng đúng cùng thuật toán.

### 6.2 Cấu trúc `op.submit`

```
payload.operation = {
  operationId   : uuid            (bắt buộc)
  type          : "SALE_CREATE" | "STOCK_RECEIPT" | "STOCK_ADJUST"
                  | "PRODUCT_CREATE" | "PRODUCT_RENAME" | "CONFLICT_RESOLVE"
  clientSeq     : int64           (khuyến nghị)
  createdAtClient : ISO-8601 UTC  (bắt buộc; chỉ để hiển thị/audit, KHÔNG dùng để sắp xếp)
  testRunId     : string | null   (tuỳ chọn)
  body          : object          (theo type, bên dưới)
}
```

Server lấy `branchId`/`clientId` từ **session**, bỏ qua mọi giá trị client khai trong body.

#### 6.2.1 `SALE_CREATE` — phiếu bán/xuất (D3, D5, D7)

```json
{
  "v": 1,
  "type": "op.submit",
  "id": "c-21",
  "payload": {
    "operation": {
      "operationId": "a0000000-0000-4000-8000-000000000001",
      "type": "SALE_CREATE",
      "clientSeq": 17,
      "createdAtClient": "2026-12-15T08:31:02.100Z",
      "testRunId": "RUN-D3-01",
      "body": {
        "documentId": "d0000000-0000-4000-8000-000000000001",
        "documentNo": "A-20261215-0017",
        "note": null,
        "lines": [ { "sku": "SKU-100", "quantity": 5 } ]
      }
    }
  }
}
```

`quantity` là số **dương**; server tính tác động tồn = `−quantity`.

#### 6.2.2 `STOCK_RECEIPT` — phiếu nhập hàng

```json
{
  "v": 1,
  "type": "op.submit",
  "id": "c-22",
  "payload": {
    "operation": {
      "operationId": "a0000000-0000-4000-8000-000000000002",
      "type": "STOCK_RECEIPT",
      "clientSeq": 18,
      "createdAtClient": "2026-12-15T08:35:00.000Z",
      "testRunId": null,
      "body": {
        "documentId": "d0000000-0000-4000-8000-000000000002",
        "documentNo": "A-20261215-0018",
        "note": "Nhap tu NCC Thien Long",
        "lines": [ { "sku": "SKU-100", "quantity": 20 }, { "sku": "SKU-200", "quantity": 10 } ]
      }
    }
  }
}
```

#### 6.2.3 `STOCK_ADJUST` — chỉnh tồn thủ công (D1: 50 → 45)

Trên dây là **delta có dấu** (`−5`), không phải "45". UI có thể cho nhập "tồn mới = 45"; client tự tính `delta = 45 − tồn đang hiển thị` rồi gửi delta. Bắt buộc có `reason`.

```json
{
  "v": 1,
  "type": "op.submit",
  "id": "c-23",
  "payload": {
    "operation": {
      "operationId": "a0000000-0000-4000-8000-000000000003",
      "type": "STOCK_ADJUST",
      "clientSeq": 19,
      "createdAtClient": "2026-12-15T08:30:00.800Z",
      "testRunId": null,
      "body": {
        "documentId": "d0000000-0000-4000-8000-000000000003",
        "documentNo": "A-20261215-0019",
        "reason": "Kiem ke",
        "lines": [ { "sku": "SKU-100", "quantityDelta": -5 } ]
      }
    }
  }
}
```

#### 6.2.4 `PRODUCT_CREATE`

```json
{
  "v": 1,
  "type": "op.submit",
  "id": "c-24",
  "payload": {
    "operation": {
      "operationId": "a0000000-0000-4000-8000-000000000004",
      "type": "PRODUCT_CREATE",
      "clientSeq": 20,
      "createdAtClient": "2026-12-15T08:40:00.000Z",
      "testRunId": null,
      "body": { "sku": "SKU-300", "name": "But chi 2B" }
    }
  }
}
```

Sản phẩm mới có tồn `0`, `metaVersion 1`, `stockVersion 0`. SKU đã tồn tại ⇒ `REJECTED DUPLICATE_SKU`.

#### 6.2.5 `PRODUCT_RENAME` — đổi tên (D4) — xem §7

#### 6.2.6 `CONFLICT_RESOLVE` — giải quyết xung đột — xem §7.4

#### 6.2.7 Ràng buộc nội dung `body`

| Type | Ràng buộc (vi phạm ⇒ `REJECTED`) |
|---|---|
| `SALE_CREATE`, `STOCK_RECEIPT` | `lines` 1…`maxLinesPerOp`; `quantity` nguyên > 0; **không trùng SKU** trong 1 phiếu (`DUPLICATE_LINE`) |
| `STOCK_ADJUST` | như trên, `quantityDelta` nguyên ≠ 0; `reason` không rỗng |
| Mọi loại có `lines` | SKU phải tồn tại (`UNKNOWN_SKU`) và `isActive` (`PRODUCT_INACTIVE`) |
| `documentId` | UUID; nếu đã tồn tại với `operationId` khác ⇒ `REJECTED VALIDATION_FAILED` |
| `operationId` đã dùng với **nội dung khác** | `error` `OPERATION_ID_REUSED` (lỗi lập trình ở client) |

### 6.3 Kết quả `op.submit.result` — ACK / NACK

`payload.result` luôn có **đủ các key** dưới đây (giá trị `null` nếu không áp dụng):

| Key | Ý nghĩa |
|---|---|
| `operationId` | echo |
| `outcome` | `"APPLIED"` \| `"REJECTED"` \| `"CONFLICT"` (+ `"NOT_PROCESSED"` chỉ trong batch §6.6) |
| `duplicate` | `true` nếu đây là **phát lại** kết quả của lần xử lý trước (không áp dụng thêm) |
| `processedAt` | thời điểm server xử lý **lần đầu** |
| `documentId` | phiếu đã tạo (nếu có) |
| `firstSeq`, `lastSeq` | khoảng `seq` của change feed do operation này tạo (`null` nếu không đổi dữ liệu) |
| `products` | mảng `ProductState` **sau** thao tác (để client cập nhật ngay) |
| `warnings` | mảng `{code,sku,stockQty}` — chuẩn hóa mã `NEGATIVE_STOCK_WARNING` (`D-OPEN-1`) |
| `reject` | `{code,message}` khi `REJECTED` |
| `conflict` | đối tượng conflict khi `CONFLICT` (§7.2) |

**Ý nghĩa ACK/NACK và hành động của client:**

| `outcome` | Gọi là | Bền trong DB? | Client phải làm |
|---|---|---|---|
| `APPLIED` (`duplicate` false hoặc true) | **ACK** | ✔ đã commit | Trong **1 transaction cục bộ**: xoá op khỏi outbox **và** áp `products[]` (theo version). |
| `REJECTED` | **NACK vĩnh viễn** | ✔ ghi nhận | **Không gửi lại.** Chuyển op sang danh sách "bị từ chối", báo người dùng; muốn sửa phải tạo op **mới** (operationId mới). |
| `CONFLICT` | **NACK chờ xử lý** | ✔ ghi nhận conflict | **Không gửi lại.** Giữ op ở trạng thái "cần giải quyết", mở UI (§7). |
| *(error `retryable:true` hoặc mất kết nối trước khi nhận result)* | **Không biết** | ? | **Giữ op trong outbox, gửi lại cùng `operationId`.** An toàn tuyệt đối nhờ idempotency. |

> Quy tắc vàng cho client: **chỉ xoá op khỏi outbox khi đã nhận `APPLIED` / `REJECTED` / `CONFLICT` cho đúng `operationId` đó.** Không có result ⇒ coi như chưa gửi.

#### Ví dụ — ACK lần đầu (D3: A bán 5 sau khi B đã bán 3; tồn 42 → 37)

```json
{
  "v": 1,
  "type": "op.submit.result",
  "replyTo": "c-21",
  "ok": true,
  "payload": {
    "result": {
      "operationId": "a0000000-0000-4000-8000-000000000001",
      "outcome": "APPLIED",
      "duplicate": false,
      "processedAt": "2026-12-15T08:36:10.250Z",
      "documentId": "d0000000-0000-4000-8000-000000000001",
      "firstSeq": 4,
      "lastSeq": 4,
      "products": [
        {
          "productId": 1,
          "sku": "SKU-100",
          "name": "But bi",
          "stockQty": 37,
          "stockVersion": 4,
          "metaVersion": 1,
          "isActive": true,
          "updatedAt": "2026-12-15T08:36:10.250Z"
        }
      ],
      "warnings": [],
      "reject": null,
      "conflict": null
    }
  }
}
```

#### Ví dụ — gửi lại sau khi mất ACK (TC-PERSIST-001, D5): `duplicate: true`, tồn **không** bị trừ lần 2

```json
{
  "v": 1,
  "type": "op.submit.result",
  "replyTo": "c-40",
  "ok": true,
  "payload": {
    "result": {
      "operationId": "a0000000-0000-4000-8000-000000000001",
      "outcome": "APPLIED",
      "duplicate": true,
      "processedAt": "2026-12-15T08:36:10.250Z",
      "documentId": "d0000000-0000-4000-8000-000000000001",
      "firstSeq": 4,
      "lastSeq": 4,
      "products": [
        {
          "productId": 1,
          "sku": "SKU-100",
          "name": "But bi",
          "stockQty": 37,
          "stockVersion": 4,
          "metaVersion": 1,
          "isActive": true,
          "updatedAt": "2026-12-15T08:36:10.250Z"
        }
      ],
      "warnings": [],
      "reject": null,
      "conflict": null
    }
  }
}
```

Khi phát lại, `products` là ảnh chụp **tại thời điểm xử lý lần đầu** (có thể cũ hơn hiện tại) — client dùng version để bỏ qua nếu đã có bản mới hơn.

#### Ví dụ — NACK vĩnh viễn

```json
{
  "v": 1,
  "type": "op.submit.result",
  "replyTo": "c-25",
  "ok": true,
  "payload": {
    "result": {
      "operationId": "a0000000-0000-4000-8000-000000000009",
      "outcome": "REJECTED",
      "duplicate": false,
      "processedAt": "2026-12-15T08:41:00.000Z",
      "documentId": null,
      "firstSeq": null,
      "lastSeq": null,
      "products": [],
      "warnings": [],
      "reject": { "code": "UNKNOWN_SKU", "message": "SKU-999 không tồn tại." },
      "conflict": null
    }
  }
}
```

### 6.4 Server xử lý thế nào (để Client/QA hiểu bảo đảm) `[ĐX]`

Chi tiết SQL: `DATABASE_SCHEMA.md` §5. Tóm tắt cho 1 operation (1 transaction):

1. `INSERT` OperationId vào `processed_operation` (`ON CONFLICT DO NOTHING`). Nếu đã có ⇒ trả lại kết quả cũ với `duplicate:true` (kể cả khi bản đầu của một request *đồng thời* khác vừa commit).
2. Khóa dòng sản phẩm, kiểm tra nghiệp vụ.
3. Ghi phiếu + dòng + sổ cái, cập nhật tồn bằng **`stock_qty = stock_qty + delta`** (nguyên tử).
4. Cấp `seq`, ghi `change_log`, lưu kết quả vào `processed_operation`.
5. **COMMIT** → rồi mới (a) gửi `op.submit.result`, (b) phát `evt.changes` cho mọi client.

Bảng sự cố — tại sao không mất / không trùng:

| Điểm đứt | Điều gì đã xảy ra ở DB | Client thấy | Client làm | Kết quả cuối |
|---|---|---|---|---|
| Trước khi server nhận xong frame | Không có gì | Không result | Gửi lại | Áp dụng 1 lần |
| Server đang xử lý, chưa commit | Rollback toàn bộ | Không result / `error` retryable | Gửi lại | Áp dụng 1 lần |
| **Đã commit, chưa gửi ACK** | Dữ liệu đã bền | Không result | Gửi lại | `duplicate:true`, **không trừ lần 2** |
| ACK đã gửi nhưng mất trên đường | Đã bền | Không result | Gửi lại | `duplicate:true` |
| Đứt giữa batch 20 phiếu | k phiếu đầu đã commit | Không result batch | Gửi lại **cả batch** | k phiếu đầu `duplicate:true`, phần còn lại `APPLIED` ⇒ **đúng 20** |
| 5 kết nối cùng gửi 1 operationId (TC-CONC-001) | PK chặn: 1 APPLIED, 4 chờ rồi nhận bản đã commit | 1 `duplicate:false` + 4 `duplicate:true` | — | Tồn giảm đúng 1 lần |

### 6.5 Bảo đảm bắt buộc của server `[ĐX]`

* Đã nhận trọn một frame `op.submit` thì server **luôn xử lý đến cùng (commit hoặc rollback) kể cả khi connection đóng giữa chừng**; không được huỷ transaction vì socket đóng. (Đây là cách QA mô phỏng "mất ACK" mà không cần hook đặc biệt.)
* Không gửi ACK/event trước commit. Không phát event cho dữ liệu chưa commit.
* Lỗi tạm thời (DB down, deadlock sau retry nội bộ) ⇒ rollback, **không** ghi `processed_operation`, trả `error` `retryable:true`.

### 6.6 `op.submitBatch` — gửi nhiều operation (D5, D7)

Dùng để xả outbox nhanh. Tối đa `maxBatchOps` (50) operation. Server xử lý **tuần tự theo thứ tự mảng**, mỗi operation là **một transaction riêng** (không "all-or-nothing" cả batch). Một op `REJECTED`/`CONFLICT` **không** chặn các op sau. Nếu gặp lỗi tạm thời ở op thứ k, server dừng và các op từ k trở đi có `outcome:"NOT_PROCESSED"`.

Client gửi **một batch, chờ result, rồi mới gửi batch tiếp** (để thứ tự và backpressure rõ ràng).

Request (rút gọn còn 2 op cho dễ đọc; thực tế tới 50):

```json
{
  "v": 1,
  "type": "op.submitBatch",
  "id": "c-50",
  "payload": {
    "operations": [
      {
        "operationId": "d5000000-0000-4000-8000-000000000001",
        "type": "SALE_CREATE",
        "clientSeq": 1,
        "createdAtClient": "2026-12-15T09:00:01.000Z",
        "testRunId": "RUN-D5-01",
        "body": {
          "documentId": "d5d00000-0000-4000-8000-000000000001",
          "documentNo": "A-20261215-0001",
          "note": null,
          "lines": [ { "sku": "SKU-100", "quantity": 1 } ]
        }
      },
      {
        "operationId": "d5000000-0000-4000-8000-000000000002",
        "type": "SALE_CREATE",
        "clientSeq": 2,
        "createdAtClient": "2026-12-15T09:00:02.000Z",
        "testRunId": "RUN-D5-01",
        "body": {
          "documentId": "d5d00000-0000-4000-8000-000000000002",
          "documentNo": "A-20261215-0002",
          "note": null,
          "lines": [ { "sku": "SKU-100", "quantity": 1 } ]
        }
      }
    ]
  }
}
```

Response — `results[i]` ứng với `operations[i]`; op thứ 2 ở đây là phát lại:

```json
{
  "v": 1,
  "type": "op.submitBatch.result",
  "replyTo": "c-50",
  "ok": true,
  "payload": {
    "results": [
      {
        "operationId": "d5000000-0000-4000-8000-000000000001",
        "outcome": "APPLIED",
        "duplicate": true,
        "processedAt": "2026-12-15T09:00:05.100Z",
        "documentId": "d5d00000-0000-4000-8000-000000000001",
        "firstSeq": 5,
        "lastSeq": 5,
        "products": [
          { "productId": 1, "sku": "SKU-100", "name": "But bi", "stockQty": 99, "stockVersion": 5, "metaVersion": 1, "isActive": true, "updatedAt": "2026-12-15T09:00:05.100Z" }
        ],
        "warnings": [],
        "reject": null,
        "conflict": null
      },
      {
        "operationId": "d5000000-0000-4000-8000-000000000002",
        "outcome": "APPLIED",
        "duplicate": false,
        "processedAt": "2026-12-15T09:00:08.300Z",
        "documentId": "d5d00000-0000-4000-8000-000000000002",
        "firstSeq": 6,
        "lastSeq": 6,
        "products": [
          { "productId": 1, "sku": "SKU-100", "name": "But bi", "stockQty": 98, "stockVersion": 6, "metaVersion": 1, "isActive": true, "updatedAt": "2026-12-15T09:00:08.300Z" }
        ],
        "warnings": [],
        "reject": null,
        "conflict": null
      }
    ]
  }
}
```

### 6.7 Chính sách tồn kho âm `[ĐÃ CHỐT D-OPEN-1]`

Nhóm đã chốt chính sách (ghi trong `docs/ASSUMPTIONS.md`): **Server chấp nhận mọi phiếu bán hợp lệ kể cả khi số lượng bán làm tồn kho xuống dưới 0 (`stockQty < 0`)**.

* Server ghi nhận phiếu, chi tiết phiếu, sổ cái `inventory_movement` và cập nhật `stock_qty` âm trong cùng transaction.
* Response trả `outcome: "APPLIED"` kèm cảnh báo chuẩn hóa **`NEGATIVE_STOCK_WARNING`** trong `warnings[]` (ví dụ `{"code": "NEGATIVE_STOCK_WARNING", "sku": "SKU-100", "stockQty": -3}`), đồng thời ghi `audit_log` với `event_type = "NEGATIVE_STOCK"`.
* Không sử dụng cờ chặn tồn âm (`AllowNegativeStock=false` / `INSUFFICIENT_STOCK` đã bị loại bỏ). Client phải hiển thị cảnh báo thiếu hàng rõ ràng cho người dùng nhưng **không được chặn hoàn tất phiếu** vì tồn âm.

---

## 7. Xung đột chỉnh sửa metadata (D4) `[ĐX]`

### 7.1 Cơ chế — khóa lạc quan theo `metaVersion`

`PRODUCT_RENAME` mang theo **`baseVersion`** = `metaVersion` client đã thấy khi bắt đầu sửa, và **`baseValue`** = tên client đã thấy.

Server (trong transaction, đã khóa dòng sản phẩm):

* `baseVersion == metaVersion hiện tại` ⇒ áp dụng, `metaVersion += 1`, ghi `change_log` ⇒ `APPLIED`.
* `baseVersion != metaVersion hiện tại` **và** `newName != tên hiện tại` ⇒ **CONFLICT**: *không* áp dụng, *không* ghi đè, ghi `conflict_log` (OPEN) + `audit_log`.
* `baseVersion != ...` nhưng `newName == tên hiện tại` ⇒ không có gì xung đột thật: `APPLIED` (không đổi version, `warnings:[]`).

Request (D4 — A, đang giữ `baseVersion 1`, gửi sau khi B đã đổi tên và đẩy version lên 2):

```json
{
  "v": 1,
  "type": "op.submit",
  "id": "c-60",
  "payload": {
    "operation": {
      "operationId": "a0000000-0000-4000-8000-0000000000a1",
      "type": "PRODUCT_RENAME",
      "clientSeq": 21,
      "createdAtClient": "2026-12-15T09:10:00.000Z",
      "testRunId": null,
      "body": {
        "sku": "SKU-100",
        "newName": "But bi xanh",
        "baseVersion": 1,
        "baseValue": "But bi"
      }
    }
  }
}
```

### 7.2 Phản hồi CONFLICT

```json
{
  "v": 1,
  "type": "op.submit.result",
  "replyTo": "c-60",
  "ok": true,
  "payload": {
    "result": {
      "operationId": "a0000000-0000-4000-8000-0000000000a1",
      "outcome": "CONFLICT",
      "duplicate": false,
      "processedAt": "2026-12-15T09:10:03.500Z",
      "documentId": null,
      "firstSeq": null,
      "lastSeq": null,
      "products": [
        { "productId": 1, "sku": "SKU-100", "name": "But bi xanh Thien Long", "stockQty": 37, "stockVersion": 4, "metaVersion": 2, "isActive": true, "updatedAt": "2026-12-15T09:05:00.000Z" }
      ],
      "warnings": [],
      "reject": null,
      "conflict": {
        "conflictId": "c0000000-0000-4000-8000-0000000000c1",
        "status": "OPEN",
        "field": "name",
        "sku": "SKU-100",
        "baseVersion": 1,
        "baseValue": "But bi",
        "localValue": "But bi xanh",
        "serverValue": "But bi xanh Thien Long",
        "serverVersion": 2,
        "serverUpdatedAt": "2026-12-15T09:05:00.000Z",
        "detectedAt": "2026-12-15T09:10:03.500Z"
      }
    }
  }
}
```

Đủ ba giá trị `baseValue` / `localValue` / `serverValue` theo yêu cầu bằng chứng của TC-D4-001. Trong lúc conflict **OPEN**, **giá trị trên server giữ nguyên** (tên của B) — không giá trị nào bị ghi đè âm thầm.

### 7.3 Luật giải quyết `[ĐÃ CHỐT D-OPEN-2]`

Nhóm đã chốt: **bắt buộc hiển thị hộp thoại để người dùng chọn cách giải quyết** (không tự động phân xử "last-write-wins"). Phiên bản v1 hỗ trợ **đúng 2 lựa chọn** (không hỗ trợ `CUSTOM` trong v1):

| Lựa chọn trên hộp thoại | `decision` | Kết quả |
|---|---|---|
| Giữ tên của server ("But bi xanh Thien Long") | `KEEP_SERVER` | Không đổi sản phẩm; conflict → `RESOLVED` |
| Dùng tên của mình ("But bi xanh") | `KEEP_LOCAL` | Kiểm tra lại `metaVersion == baseVersion`; nếu khớp thì đổi tên theo `localValue`, nếu server lại vừa đổi thì refresh conflict để người dùng chọn lại |

### 7.4 `CONFLICT_RESOLVE`

Giải quyết là **một operation mới** (operationId mới) để chính nó cũng idempotent và có audit.

```json
{
  "v": 1,
  "type": "op.submit",
  "id": "c-61",
  "payload": {
    "operation": {
      "operationId": "a0000000-0000-4000-8000-0000000000a2",
      "type": "CONFLICT_RESOLVE",
      "clientSeq": 22,
      "createdAtClient": "2026-12-15T09:11:00.000Z",
      "testRunId": null,
      "body": {
        "conflictId": "c0000000-0000-4000-8000-0000000000c1",
        "decision": "KEEP_LOCAL",
        "baseVersion": 2
      }
    }
  }
}
```

* `baseVersion` = `serverVersion` trong conflict mà người dùng vừa xem.
* `KEEP_LOCAL`: nếu `metaVersion` hiện tại **vẫn** bằng `baseVersion` ⇒ áp dụng (`metaVersion += 1`), phát `evt.changes` cho `PRODUCT`, conflict → `RESOLVED`, `outcome:"APPLIED"`. Nếu server đã đổi tiếp (`metaVersion` lớn hơn) ⇒ `outcome:"CONFLICT"` với **cùng** `conflictId`, `serverValue/serverVersion` được làm mới (audit `CONFLICT_REFRESHED`) — người dùng quyết định lại.
* `KEEP_SERVER`: không đụng sản phẩm; conflict → `RESOLVED`; `outcome:"APPLIED"`, `products:[]`.
* Lỗi: `REJECTED` với `CONFLICT_NOT_FOUND` / `CONFLICT_NOT_OPEN` / `CONFLICT_FORBIDDEN` (conflict thuộc chi nhánh khác).

Result khi áp dụng thành công (`KEEP_LOCAL`):

```json
{
  "v": 1,
  "type": "op.submit.result",
  "replyTo": "c-61",
  "ok": true,
  "payload": {
    "result": {
      "operationId": "a0000000-0000-4000-8000-0000000000a2",
      "outcome": "APPLIED",
      "duplicate": false,
      "processedAt": "2026-12-15T09:11:01.000Z",
      "documentId": null,
      "firstSeq": 7,
      "lastSeq": 7,
      "products": [
        { "productId": 1, "sku": "SKU-100", "name": "But bi xanh", "stockQty": 37, "stockVersion": 4, "metaVersion": 3, "isActive": true, "updatedAt": "2026-12-15T09:11:01.000Z" }
      ],
      "warnings": [],
      "reject": null,
      "conflict": null
    }
  }
}
```

### 7.5 `conflict.list` — khôi phục UI sau khi khởi động lại

Client có thể mất `result` CONFLICT (tắt app trước khi người dùng xử lý). Gọi lại để lấy các conflict còn mở **của chi nhánh mình**:

```json
{ "v": 1, "type": "conflict.list", "id": "c-70", "payload": { "status": "OPEN" } }
```

```json
{
  "v": 1,
  "type": "conflict.list.result",
  "replyTo": "c-70",
  "ok": true,
  "payload": {
    "conflicts": [
      {
        "conflictId": "c0000000-0000-4000-8000-0000000000c1",
        "status": "OPEN",
        "field": "name",
        "sku": "SKU-100",
        "baseVersion": 1,
        "baseValue": "But bi",
        "localValue": "But bi xanh",
        "serverValue": "But bi xanh Thien Long",
        "serverVersion": 2,
        "serverUpdatedAt": "2026-12-15T09:05:00.000Z",
        "detectedAt": "2026-12-15T09:10:03.500Z"
      }
    ]
  }
}
```

`status` nhận `"OPEN"` hoặc `"RESOLVED"` (để QA xem lịch sử).

### 7.6 Audit `[ĐX]`

Server ghi `audit_log` cho: `CONFLICT_DETECTED`, `CONFLICT_REFRESHED`, `CONFLICT_RESOLVED` (kèm `resolution`, giá trị cuối, chi nhánh, operationId), cùng `OP_REJECTED`, `DUPLICATE_REPLAY`, `NEGATIVE_STOCK`. Xem `DATABASE_SCHEMA.md` §4.

---

## 8. Đồng bộ chiều xuống: push, pull, bootstrap

### 8.1 Push — `evt.changes` (D1) `[ĐX]`

Sau **mỗi commit** làm đổi dữ liệu, server phát cho **mọi** session đang READY (kể cả client gửi op). Mỗi `change` mang **trạng thái đầy đủ** của sản phẩm (upsert tuyệt đối, không phải delta) ⇒ áp dụng lặp lại vô hại.

```json
{
  "v": 1,
  "type": "evt.changes",
  "payload": {
    "prevSeq": 1,
    "seq": 2,
    "changes": [
      {
        "seq": 2,
        "entity": "PRODUCT",
        "op": "UPSERT",
        "originOperationId": "a0000000-0000-4000-8000-000000000003",
        "data": {
          "productId": 1,
          "sku": "SKU-100",
          "name": "But bi",
          "stockQty": 45,
          "stockVersion": 2,
          "metaVersion": 1,
          "isActive": true,
          "updatedAt": "2026-12-15T08:30:01.050Z"
        }
      }
    ]
  }
}
```

* `prevSeq` = `seq` ngay trước change đầu tiên của event; `seq` = `seq` của change cuối. Event liên tiếp phải có `prevSeq` khớp `seq` trước đó.
* Các `entity` chuẩn trong v1 gồm `"PRODUCT"` (`data` là `ProductState`) và `"DOCUMENT"` (`data` là `DocumentState`, phát mỗi khi phiếu nghiệp vụ được commit `[ĐÃ CHỐT D-OPEN-3]`). Client vẫn phải **bỏ qua** `entity` lạ nếu mở rộng về sau.
* Mục tiêu độ trễ `[ĐX]`: server → client trên LAN **≤ 200 ms** (yêu cầu `[ĐỀ]` là ≤ 2 s đầu-cuối).
* **Quy tắc client khi nhận** (`localLastSeq` là cursor đã lưu):

| Điều kiện | Hành động |
|---|---|
| `prevSeq == localLastSeq` | Áp dụng; `localLastSeq = seq` |
| `prevSeq < localLastSeq` (trùng/chồng) | Chỉ áp các change có `seq > localLastSeq`; version-guard bảo vệ phần còn lại |
| `prevSeq > localLastSeq` (**thủng số**) | **Không** áp; gọi `sync.pull(sinceSeq = localLastSeq)` để bù |

* **Chống đếm đôi** (quan trọng cho hiển thị D3): `originOperationId` cho biết change này **đã bao gồm** thao tác nào. Nếu operation đó đang nằm trong outbox của client (chưa kịp nhận ACK), client coi nó **đã được phản ánh** — không cộng thêm delta chờ gửi của nó vào số hiển thị (xem §11.3).

Server **đảm bảo** gửi event theo thứ tự `seq` tăng dần trên mỗi connection; connection chậm (hàng đợi gửi quá lớn) bị đóng để khỏi chặn hệ thống — client chỉ việc kết nối lại và `sync.pull`.

### 8.2 Pull — `sync.pull`

Dùng khi kết nối lại, khi phát hiện thủng số, hoặc cuối bootstrap.

```json
{ "v": 1, "type": "sync.pull", "id": "c-80", "payload": { "sinceSeq": 1, "limit": 200 } }
```

```json
{
  "v": 1,
  "type": "sync.pull.result",
  "replyTo": "c-80",
  "ok": true,
  "payload": {
    "sinceSeq": 1,
    "toSeq": 2,
    "hasMore": false,
    "serverLastSeq": 2,
    "dataEpoch": "5c1d7a52-0e0b-4f0e-9d6e-0a1b2c3d4e5f",
    "changes": [
      {
        "seq": 2,
        "entity": "PRODUCT",
        "op": "UPSERT",
        "originOperationId": "a0000000-0000-4000-8000-000000000003",
        "data": { "productId": 1, "sku": "SKU-100", "name": "But bi", "stockQty": 45, "stockVersion": 2, "metaVersion": 1, "isActive": true, "updatedAt": "2026-12-15T08:30:01.050Z" }
      }
    ]
  }
}
```

* Trả các change có `seq > sinceSeq`, tăng dần, tối đa `limit` (≤ `maxPullLimit`). `hasMore=true` ⇒ gọi tiếp với `sinceSeq = toSeq`.
* `sinceSeq > serverLastSeq` hoặc dữ liệu cũ đã bị dọn ⇒ `error` `RESYNC_REQUIRED` ⇒ client bootstrap lại (§8.3). (v1: server giữ toàn bộ change_log nên chỉ xảy ra khi DB bị reset.)

### 8.3 Bootstrap snapshot cho client mới (D6) `[ĐÃ CHỐT D-OPEN-3]`

Mục tiêu: Client C mới tải **toàn bộ danh mục sản phẩm, tồn kho hiện tại và lịch sử phiếu đã commit (kèm chi tiết phiếu)**, **không khóa** hệ thống, **không bỏ lỡ** thay đổi phát sinh trong lúc tải. Snapshot **không giữ trạng thái ở server**.

* **Phạm vi dữ liệu (`D-OPEN-3`):** Snapshot bao gồm toàn bộ `PRODUCT` và toàn bộ `DOCUMENT` **đã commit** trong Central Database (mọi chi nhánh) cùng chi tiết `lines`. Các phiếu còn nằm trong outbox offline của Client A/B chưa gửi lên server không nằm trong snapshot.

**Các bước (client):**

1. Gửi `snapshot.begin` với `entities: ["PRODUCT", "DOCUMENT"]` → nhận `snapshotSeq` (con trỏ `last_seq` *đã commit* tại thời điểm bắt đầu), `counts` và `dataEpoch`.
2. Lặp `snapshot.page` cho `entity: "PRODUCT"` phân trang theo khóa `afterId` (`productId` tăng dần) cho tới khi `nextAfterId == null`.
3. Lặp `snapshot.page` cho `entity: "DOCUMENT"` phân trang keyset ổn định theo `(receivedAt ASC, documentId ASC)` bằng `afterCursor` (`null` ở trang đầu) cho tới khi `nextCursor == null`.
4. Trong lúc tải, các `evt.changes` đến thì **đệm** (hoặc áp ngay bằng version-guard cho `PRODUCT` và `INSERT OR IGNORE` theo `documentId` cho `DOCUMENT`).
5. Sau trang cuối của cả 2 entity: gọi `sync.pull(sinceSeq = snapshotSeq)` lặp đến `hasMore=false` ⇒ áp các thay đổi `PRODUCT` và `DOCUMENT` phát sinh **sau** `snapshotSeq`.
6. Đặt `localLastSeq = toSeq` của pull cuối, lưu `dataEpoch`; áp các event đã đệm có `seq > localLastSeq`; đánh dấu bootstrap hoàn tất **trong một transaction SQLite cục bộ** (xem `docs/LOCAL_STORAGE.md`).

**Vì sao đúng (không sót, không trùng):** mọi commit trước thời điểm lấy `snapshotSeq` đều **đã nhìn thấy** được ở các trang đọc sau đó; mọi commit sau đó có `seq > snapshotSeq` nên **chắc chắn** nằm trong bước 5. Nếu một dòng/phiếu xuất hiện ở cả snapshot và `sync.pull`, `PRODUCT` được version-guard lọc bản cũ, còn `DOCUMENT` được chống trùng tuyệt đối bằng khóa chính `documentId`.

```json
{ "v": 1, "type": "snapshot.begin", "id": "c-90", "payload": { "entities": ["PRODUCT", "DOCUMENT"] } }
```

```json
{
  "v": 1,
  "type": "snapshot.begin.result",
  "replyTo": "c-90",
  "ok": true,
  "payload": {
    "dataEpoch": "5c1d7a52-0e0b-4f0e-9d6e-0a1b2c3d4e5f",
    "snapshotSeq": 6,
    "counts": { "PRODUCT": 3, "DOCUMENT": 2 },
    "maxPageSize": 500
  }
}
```

Trang `PRODUCT`:

```json
{ "v": 1, "type": "snapshot.page", "id": "c-91", "payload": { "entity": "PRODUCT", "afterId": 0, "afterCursor": null, "limit": 500 } }
```

```json
{
  "v": 1,
  "type": "snapshot.page.result",
  "replyTo": "c-91",
  "ok": true,
  "payload": {
    "entity": "PRODUCT",
    "items": [
      { "productId": 1, "sku": "SKU-100", "name": "But bi", "stockQty": 37, "stockVersion": 4, "metaVersion": 1, "isActive": true, "updatedAt": "2026-12-15T08:36:10.250Z" },
      { "productId": 2, "sku": "SKU-200", "name": "But chi", "stockQty": 10, "stockVersion": 1, "metaVersion": 1, "isActive": true, "updatedAt": "2026-12-15T08:00:00.000Z" }
    ],
    "nextAfterId": null,
    "nextCursor": null
  }
}
```

Trang `DOCUMENT`:

```json
{ "v": 1, "type": "snapshot.page", "id": "c-92", "payload": { "entity": "DOCUMENT", "afterId": null, "afterCursor": null, "limit": 500 } }
```

```json
{
  "v": 1,
  "type": "snapshot.page.result",
  "replyTo": "c-92",
  "ok": true,
  "payload": {
    "entity": "DOCUMENT",
    "items": [
      {
        "documentId": "d0000000-0000-4000-8000-000000000001",
        "documentNo": "A-20261215-0017",
        "docType": "SALE",
        "branchId": 1,
        "branchCode": "BR-A",
        "operationId": "a0000000-0000-4000-8000-000000000001",
        "createdAtClient": "2026-12-15T08:31:02.100Z",
        "receivedAt": "2026-12-15T08:36:10.250Z",
        "note": null,
        "lines": [
          { "lineNo": 1, "sku": "SKU-100", "productName": "But bi", "quantityDelta": -5 }
        ]
      }
    ],
    "nextAfterId": null,
    "nextCursor": null
  }
}
```

### 8.4 `dataEpoch` — khi DB bị reset

Nếu Thành viên 3 reset DB test (hoặc server restore backup), `dataEpoch` đổi. Client thấy `needsBootstrap=true` ⇒ xoá **cache dữ liệu chuẩn gồm sản phẩm, phiếu và chi tiết phiếu** rồi bootstrap lại, **nhưng giữ nguyên outbox** (các operation chưa ACK vẫn phải gửi).

---

## 9. Truy vấn khác

Không có API đọc riêng lẻ ở v1: dữ liệu đọc đi qua snapshot/pull/push; `conflict.list` ở §7.5. Danh sách phiếu của chi nhánh dùng dữ liệu cục bộ (client tự giữ). Nếu cần `op.status` (hỏi trạng thái một danh sách operationId) hoặc `doc.list`, đề xuất thêm ở v1.1 `[CHỜ]`.

---

## 10. Bảng mã lỗi

### 10.1 `error.code` (mức giao thức)

| Code | Đóng kết nối? | `retryable` | Ý nghĩa |
|---|---|---|---|
| `FRAME_INVALID` | **Có** | false | LENGTH sai / không phải UTF-8 / JSON hỏng (§2.3) |
| `BAD_REQUEST` | Không | false | Thiếu field / sai kiểu / giá trị ngoài giới hạn |
| `UNKNOWN_TYPE` | Không | false | `type` không biết |
| `NOT_AUTHENTICATED` | Không | false | Gửi lệnh trước khi `session.hello` thành công |
| `UNSUPPORTED_VERSION` | **Có** | false | `protocolVersion` không hỗ trợ |
| `AUTH_FAILED` | **Có** | false | Sai tài khoản/mật khẩu hoặc bị khoá |
| `CLIENT_BRANCH_MISMATCH` | **Có** | false | ClientId đã gắn với chi nhánh khác |
| `LIMIT_EXCEEDED` | Không | false | Batch/lines/pull limit vượt giới hạn |
| `OPERATION_ID_REUSED` | Không | false | Cùng `operationId` nhưng **nội dung khác** lần đầu |
| `RESYNC_REQUIRED` | Không | false | Cursor không còn hợp lệ ⇒ bootstrap lại |
| `DB_UNAVAILABLE` | Không | **true** | Không kết nối/ghi được DB |
| `INTERNAL` | Không | **true** | Lỗi server không lường trước (đã rollback) |
| `SERVER_SHUTTING_DOWN` | Có | **true** | Server đang tắt |

### 10.2 `result.reject.code` (mức nghiệp vụ, `outcome:"REJECTED"`)

| Code | Ý nghĩa |
|---|---|
| `VALIDATION_FAILED` | Sai định dạng/ràng buộc body (§6.2.7); `message` nêu field |
| `UNKNOWN_SKU` | SKU không tồn tại |
| `PRODUCT_INACTIVE` | SKU đã ngừng bán |
| `DUPLICATE_SKU` | `PRODUCT_CREATE` trùng SKU |
| `DUPLICATE_LINE` | 2 dòng cùng SKU trong 1 phiếu |
| `CONFLICT_NOT_FOUND` / `CONFLICT_NOT_OPEN` / `CONFLICT_FORBIDDEN` | Lỗi `CONFLICT_RESOLVE` |

---

## 11. Nghĩa vụ của Client (Thành viên 2) — để contract chạy đúng

### 11.1 Outbox bền trên đĩa `[ĐỀ D7]` + `[ĐX]` cách làm

* Khi người dùng bấm lưu một thao tác ghi: **sinh `operationId` (+ `documentId`) → ghi vào outbox cục bộ và COMMIT xuống đĩa → mới gửi**. Không giữ trong RAM. (Gợi ý: SQLite `journal_mode=WAL` + `synchronous=FULL`, hoặc cách tương đương bền khi bị kill.)
* Lưu `operationId`, `type`, `body` (JSON gốc), `clientSeq`, `createdAtClient`, trạng thái (`PENDING`, `SENT`, `REJECTED`, `CONFLICT`).
* **Không bao giờ sinh lại `operationId`** khi gửi lại. Gửi lại nguyên `body`.
* Xoá khỏi outbox **chỉ** khi nhận `APPLIED` (kể cả `duplicate:true`); `REJECTED`/`CONFLICT` chuyển trạng thái, không xoá mất (người dùng phải thấy).
* Sau khởi động lại (D7), mọi op `PENDING`/`SENT` được gửi lại — idempotency lo phần trùng.

### 11.2 Vòng đời kết nối `[ĐX]`

```
OFFLINE --(connect + hello OK)--> SYNCING --(pull/bootstrap xong, outbox rỗng/đã xả)--> ONLINE
ONLINE  --(liveness timeout | socket lỗi | evt.server.shutdown)--> OFFLINE  (backoff §5.5)
```

Khi vào `SYNCING`: (1) `needsBootstrap` ⇒ §8.3, ngược lại `sync.pull` đến hết; (2) xả outbox bằng `op.submitBatch` từng đợt; (3) sang `ONLINE`. Trong `OFFLINE`, mọi thao tác vẫn lưu được (REQ-D2/BIZ-001).

### 11.3 Cách hiển thị tồn kho (khuyến nghị, tránh sai lệch tạm thời) `[ĐX]`

Client giữ `serverStock` (từ snapshot/event/result) và cộng **delta các op chưa phản ánh**:

```
hiển thị(sku) = serverStock(sku) + Σ delta(sku) của các op trong outbox CHƯA được server phản ánh
```

Một op coi là **đã được phản ánh** khi client nhận `APPLIED` cho nó, **hoặc** nhận một `change` có `originOperationId` bằng op đó (ví dụ event đến trước ACK). Cập nhật `serverStock` và loại op khỏi tổng phải làm trong **cùng một transaction cục bộ** để UI không nhấp nháy.

Ví dụ D3: A offline hiển thị `45 − 5 = 40`; B bán 3 ⇒ server 42. Khi A nối lại và gửi op: server `42 − 5 = 37`; A nhận ACK (`stockQty 37`) ⇒ hiển thị 37. Không có chỗ nào ghi "tồn = 40" lên server.

### 11.4 Cấm
* Không gửi tồn tuyệt đối làm "dữ liệu cần ghi".
* Không đổi `operationId` khi retry. Không tái sử dụng `operationId` cho nội dung khác.
* Không chặn UI thread khi I/O mạng.

---

## 12. Gợi ý cho Thành viên 3 (Integration Test) — không phải suy đoán

| Muốn kiểm | Cách làm với contract này |
|---|---|
| TC-NET-001 sticky/fragmented | Gửi nhiều frame trong 1 `Send`; hoặc cắt 1 frame thành mảnh 1–5 byte (§2.2) |
| TC-NET-002 frame lỗi | Gửi `00 00 00 00`, `FF FF FF FF`, `LENGTH=1048577`, JSON hỏng ⇒ kỳ vọng server đóng riêng connection đó, client khác vẫn hoạt động |
| TC-PERSIST-001 mất ACK | Gửi `op.submit`, **đóng socket ngay không đọc result**; chờ server commit (poll DB); mở lại, gửi lại **cùng operationId** ⇒ `duplicate:true`, tồn không đổi (§6.5) |
| TC-CONC-001 | 5 socket cùng `operationId` ⇒ đúng 1 result `duplicate:false`, 4 `duplicate:true`, tồn giảm 1 lần |
| D5 | Batch 20 op; đóng socket giữa chừng 3 lần; cuối cùng `SELECT count(*) FROM document WHERE test_run_id=...` = 20 |
| D4 | Hai client; B đổi tên (APPLIED) rồi A gửi rename với `baseVersion` cũ ⇒ `outcome:"CONFLICT"` + dòng ở `conflict_log` và `audit_log` |
| D6 | Tải bootstrap trong khi A/B liên tục gửi op; so snapshot+pull của PRODUCT với `product`, DOCUMENT + lines với `document`/`document_line` |
| Truy vấn đối soát | `src/Inventory.Server/Db/Verification/verify_queries.sql` |
| Đếm theo đợt test | Đặt `testRunId` trên mọi operation của đợt (§4) |

`[CHỜ]` (tuỳ chọn, chỉ khi cần): server có chế độ test `Testing:EnableFaultInjection=true` cho phép message `debug.setFault` (vd "ngắt kết nối sau commit, trước ACK, n lần") — **tắt mặc định**; chỉ làm nếu Thành viên 3 xác nhận cần, vì cách "đóng socket không đọc result" ở trên thường đủ.

---

## 13. Luồng tổng hợp D1 → D7 (tham chiếu chéo)

| Kịch bản | Luồng message chính |
|---|---|
| **D1** | A: `op.submit(STOCK_ADJUST −5)` → server commit → `op.submit.result APPLIED` (cho A) **và** `evt.changes` (cho A, B) → B áp `stockQty 45` (không Refresh) |
| **D2** | A: ngắt mạng → quá `clientLivenessTimeoutMs` không có frame ⇒ UI Offline; thao tác vào outbox. B: không ảnh hưởng (server đóng session A sau `serverIdleTimeoutMs`) |
| **D3** | A offline: op(−5) vào outbox. B online: op(−3) ⇒ 42. A nối lại: `session.hello` → `sync.pull` → `op.submitBatch[op(−5)]` ⇒ 37; `evt.changes(37)` tới A và B |
| **D4** | A offline: `PRODUCT_RENAME(baseVersion 1)`. B: rename ⇒ `metaVersion 2`. A nối lại: result `CONFLICT` ⇒ hộp thoại ⇒ `CONFLICT_RESOLVE` ⇒ `APPLIED` + audit |
| **D5** | A: outbox 20 op. Nối ⇒ `op.submitBatch` ⇒ đứt ⇒ gửi lại cả batch (cùng operationId) ×3 ⇒ DB đúng 20 phiếu |
| **D6** | C: `hello(lastSeq null)` ⇒ `needsBootstrap` ⇒ `snapshot.begin` ⇒ `snapshot.page`… ⇒ `sync.pull(snapshotSeq)` ⇒ ONLINE |
| **D7** | A: 5 op trong outbox (đĩa) ⇒ kill ⇒ mở lại ⇒ outbox còn 5 ⇒ nối mạng ⇒ `op.submitBatch` ⇒ APPLIED ×5 |

---

## 14. Trạng thái các quyết định thiết kế (cập nhật v0.2.1-DRAFT)

| ID | Vấn đề | Quyết định hiện hành | Trạng thái |
|---|---|---|---|
| **D-DB-1** | Hệ quản trị CSDL | **PostgreSQL 16** (`inventory_dev`, `inventory_test`, `inventory_demo`) | **ĐÃ CHỐT** |
| **D-OPEN-1** | Bán vượt/âm tồn | Server **chấp nhận + trả cảnh báo `NEGATIVE_STOCK_WARNING`** (§6.7) | **ĐÃ CHỐT** |
| **D-OPEN-2** | Luật xung đột tên | Hộp thoại người dùng chọn **2 lựa chọn**: `KEEP_SERVER` / `KEEP_LOCAL` (§7.3) | **ĐÃ CHỐT** |
| **D-OPEN-3** | Snapshot/feed có gồm lịch sử phiếu (`DOCUMENT`) không | **CÓ** — bao gồm cả `PRODUCT` và `DOCUMENT` đã commit (§8.3) | **ĐÃ CHỐT** |
| **D-OPEN-4** | Xác thực | username/password gắn chi nhánh, rõ trên LAN (môi trường lab cô lập) | **ĐÃ CHỐT** |
| **D-OPEN-5** | Thư viện `Inventory.Contracts` dùng chung (DTO + hằng) | Đã tạo `ProtocolConstants.cs` + `ProtocolDtos.cs` cho TV2/TV3 tham chiếu | Chờ review TV2/TV3 |
| **D-OPEN-6** | Số liệu heartbeat 1000/3000/6000 ms | Như §5.3 | Chờ đo thực tế TV2 |
| **D-OPEN-7** | `STOCK_ADJUST` luôn là delta (UI tính từ tồn đang hiển thị) | Như §6.2.3 | Chờ xác nhận TV2 |
| **D-OPEN-8** | SKU bắt buộc chữ HOA, server không tự chuẩn hoá | Như §3.4 | Chờ xác nhận TV2 |
| **D-OPEN-9** | Chỉ phát hiện xung đột trên field `name` (v1) | Như §7 | **ĐÃ CHỐT** |

---

## 15. Checklist review trước khi ĐÓNG BĂNG

**Thành viên 2 (Client):**
- [ ] Outbox bền & vòng đời trạng thái op (§11.1) triển khai được với thư viện lưu trữ đã chọn?
- [ ] Công thức hiển thị tồn & chống đếm đôi bằng `originOperationId` (§11.3) hợp lý với UI?
- [ ] Thời lượng heartbeat 1 s/3 s (§5.3) và backoff (§5.5) đạt D2 khi đo thật?
- [ ] Luồng hộp thoại conflict & `CONFLICT_RESOLVE` (§7.3–7.5) khớp thiết kế UI?
- [ ] Bootstrap (§8.3) làm được ở client (tiếp tục/bắt đầu lại)?
- [ ] Đồng ý `STOCK_ADJUST` là delta, SKU chữ HOA (D-OPEN-7, 8)?

**Thành viên 3 (QA):**
- [ ] Các ví dụ JSON đủ để viết test mà không cần hỏi thêm? (mọi ví dụ trong tài liệu đã được parse thử hợp lệ)
- [ ] Hợp đồng "server luôn commit dù socket đóng" (§6.5) đủ để mô phỏng mất ACK?
- [ ] Có cần `debug.setFault` (§12) hay không?
- [ ] `testRunId` (§4) đủ để cô lập dữ liệu D5/D7?
- [ ] Mã lỗi (§10) và hành vi đóng/không đóng kết nối (§2.3) đủ để viết assert cho TC-NET-002?
- [ ] Ghi chú: các TC trong `test_cases_lab_6_a.md` chưa tham chiếu `docs/ASSUMPTIONS.md` — nhóm cần tạo file này (chốt D-OPEN-1, 2).

**Cả nhóm:** đối chiếu §1 với PDF đề gốc; chốt §14; sau đó ghi "FROZEN v1.0" ở đầu file và mọi thay đổi sau đó phải qua `CHANGELOG.md` + báo hai thành viên còn lại.

---

## 16. Lịch sử thay đổi

| Phiên bản | Ngày | Thay đổi |
|---|---|---|
| 0.1.0-DRAFT | 2026-12-15 | Bản nháp đầu tiên của Thành viên 1 |
| 0.2.0-DRAFT | 2026-12-15 | Chốt D-DB-1, D-OPEN-1 (`NEGATIVE_STOCK_WARNING`), D-OPEN-2 (`KEEP_SERVER`/`KEEP_LOCAL`), D-OPEN-3 (`DOCUMENT` snapshot & change feed); bổ sung mapping envelope và `ProtocolDtos.cs` |
