# QUYẾT ĐỊNH KỸ THUẬT CHUNG – LAB 6 ĐỀ A: KHO HÀNG NGOẠI TUYẾN

**Phiên bản:** 1.0  
**Trạng thái:** ĐÃ CHỐT – dùng làm căn cứ thống nhất cho tất cả AI Agent và thành viên nhóm  
**Phạm vi:** Database, tồn kho âm, xử lý xung đột đổi tên sản phẩm, bootstrap snapshot, TCP protocol và quy tắc phối hợp.

> Tài liệu này là nguồn quyết định kỹ thuật chung (single source of truth). Mọi Agent phải đọc tài liệu này trước khi thiết kế hoặc sửa code. Không được tự ý chọn phương án khác hoặc tạo schema/contract riêng.

---

## 1. Mục tiêu và nguyên tắc

Bài thực hành yêu cầu ứng dụng desktop C# .NET dùng Windows Forms; máy chủ phải kết nối một CSDL thật; tầng mạng tự triển khai bằng TCP Socket; khi demo, Server và ít nhất hai Client chạy trên các máy tính khác nhau trong cùng mạng. Hệ thống phải hỗ trợ các kịch bản D1–D7, trong đó đặc biệt cần bảo đảm không mất phiếu, không tạo phiếu trùng và không âm thầm ghi đè thay đổi của chi nhánh khác.

Các nguyên tắc bắt buộc:

1. Server là nơi xác nhận trạng thái dữ liệu trung tâm.
2. Client không được kết nối trực tiếp vào Central Database; Client chỉ giao tiếp với Server qua TCP.
3. Mỗi Client có Local Database riêng để làm việc khi Offline và lưu hàng chờ bền vững trên đĩa.
4. Phiếu bán là một nghiệp vụ/giao dịch; không đồng bộ bằng cách gửi một con số tồn kho cũ để Server ghi đè.
5. Mọi thao tác đồng bộ có thể được gửi lại sau mất kết nối nhưng không được làm nghiệp vụ chạy hai lần.
6. Xung đột dữ liệu phải được phát hiện, thông báo và ghi vết; không âm thầm chọn một bên.
7. Test Database phải độc lập với dữ liệu demo/Development.

## 2. Bảng quyết định đã chốt

| Mã | Vấn đề | Quyết định chính thức | Trạng thái |
|---|---|---|---|
| D-DB-1 | Central Database Engine | **PostgreSQL 16** | ĐÃ CHỐT |
| D-OPEN-1 | Chính sách tồn kho âm | **Server chấp nhận phiếu bán hợp lệ, cho phép tồn âm và trả cảnh báo rõ ràng** | ĐÃ CHỐT |
| D-OPEN-2 | Hai chi nhánh cùng đổi tên sản phẩm | **Optimistic concurrency + yêu cầu người dùng chọn cách giải quyết; không tự động chọn bên thắng** | ĐÃ CHỐT |
| D-OPEN-3 | Snapshot khi Client C mới tham gia có cần lịch sử phiếu không | **CÓ. Snapshot phải chứa toàn bộ phiếu đã commit và chi tiết phiếu, bên cạnh dữ liệu danh mục và tồn kho hiện tại** | ĐÃ CHỐT |

Các lựa chọn trên là quyết định thiết kế của nhóm để hoàn thiện đề bài; không được mô tả nhầm thành câu chữ bắt buộc nguyên văn của giảng viên.

---

## 3. D-DB-1 – PostgreSQL 16 là Central Database

### 3.1. Quyết định

- Central Database sử dụng **PostgreSQL 16**.
- Server C# .NET 8 kết nối PostgreSQL bằng provider .NET tương thích, ưu tiên Npgsql.
- Dùng migrations có phiên bản để tạo/cập nhật schema. SQL migration được lưu trong Git và là nguồn chuẩn của cấu trúc database.
- Không chuyển sang SQL Server trong quá trình triển khai, trừ khi cả nhóm thống nhất thay đổi bằng một quyết định phiên bản mới và đã đánh giá toàn bộ tác động.

### 3.2. Vì sao chọn PostgreSQL

- Nhóm đã có cơ sở chạy thử PostgreSQL trong môi trường hiện tại.
- Tránh phải viết lại migrations và kiểm thử lại khi chuyển hệ quản trị.
- Có transaction, constraint, unique index và cơ chế khóa cần thiết cho cập nhật tồn kho đồng thời.
- Phù hợp với Server .NET 8 và triển khai trên máy chủ trong mạng LAN.

