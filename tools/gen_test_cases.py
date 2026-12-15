import json, collections
D=[]
def tc(id,req,typ,pri,lvl,pre,steps,exp,notes=""):
    D.append(dict(id=id,req=req,type=typ,pri=pri,lvl=lvl,pre=pre,steps=steps,exp=exp,notes=notes))
T3="3 máy khác nhau cùng LAN (Server, A, B)"
# ---- D1-D7
tc("TC-D1-001","RQ-D1, REQ-D1, REQ-TOP-001","Acceptance","Critical","System/Manual",f"{T3}; A,B Online; SKU-100=50 trên Server/A/B (seed bằng seed_reset_test.sql hoặc script demo).",
 ["Ghi độ lệch đồng hồ A/B/Server.","Trên A sửa tồn SKU-100 từ 50 xuống 45, lưu.","Quan sát B (KHÔNG bấm Refresh), đo thời gian từ lúc A lưu đến khi B hiện 45.","Query DB: tồn SKU-100."],
 "B hiện 45 trong ≤2.0 s không refresh; A và B đều Online; DB = 45.","Ghi host/máy, thời gian đo, log broadcast.")
tc("TC-D2-001","RQ-D2, REQ-D2, REQ-BIZ-001","Acceptance","Critical","System/Manual",f"{T3}; A,B Online; SKU-100=45.",
 ["Tắt network adapter (hoặc rút cáp) máy A, bấm đồng hồ; không thao tác UI A.","Ghi thời điểm A hiện Offline.","Khi A Offline: tạo phiếu bán / sửa dữ liệu trên A.","Trên B: xem tồn và tạo 1 giao dịch."],
 "A hiện Offline rõ ràng ≤5.0 s; A vẫn tạo/sửa/bán và lưu cục bộ; B vẫn Online, hoạt động bình thường.","Dùng powershell/offline_timer.ps1 hoặc đo bằng video.")
tc("TC-D3-001","RQ-D3, REQ-D3, REQ-SYNC-001","Acceptance","Critical","System/Manual",f"{T3}; SKU-100=45 (tiếp sau D1).",
 ["A Offline (xác nhận).","A bán 5 SKU-100 (local hiện 40).","B (Online) bán 3 SKU-100 (Server/B còn 42).","Bật lại mạng A, chờ sync xong.","Kiểm tra tồn trên A, B; chạy sql/verify_d3.sql."],
 "Tồn SKU-100 = 37 trên A, B và DB (không phải 40, không phải 42). Đúng 2 phiếu / 2 InventoryMovement (-5, -3), mỗi OperationId áp dụng đúng 1 lần.","Thành viên F3 phải giải thích được thiết kế delta+OperationId.")
tc("TC-D4-001","RQ-D4, REQ-D4, REQ-SYNC-001","Acceptance","Critical","System/Manual",f"{T3}; SKU-100 tên gốc 'But bi', cùng Version trên Server/A/B.",
 ["A Offline.","A đổi tên thành 'But bi xanh', lưu.","B (Online) đổi thành 'But bi xanh Thien Long', lưu.","Nối lại mạng A."],
 "Phát hiện CONFLICT (không ghi đè). Hiện hộp thoại cho người dùng chọn (theo D-OPEN-2). Có bản ghi ProductConflict/audit: giá trị gốc, local, server, người chọn, thời điểm, trạng thái. Không âm thầm chọn một bên.","Theo QUYET_DINH §5, không dùng last-write-wins.")
tc("TC-D5-001","RQ-D5, REQ-D5, REQ-SYNC-001","Acceptance","Critical","System/Manual",f"{T3}; DB reset/gắn TestRunId; SKU-100=100; 0 phiếu của phiên test.",
 ["A Offline.","A tạo 20 phiếu xuất, mỗi phiếu 1 SKU-100.","Nối mạng A; ~1 s sau khi sync bắt đầu thì ngắt (lần 1) — dùng powershell/flap_adapter.ps1.","Chờ 2 s, nối, ~1 s sau ngắt (lần 2).","Chờ 2 s, nối, ~1 s sau ngắt (lần 3).","Nối ổn định, chờ outbox về 0.","Chạy sql/verify_d5.sql và đối chiếu UI A."],
 "DB có đúng 20 phiếu, 20 OperationId duy nhất, tồn 100→80, outbox A = 0, UI A khớp DB.","Ghi timeline ngắt/nối và log retry/ACK.")
