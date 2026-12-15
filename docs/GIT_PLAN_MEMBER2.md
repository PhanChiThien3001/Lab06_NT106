# Kế hoạch commit (nhánh feature/client-offline-winforms)
git checkout -b feature/client-offline-winforms
git config user.name "Tên bạn"; git config user.email "email-github-của-bạn"
1. `feat(client): khởi tạo project WinForms net8.0-windows`
2. `feat(client): giao thức Envelope/DTO và TcpTransport (length-prefix)`
3. `feat(client): LocalDb SQLite với outbox bền vững`
4. `feat(client): SyncEngine - heartbeat, reconnect, gửi ACK`
5. `feat(client): MainForm - tồn kho, bán/nhập, trạng thái`
6. `feat(client): hộp thoại xung đột D4`
7. `docs(client): AI_HANDOFF_MEMBER2, WORK_LOG`
8. `fix(client): ...` sau mỗi lần test đa máy
Mỗi commit xong: `git push -u origin feature/client-offline-winforms`, rồi mở Pull Request vào main.