### 3.3. Database theo môi trường

| Tên logic | Mục đích | Quy tắc |
|---|---|---|
| `inventory_dev` | Central Development Database | Server development kết nối; dữ liệu dùng tích hợp nhóm |
| `inventory_test` | Integration/QA Database | Dữ liệu riêng, có thể reset; không dùng dữ liệu demo thật |
| `inventory_demo` | Database demo cuối | Chỉ tạo/seed theo kịch bản demo đã chuẩn bị |

Tên có thể điều chỉnh bằng cấu hình môi trường, nhưng engine và schema phải thống nhất. Không commit connection string chứa password vào Git.

### 3.4. Ai được kết nối?

- Chỉ `Inventory.Server` được kết nối trực tiếp PostgreSQL.
- `Inventory.Client` không được chứa PostgreSQL connection string và không truy cập database trung tâm trực tiếp.
- Client gửi request qua TCP; Server xác thực, kiểm tra và thực hiện transaction trên PostgreSQL.
- QA được phép kết nối `inventory_test` bằng tài khoản test riêng hoặc thông qua script kiểm thử. QA không được chạy test làm thay đổi `inventory_dev` hay `inventory_demo`.

### 3.5. Migrations

- Migrations đặt trong `database/migrations/`.
- Có thứ tự phiên bản rõ ràng, ví dụ `001_initial_schema.sql`, `002_add_sync_operations.sql`.
- Mỗi thay đổi schema phải có migration mới; không sửa ngược migration đã được nhóm dùng chung, trừ khi chưa ai áp dụng và cả nhóm xác nhận.
- Có lệnh/script tạo database mới, apply migrations và seed dữ liệu.
- Có script reset riêng cho `inventory_test`; tuyệt đối không có lệnh reset demo/dev dễ bị chạy nhầm.

---

## 4. D-OPEN-1 – Chấp nhận tồn kho âm và cảnh báo

### 4.1. Quyết định

Server **chấp nhận một phiếu bán hợp lệ kể cả khi số lượng bán làm tồn kho xuống dưới 0**. Server phải ghi nhận phiếu và các bút toán tồn kho trong transaction, sau đó trả kết quả thành công kèm cảnh báo thiếu hàng.

Không được âm thầm từ chối hoặc xóa phiếu chỉ vì tồn kho trung tâm hiện không đủ. Chính sách này ưu tiên bảo toàn giao dịch bán hàng được thực hiện tại chi nhánh khi Offline.

### 4.2. Quy tắc xử lý

1. Client kiểm tra dữ liệu cơ bản: SKU tồn tại trong dữ liệu local, số lượng bán là số nguyên dương, phiếu có mã định danh duy nhất.
2. Khi Online, Server xác thực chi nhánh, sản phẩm, dữ liệu và OperationId.
3. Server xử lý phiếu bán trong một transaction: ghi phiếu, chi tiết phiếu, ghi biến động kho và cập nhật số tồn.
4. Nếu tồn sau giao dịch nhỏ hơn 0, vẫn commit giao dịch và trả cảnh báo `NEGATIVE_STOCK_WARNING`.
5. Server phát sự kiện cập nhật sau khi transaction đã commit.
6. Client phải hiển thị cảnh báo rõ ràng; không được chỉ hiện thông báo thành công chung chung.

### 4.3. Ví dụ

Tồn trung tâm trước giao dịch là 2; chi nhánh đồng bộ phiếu bán 5 sản phẩm:

- Phiếu vẫn được ghi nhận đúng một lần.
- Tồn mới là `-3`.
- Response báo accepted và kèm cảnh báo tồn âm.
- Lịch sử giao dịch phải cho phép truy vết nguyên nhân tồn âm.

### 4.4. Không được hiểu sai

- Cho phép tồn âm không có nghĩa là cho phép dữ liệu sai định dạng, số lượng bằng 0/âm, SKU không hợp lệ hoặc chi nhánh không hợp lệ.
- Không được bỏ qua transaction hoặc idempotency.
- D3 vẫn phải ra đúng 37: tồn 45, A bán 5, B bán 3; kết quả `45 - 5 - 3 = 37`.
- Cảnh báo tồn âm chỉ xuất hiện khi kết quả thực sự âm.

---

## 5. D-OPEN-2 – Xử lý xung đột đổi tên sản phẩm bằng người dùng quyết định

### 5.1. Quyết định