tc("TC-D6-001","RQ-D6, REQ-D6, REQ-TOP-001","Acceptance","Critical","System/Manual","4 máy cùng LAN (Server, A, B, C); A,B Online; C chưa từng chạy, local DB trống.",
 ["Chụp/ghi thư mục dữ liệu local của C đang trống.","Chạy C, cấu hình Server, đăng nhập.","Trong lúc C đang tải: tạo phiếu trên A và B liên tục.","Chờ C xong, so sánh số liệu C/A/B/Server."],
 "C tải đủ dữ liệu và khớp A, B, Server (kể cả giao dịch phát sinh trong lúc tải); A, B không bị khóa.","Nên seed 500–1000 SKU để thấy rõ quá trình tải.")
tc("TC-D7-001","RQ-D7, REQ-D7, REQ-SYNC-001","Acceptance","Critical","System/Manual",f"{T3}; A Online; SKU-100=80; outbox A rỗng.",
 ["A Offline.","A tạo 5 phiếu xuất (mỗi phiếu 1).","Kill process A bằng Task Manager (End Task) — không đóng form.","Mở lại A khi vẫn Offline, xem hàng chờ; chụp local DB/outbox.","Nối mạng, chờ sync; chạy sql/verify_d7.sql."],
 "Sau restart: 5 phiếu còn trong outbox (trên đĩa). Sau sync: Server có đúng 5 phiếu không trùng; tồn 80→75 trên Server/A/B.","Thu file local DB trước/sau kill.")
