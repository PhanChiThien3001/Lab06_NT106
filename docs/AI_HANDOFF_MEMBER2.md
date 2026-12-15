# AI_HANDOFF_MEMBER2 – Client WinForms / Offline-first (Thành viên 2)

## Trạng thái (CHƯA build, CHƯA test – viết khi chưa có INTEGRATION_CONTRACT.md)
| Hạng mục | Trạng thái |
|---|---|
| Khung TCP (length-prefix 4 byte BE + JSON) | Đã viết, chưa chạy |
| SQLite local + outbox bền vững (D7) | Đã viết, chưa chạy |
| Heartbeat/Offline <5s (D2) | Đã viết, chưa đo |
| Gửi delta + OpId + ACK (D3, D5) | Đã viết, chưa chạy |
| Snapshot + push có kiểm tra version (D1, D6) | Đã viết, chưa chạy |
| Conflict đổi tên (D4) | Đã viết, chưa chạy |
| UI WinForms | Đã viết, chưa chạy |

D1–D7: **chưa PASS** (cần test đa máy với server của TV1).

## Giả định contract (PHẢI đối chiếu với TV1 – sửa trong `Protocol/Messages.cs`)
Envelope JSON camelCase: `{type, id, data}`.
- C→S: `LOGIN{branchId,clientId}` (id="login"), `SNAPSHOT_REQ`, `OP{opId,clientId,branchId,type,sku,delta,name,baseVersion,createdAt}` (id=opId), `PING`.
- S→C: `LOGIN_OK` (id="login"), `SNAPSHOT{products[],last}` (có thể chia nhiều gói), `ACK{opId,status,error,product,auditRef}` (id=opId), `PUSH{sku,name,stock,version,nameVersion}`, `PONG`, `ERROR`.
- `OP.type`: SALE/RECEIVE (có phiếu), ADJUST (D1), RENAME. `delta` có dấu; SALE = -qty.
- `ACK.status`: OK | DUPLICATE (OpId đã xử lý -> server vẫn trả OK-like) | REJECTED | CONFLICT.
- Server phải: idempotent theo `opId`; trả `product` mới nhất trong ACK; RENAME so `baseVersion` với `nameVersion` (khác -> CONFLICT, trả bản server trong `product`); `version` tăng mỗi lần sản phẩm đổi; trả PONG cho mỗi PING; PUSH tới các client khác (kể cả khi chính client đó gửi OP là được).
- Xung đột: client chọn mine/theirs -> gửi RENAME mới với `baseVersion = nameVersion của server`.

## Thiết kế chính (để giải thích khi hỏi code)
- **Tồn hiển thị = tồn server + tổng delta còn chờ trong outbox.** Không bao giờ gửi tồn tuyệt đối -> D3: 45 −5 −3 = 37 (server cộng dồn delta).
- **Phiếu + outbox ghi cùng 1 transaction** SQLite (WAL, synchronous=FULL) -> không mất phiếu khi kill process (D7).
- **OpId = GUID tạo 1 lần**, retry dùng lại cùng OpId; chỉ xóa khỏi outbox khi nhận ACK OK/DUPLICATE (D5). Sending bị reset về Pending khi rớt mạng.
- **Stop-and-wait**: gửi từng OP, chờ ACK 4s; timeout -> đóng phiên, reconnect, gửi lại.
- **Heartbeat**: PING mỗi 1s; 3.5s không nhận gì -> Offline (<5s). Ghi socket có timeout 3s.
- **Reconnect backoff** 0.5s → 5s; mỗi phiên 1 TcpClient + 1 receive loop, hủy sạch bằng CancellationToken.
- **Snapshot/Push** chỉ ghi nếu `version >= local` -> snapshot cũ không đè dữ liệu mới (D6).
- **Conflict**: không ghi đè; hộp thoại 2 bản; lưu `conflict_log` + log [AUDIT].

## Hạn chế đã biết
- Push của chính op mình có thể đến trước ACK -> tồn hiển thị có thể lệch 1 nhịp (tự đúng sau ACK).
- Chưa có login mật khẩu (đề chỉ nói "Đăng nhập"; nếu contract yêu cầu, thêm vào LOGIN).
- Chưa có unit test (thuộc TV3 theo phân công).

## Build & chạy
```
dotnet build src/Inventory.Client.WinForms
dotnet run --project src/Inventory.Client.WinForms -- clientA   # tham số = thư mục dữ liệu
```
Dữ liệu local: `%LOCALAPPDATA%\InventoryClient\<tên>\client.db` (mở bằng DB Browser for SQLite để chứng minh D7).

## Việc tiếp theo
1. Đối chiếu contract với TV1, sửa `Messages.cs`.
2. Build trên Windows, chạy thử với server TV1 (localhost trước, rồi LAN).
3. Test D1–D7 cùng TV3, ghi `BUG_LOG.md`.