Dùng **optimistic concurrency**. Mỗi sản phẩm có `Version`/`Revision` tăng khi cập nhật. Client gửi giá trị mới cùng version mà Client đã đọc.

Nếu version trên Server đã thay đổi, Server không ghi đè. Server trả conflict response chứa giá trị hiện tại và giá trị Client muốn cập nhật. Ứng dụng hiển thị hộp thoại để người dùng chọn cách giải quyết.

Không dùng quy tắc “last write wins” một cách im lặng.

### 5.2. Luồng xử lý

1. Client A và B cùng đọc sản phẩm ở version `v1`.
2. A đổi tên và cập nhật thành công; Server nâng version lên `v2`.
3. B gửi tên khác với `ExpectedVersion = v1`.
4. Server phát hiện version không khớp, không ghi đè dữ liệu hiện tại.
5. Server trả `CONFLICT` với tối thiểu: ProductId, giá trị hiện tại, giá trị đề xuất, version hiện tại, branch/client nguồn.
6. Client hiển thị lựa chọn cho người dùng:
   - **Giữ giá trị trên Server:** kết thúc conflict, không áp dụng tên đề xuất của Client.
   - **Áp dụng giá trị của tôi:** gửi một lệnh resolve mới dựa trên version hiện tại; Server kiểm tra version lần nữa trước khi commit.
7. Server lưu audit/conflict resolution: ai chọn, chọn phương án nào, giá trị trước/sau và thời điểm.
8. Sau khi giải quyết, Server broadcast bản cập nhật đã commit cho các Client liên quan.

### 5.3. Yêu cầu kỹ thuật

- `UPDATE products ... WHERE product_id = @id AND version = @expectedVersion` hoặc cơ chế tương đương.
- Nếu số row cập nhật bằng 0 thì trả conflict, không được tự ghi đè.
- Resolve conflict cũng phải kiểm tra version để tránh một xung đột mới trong lúc người dùng đang mở hộp thoại.
- Conflict có trạng thái như `PENDING`, `RESOLVED_SERVER`, `RESOLVED_LOCAL`.
- Việc resolve phải có OperationId riêng và idempotent.

---

## 6. D-OPEN-3 – Snapshot D6 bao gồm lịch sử phiếu

### 6.1. Quyết định

**Có bao gồm lịch sử phiếu.** Khi Client C mới, chưa có Local Database đăng nhập lần đầu, Server phải cung cấp snapshot nhất quán gồm:

1. Danh sách chi nhánh và thông tin cần thiết.
2. Danh mục sản phẩm/SKU và trạng thái sản phẩm.
3. Tồn kho hiện tại theo từng chi nhánh.
4. Toàn bộ phiếu bán/xuất đã commit.
5. Chi tiết từng phiếu.
6. Version/revision và mốc đồng bộ cần thiết để Client tiếp tục nhận thay đổi sau snapshot.

Có thể lưu lịch sử biến động kho và audit ở Server; snapshot tối thiểu phải chứa đủ dữ liệu nghiệp vụ để Client C hiển thị dữ liệu và lịch sử phiếu như các Client khác. Nếu giao diện có màn hình lịch sử biến động kho thì dữ liệu tương ứng cũng phải được đưa vào snapshot hoặc API tải tiếp.

### 6.2. Không đưa vào snapshot

- Hàng chờ Offline chưa được Server nhận/commit của Client A hoặc B không nằm trong Central Database, do đó không thể xuất hiện trong snapshot của C.
- Secret, password, token đăng nhập và dữ liệu cấu hình riêng của máy Client không được đồng bộ như dữ liệu nghiệp vụ.

### 6.3. Snapshot nhất quán và không chặn Client khác

- Snapshot phải được tạo từ một mốc dữ liệu nhất quán, kèm `SnapshotRevision`/`EventSequence`.
- Trong lúc C tải snapshot, A và B vẫn được phép hoạt động bình thường.
- Server tiếp tục nhận và commit giao dịch của A/B.
- Sau khi C nhận snapshot tại mốc `S`, C phải nhận hoặc pull các event có sequence lớn hơn `S` để bắt kịp thay đổi xảy ra trong lúc tải.
- Không được bỏ sót event ở khoảng giữa lúc chụp snapshot và lúc C bắt đầu nhận push.
- Nếu snapshot lớn, có thể phân trang/chunk nhưng phải có tổng số phần, checksum hoặc cơ chế xác nhận hoàn tất và khả năng tiếp tục tải an toàn.

---