# ---- Arch / process
tc("TC-ARCH-001","RQ-ENV-01, REQ-ARCH-001","Functional","High","Static/Manual","Có mã nguồn client.",["Kiểm tra .csproj client: TargetFramework net*-windows, UseWindowsForms=true.","Xác nhận không dùng WPF/MAUI/Web/Console làm client chính."],"Client là WinForms C# .NET.")
tc("TC-ARCH-002","RQ-SRV-01, REQ-ARCH-002","Integration","Critical","Integration","Server chạy, PostgreSQL 16 thật.",["Đọc cấu hình Server (không in password).","Gửi 1 phiếu bán; query trực tiếp inventory_test xác nhận bản ghi.","Kiểm tra không có provider in-memory/mock trong build chạy nghiệm thu."],"Dữ liệu nằm trong PostgreSQL thật; không in-memory DB.")
tc("TC-TOP-001","RQ-DEMO-01, REQ-TOP-001","System/Manual","Critical","System/Manual","Các máy vật lý/ảo riêng cùng LAN.",["Ghi hostname/IP của Server, A, B (và C).","Chụp ipconfig mỗi máy; xác nhận cùng subnet.","Xác nhận Server không chạy chung máy với client khi demo."],"Server và ≥2 client trên các máy khác nhau cùng mạng.")
tc("TC-AUDIT-001","RQ-GIT-01, REQ-GIT-001","Process","High","Static","Repo Git của nhóm.",["Chạy tools/DemoAndFaultTools/powershell/git_audit.ps1 hoặc `git shortlog -sne --all`.","Đối chiếu danh sách thành viên."],"Có commit thật của mọi thành viên (QA, Server, Client).")
tc("TC-NET-001","RQ-NET-01, REQ-NET-001","Integration","High","Integration","Server chạy; 50 message hợp lệ.",["Gửi nhiều message dồn trong 1 lần Send (sticky).","Gửi 1 message bị cắt 1–5 byte mỗi lần (fragmented) — có thể dùng fault_proxy --fragment."],"Giải mã đủ, đúng thứ tự 100%; không crash parser.")
tc("TC-NET-002","RQ-NET-01, REQ-NET-001","Negative","High","Integration","Server chạy bình thường.",["Gửi header length quá lớn (>1 MiB), length=0, JSON hỏng.","Ngay sau đó kết nối client hợp lệ khác."],"Server đóng kết nối vi phạm, ghi log, không crash; client khác phục vụ bình thường.")
tc("TC-NET-003","RQ-NET-01, REQ-NET-001","Functional","Critical","Static","Có mã nguồn.",["Chạy powershell/scan_forbidden.ps1: tìm SignalR, Grpc, WebSocket, System.Net.WebSockets, ClientWebSocket, RPC codegen trong .csproj/.cs.","Xác nhận dùng TcpClient/TcpListener/Socket thuần."],"Không có công nghệ bị cấm; framing do nhóm tự viết (4-byte BE length + UTF-8 JSON).")
tc("TC-NET-004","RQ-NET-01","Negative","High","Integration","Server chạy.",["Gửi header length=100 nhưng chỉ gửi 30 byte payload rồi đóng socket."],"Server dọn kết nối, không treo/crash, client khác không ảnh hưởng.")
tc("TC-NET-005","RQ-NET-01","Negative","High","Integration","Server chạy; 3 client hợp lệ.",["1 client gửi dữ liệu rác liên tục; 2 client còn lại tiếp tục bán hàng."],"2 client hợp lệ không bị treo/sập, giao dịch vẫn đúng.")
tc("TC-NET-006","REQ-D2 (heartbeat §7.4)","Functional","High","Integration","Server + client test.",["Chặn heartbeat/response (fault_proxy --blackhole) và đo thời gian client báo Offline."],"Offline ≤5 s; ngưỡng cấu hình được.","Heartbeat ~1 s theo quyết định kỹ thuật.")
tc("TC-NEG-001","RQ-D2, REQ-D2, REQ-BIZ-001","Negative","High","System/Manual","Server + Client A Online; SKU-100=50.",["Dừng tiến trình Server đột ngột.","Đo thời gian A báo Offline; tạo 1 giao dịch offline.","Khởi động lại Server; quan sát A tự reconnect + sync."],"A Offline ≤5 s, bán được offline, tự reconnect và sync đủ.")
# ---- Idempotency / persistence
tc("TC-PERSIST-001","RQ-D3, REQ-SYNC-001","Persistence","Critical","Integration","Server + inventory_test; SKU-100=50.",["Gửi OP-TEST-999 (bán 2); Server commit (tồn 48) nhưng proxy chặn ACK (fault_proxy --drop-s2c).","Client kết nối lại, gửi lại cùng OP-TEST-999."],"Server nhận ra OperationId đã xử lý, trả lại kết quả cũ; tồn vẫn 48; đúng 1 bản ghi OP-TEST-999.")
tc("TC-IDEMP-001","REQ-SYNC-001","Functional","Critical","Integration","SKU-100=50.",["Gửi cùng OperationId 3 lần tuần tự."],"Chỉ áp dụng 1 lần (tồn đúng), lần 2,3 trả kết quả cũ.")
tc("TC-CONC-001","REQ-SYNC-001","Concurrency","High","Integration","SKU-100=50.",["5 kết nối TCP đồng thời gửi cùng OperationId OP-CONC-001 (bán 5)."],"Tồn cuối 45; 1 phiếu; 4 request còn lại nhận phản hồi idempotent.")
tc("TC-PERSIST-002","REQ-SYNC-001, REQ-D5","Fault/recovery","High","Integration","Outbox nhiều phiếu.",["Restart Server giữa lúc sync.","Client reconnect, retry."],"Không mất/trùng phiếu; số phiếu = số OperationId duy nhất.")
tc("TC-PERSIST-003","REQ-SYNC-001","Fault/recovery","High","Integration","Có hook gây lỗi giữa transaction (do Server owner cung cấp) hoặc kill kết nối DB.",["Gây lỗi giữa ghi phiếu/lines/movement/inventory.","Query DB."],"Rollback toàn bộ: không phiếu nửa vời (receipt không có lines/movement); client không nhận ACK; retry thành công đúng 1 lần.","Có thể BLOCKED nếu chưa có hook.")
# ---- Offline queue
tc("TC-QUEUE-001","REQ-D7","Persistence","Critical","System/Manual","A Offline, 3 phiếu pending.",["Đóng app bình thường, mở lại."],"3 phiếu còn trong hàng chờ; sync đủ khi online.")
tc("TC-QUEUE-002","REQ-SYNC-001","Persistence","Medium","System/Manual","A Offline.",["Tạo 200 phiếu pending, restart app, nối mạng."],"Đủ 200 phiếu, không trùng, thứ tự hợp lý.")
tc("TC-QUEUE-003","REQ-SYNC-001","Negative","High","Integration","Outbox có 5 item, 1 item không hợp lệ (SKU lạ).",["Sync outbox."],"Item lỗi bị NACK vĩnh viễn và hiển thị/ghi vết; 4 item còn lại vẫn sync; không item nào bị mất âm thầm.")
tc("TC-QUEUE-004","REQ-D7","Fault/recovery","Medium","Analysis/Manual","Local DB bị khóa/read-only/đầy đĩa (giả lập).",["Tạo phiếu khi không ghi được local DB."],"UI báo lỗi rõ, không hiển thị 'đã lưu' sai; không mất dữ liệu đã lưu trước đó.","Có thể chỉ phân tích code nếu không giả lập được.")
# ---- Concurrency
tc("TC-CONC-002","RQ-D3, REQ-SYNC-001","Concurrency","High","Integration","SKU-100=45; 2 client test.",["Client 1 và 2 cùng gửi phiếu bán (5 và 3) đồng thời."],"Tồn 37; 2 phiếu; 2 movement.")
tc("TC-CONC-003","RQ-D4, REQ-D4","Concurrency","Critical","Integration","SKU-100 Version=v1.",["Client 1 đổi tên với ExpectedVersion=v1 → OK, v2.","Client 2 đổi tên với ExpectedVersion=v1."],"Client 2 nhận CONFLICT (kèm giá trị hiện tại/đề xuất/version/nguồn); DB không bị ghi đè; có ProductConflict PENDING.")
tc("TC-CONC-004","REQ-SYNC-001","Concurrency","Medium","Integration","Client test đăng ký push.",["Phát event trễ, lặp, out-of-order (qua proxy/test harness)."],"Client bỏ event trùng, phát hiện gap theo sequence và pull delta/snapshot; số liệu cuối đúng.")
tc("TC-CONC-005","RQ-D6, REQ-D6","Concurrency","Critical","Integration","Server có ≥500 SKU; A/B tạo phiếu liên tục.",["Client C test yêu cầu snapshot trong lúc A/B ghi.","So sánh C sau khi bắt kịp event > SnapshotRevision với DB."],"Không bỏ sót event giữa mốc snapshot và lúc nhận push; C khớp DB.")
tc("TC-D4-002","RQ-D4, REQ-D4","Functional","High","Integration/Manual","Có 1 conflict PENDING.",["Chọn 'Giữ giá trị Server' ở 1 lần; 'Áp dụng giá trị của tôi' ở lần khác.","Thử 'Áp dụng' khi version đã đổi tiếp trong lúc mở hộp thoại."],"Trạng thái RESOLVED_SERVER/RESOLVED_LOCAL đúng; resolve có OperationId riêng, idempotent; version đổi tiếp → conflict mới, không ghi đè.")
tc("TC-D6-002","RQ-D6, REQ-D6 (D-OPEN-3)","Functional","High","Integration","Server có phiếu và line đã commit.",["C bootstrap; so sánh danh sách phiếu + lines với DB (verify_d6.sql)."],"Snapshot chứa chi nhánh, sản phẩm, tồn theo chi nhánh, TOÀN BỘ phiếu đã commit và chi tiết; không chứa outbox chưa commit hoặc secret/token.")
# ---- Boundary / policy
tc("TC-BOUND-001","REQ-BIZ-001 (D-OPEN-1)","Boundary","High","Functional","SKU-100=2 (local & server).",["A (Offline) bán 5; sync."],"Phiếu được ghi đúng 1 lần, tồn=-3, response accepted kèm NEGATIVE_STOCK_WARNING, UI hiện cảnh báo rõ; truy vết được bằng InventoryMovement.","Cập nhật theo QUYET_DINH §4 (thay vì 'chặn hoặc cho phép').")
tc("TC-BOUND-002","REQ-BIZ-001 (D-OPEN-1 §4.4)","Boundary","Medium","Functional","SKU-100 tồn tại.",["Bán số lượng 0, âm, SKU không tồn tại, chi nhánh không hợp lệ."],"Từ chối (validation/NACK), không ghi phiếu, không đổi tồn.")
tc("TC-BOUND-003","D-OPEN-1 §4.4","Boundary","Medium","Functional","SKU-100=10.",["Bán 10 (tồn về đúng 0)."],"Không cảnh báo tồn âm (chỉ cảnh báo khi thực sự <0).")
tc("TC-BIZ-001","REQ-BIZ-001","Functional","High","System/Manual","A Online.",["Nhập hàng SKU-100 (+20), bán (−5), xem tồn trên A và B."],"Nhập/bán/xem tồn đúng, đồng bộ lên Server.")
# ---- Security / UI / Regression
tc("TC-SEC-001","Robustness","Security","High","Static/Manual","Có repo + log.",["Grep repo/log tìm password/connection string/token.","Kiểm tra .gitignore và file config mẫu."],"Không có secret trong Git hoặc log.")
tc("TC-SEC-002","D-DB-1 §3.4","Security","High","Static","Có mã client.",["Tìm Npgsql/connection string PostgreSQL trong Client."],"Client không có kết nối/connection string tới Central DB; chỉ giao tiếp qua TCP.")
tc("TC-UI-001","REQ-D1, REQ-D2","UI/Manual","High","Manual","Client chạy.",["Quan sát chỉ báo Online/Offline/Syncing khi nối, ngắt, đồng bộ."],"Trạng thái luôn rõ ràng và đúng.")
tc("TC-REG-001","RQ-D1..RQ-D7","Regression","Critical","System/Manual","Build release candidate trên các máy riêng.",["Chạy lại toàn bộ D1–D7 và các Critical/High từng FAIL."],"Tất cả PASS với evidence, ghi commit hash.")
json.dump(D,open("/dev/null","w"),ensure_ascii=False,indent=1)
out=["# TEST CASES — LAB 6 ĐỀ A: KHO HÀNG NGOẠI TUYẾN\n",
"> Trạng thái duy nhất: `NOT_RUN` / `PASS` / `FAIL` / `BLOCKED`. PASS chỉ khi đã chạy, khớp expected, có evidence và ghi commit/môi trường.",
"> ID giữ ổn định theo bộ test case ban đầu (`TC-D1-001`…); requirement dùng cả mã `RQ-*` (theo prompt QA) và `REQ-*` (theo RTM).",
"> Căn cứ: đề PDF gốc + `QUYET_DINH_KY_THUAT_CHUNG_LAB6_DE_A.md` v1.0 (PostgreSQL 16, tồn âm có cảnh báo, conflict do người dùng chọn, snapshot có lịch sử phiếu).\n"]
c=collections.Counter(d["type"] for d in D)
out.append(f"**Tổng: {len(D)} | PASS 0 | FAIL 0 | BLOCKED 0 | NOT_RUN {len(D)}**\n")
out.append("| Loại | Số TC |\n|---|---|")
for k,v in sorted(c.items()): out.append(f"| {k} | {v} |")
out.append("")
for d in D:
    out.append(f"## {d['id']}\n")
    out.append(f"- **Requirement:** {d['req']}\n- **Type:** {d['type']} | **Priority:** {d['pri']} | **Level:** {d['lvl']}\n- **Precondition/Data:** {d['pre']}")
    out.append("- **Steps:**")
    for i,s in enumerate(d['steps'],1): out.append(f"  {i}. {s}")
    out.append(f"- **Expected:** {d['exp']}\n- **Actual:** _(chưa chạy)_\n- **Status:** `NOT_RUN`\n- **Evidence:** _(chưa có)_  → lưu tại `evidence/{d['id']}/`\n- **Bug ID:** —\n- **Build/commit & môi trường:** _(điền khi chạy)_")
    if d['notes']: out.append(f"- **Ghi chú:** {d['notes']}")
    out.append("")
open("docs/TEST_CASES.md","w").write("\n".join(out))
import csv
with open("docs/test_status.csv","w",newline="",encoding="utf-8") as f:
    w=csv.writer(f); w.writerow(["id","requirement","type","priority","status","evidence","bug","commit","tester","date"])
    for d in D: w.writerow([d["id"],d["req"],d["type"],d["pri"],"NOT_RUN","","","","",""])
print(len(D),dict(c))