## 7. TCP Contract tối thiểu phải thống nhất

Các Agent phải dùng cùng framing và envelope message. Chi tiết đầy đủ được ghi trong `docs/INTEGRATION_CONTRACT.md`.

### 7.1. Framing

- TCP là byte stream, không phải message transport.
- Mỗi message dùng **4-byte unsigned length prefix theo Big-Endian**, theo sau là đúng số byte UTF-8 JSON.
- Giới hạn payload đề xuất: 1 MiB cho message thông thường; snapshot lớn phải chia chunk hoặc dùng paging.
- Receiver phải đọc đủ 4 byte header và đủ payload; không giả định một lần `ReadAsync` trả toàn bộ message.

### 7.2. Message envelope

Envelope tối thiểu:

```json
{
  "protocolVersion": 1,
  "messageType": "REQUEST",
  "requestId": "uuid-for-this-connection-request",
  "operationId": "stable-uuid-for-business-operation-or-null",
  "type": "Sale.Create",
  "payload": {}
}
```

Response phải có `requestId`, `operationId` nếu có, `status`, `payload` hoặc `error`, và cảnh báo nếu có. Push event phải có `eventId`/`eventSequence` để Client phát hiện event thiếu hoặc nhận lại.

### 7.3. ACK/NACK và idempotency

- Server chỉ ACK thành công **sau khi transaction đã commit**.
- Client retry cùng một nghiệp vụ phải dùng lại **cùng OperationId**, không tạo OperationId mới.
- Server có unique constraint trên OperationId (hoặc phạm vi kết hợp được contract quy định) và lưu kết quả xử lý.
- Nếu OperationId đã xử lý, Server trả lại kết quả cũ; không tạo phiếu hoặc trừ kho lần hai.
- Lỗi mạng trước khi nhận ACK được xem là kết quả chưa rõ; Client giữ nguyên outbox và retry cùng OperationId.
- NACK chỉ dùng cho lỗi validation/business/permanent theo contract. Lỗi tạm thời của Server không được khiến Client xóa phiếu khỏi outbox.

### 7.4. Heartbeat và phát hiện Offline

Để đáp ứng D2 (Client phải hiện Offline trong vòng 5 giây), dùng heartbeat ở tầng ứng dụng, không chỉ dựa vào TCP KeepAlive mặc định:

- Heartbeat định kỳ khoảng 1 giây.
- Nếu không nhận heartbeat/response hợp lệ trong ngưỡng tối đa 5 giây, Client chuyển trạng thái Offline rõ ràng.
- Khi kết nối phục hồi, Client reconnect và đồng bộ outbox bền vững.
- Các ngưỡng phải cấu hình được và được QA đo khi demo.

### 7.5. Push event D1

- Sau khi Server commit thay đổi sản phẩm/tồn kho, Server phát event cho các Client đang đăng ký.
- Client nhận event và cập nhật UI/local cache.
- Mục tiêu demo D1: Client B thấy tồn mới trong vòng 2 giây, không cần bấm Refresh.
- Event phải có sequence/revision; khi phát hiện gap, Client yêu cầu pull delta/snapshot thay vì tự đoán dữ liệu.

---

## 8. Canonical entities – tên nghiệp vụ dùng chung

Schema chi tiết thuộc `DATABASE_SCHEMA.md`, nhưng tất cả Agent phải thống nhất các khái niệm và tên nghiệp vụ sau (tên bảng vật lý chỉ được đổi nếu có ghi mapping rõ trong schema):

| Entity | Ý nghĩa |
|---|---|
| `Branch` | Chi nhánh |
| `Product` | Mặt hàng/SKU |
| `BranchInventory` | Tồn hiện tại của một sản phẩm tại một chi nhánh |
| `SalesReceipt` | Phiếu bán/xuất |
| `SalesReceiptLine` | Dòng sản phẩm và số lượng trong phiếu |
| `InventoryMovement` | Bút toán tăng/giảm tồn kho có thể truy vết |
| `SyncOperation` | Theo dõi OperationId và kết quả xử lý chống trùng |
| `ProductConflict` | Xung đột cập nhật sản phẩm và kết quả resolve |
| `ServerEvent` | Event/sequence để push hoặc pull delta |

Quy tắc:

- SKU-100 là dữ liệu seed bắt buộc cho các kịch bản demo.
- Mỗi `SalesReceipt` có `OperationId` duy nhất để idempotency.
- Một receipt có một hoặc nhiều `SalesReceiptLine`.
- Mọi thay đổi tồn kho do nghiệp vụ phải có `InventoryMovement` tương ứng.
- Tồn kho không được chỉnh trực tiếp tùy tiện ngoài luồng nghiệp vụ được Server kiểm soát.

---

## 9. Quy tắc trách nhiệm và quyền sửa file

| Vai trò | Quyền sở hữu chính | Không được tự ý làm |
|---|---|---|
| Database Architect Agent | Bản nháp schema, migrations ban đầu, seed và hướng dẫn setup | Thay đổi contract sau khi đã được nhóm duyệt mà không báo các bên |
| Thành viên 1 – Server | Server, repository/data access, áp dụng migrations trên Central DB | Đổi tên cột/message mà không cập nhật contract và báo Client/QA |
| Thành viên 2 – Client | WinForms, Local SQLite, durable outbox, TCP client | Kết nối trực tiếp PostgreSQL; tự tạo schema trung tâm khác |
| Thành viên 3 – QA | Test plan, test cases, test scripts, test DB riêng, bug log | Chạy reset/test phá hủy trên Development/Demo DB |

### Nguồn chuẩn trong Git

- `database/migrations/`: nguồn chuẩn để dựng Central Database.
- `docs/DATABASE_SCHEMA.md`: mô tả cấu trúc dữ liệu chuẩn.
- `docs/INTEGRATION_CONTRACT.md`: nguồn chuẩn cho TCP message và luồng đồng bộ.
- `docs/LOCAL_STORAGE.md`: cấu trúc Local SQLite và outbox của Client.
- `docs/QA/`: Test Plan, Test Cases, kết quả và hướng dẫn Test Database.

Mọi thay đổi phải được thực hiện qua Pull Request/commit có mô tả, cập nhật migration hoặc contract tương ứng. Không sửa trực tiếp database mà không có migration ghi nhận.

---

## 10. Quy trình review và đóng băng v1

1. Database Architect Agent tạo bản nháp schema + migrations + seed.
2. Thành viên 1 review khả năng transaction, idempotency, xử lý tồn kho và truy vấn Server.
3. Thành viên 2 review khả năng biểu diễn dữ liệu local, outbox, đồng bộ lại và conflict UI.
4. Thành viên 3 review khả năng kiểm thử D1–D7, reset test data và xác minh bằng SQL.
5. Cả nhóm chốt `DATABASE_SCHEMA v1` và `INTEGRATION_CONTRACT v1`.
6. Sau khi đóng băng, không tự ý thay đổi breaking change. Nếu cần đổi, tạo mục `Change Request` gồm lý do, tác động đến Server, Client, QA, migration và kế hoạch tương thích.

---

## 11. Checklist nghiệm thu quyết định

- [ ] Tất cả Agent xác nhận dùng PostgreSQL 16 cho Central Database.
- [ ] Tất cả Agent xác nhận Client chỉ giao tiếp với Server qua TCP.
- [ ] Tất cả Agent xác nhận cho phép tồn âm và phải cảnh báo.
- [ ] Tất cả Agent xác nhận conflict đổi tên cần người dùng chọn, có audit.
- [ ] Tất cả Agent xác nhận snapshot D6 có danh mục, tồn hiện tại, phiếu đã commit và chi tiết phiếu.
- [ ] OperationId được giữ nguyên qua mọi lần retry.
- [ ] ACK chỉ gửi sau commit.
- [ ] Local outbox được lưu bền vững trên đĩa.
- [ ] Test Database được cô lập với dữ liệu Development/Demo.
- [ ] D1–D7 có Test Case và tiêu chí PASS rõ ràng.

## 12. Câu lệnh yêu cầu tất cả Agent tuân thủ

> Trước khi code, hãy đọc `docs/QUYET_DINH_KY_THUAT_CHUNG_LAB6_DE_A.md`, `docs/DATABASE_SCHEMA.md` và `docs/INTEGRATION_CONTRACT.md`. Các quyết định trong tài liệu này đã được nhóm chốt. Không tự ý đổi PostgreSQL sang SQL Server, không tự đổi chính sách tồn âm, không tự chọn bên thắng khi có conflict, và không bỏ lịch sử phiếu khỏi snapshot D6. Nếu phát hiện mâu thuẫn kỹ thuật, hãy ghi Change Request và nêu tác động; không âm thầm triển khai một quyết định khác.

---

**Kết thúc – Quyết định kỹ thuật chung v1.0**
