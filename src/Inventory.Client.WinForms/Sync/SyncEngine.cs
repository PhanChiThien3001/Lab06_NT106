using System.Collections.Concurrent;
using System.Text.Json;
using Inventory.Client.Data;
using Inventory.Client.Net;
using Inventory.Client.Protocol;
namespace Inventory.Client.Sync;

public enum ConnState { Offline, Connecting, Syncing, Online }

/// Vòng đời (contract §11.2): OFFLINE -> (connect + hello) -> SYNCING (pull/bootstrap + xả outbox) -> ONLINE.
public sealed class SyncEngine
{
    private readonly LocalDb _db;
    private readonly ConcurrentDictionary<string, TaskCompletionSource<Envelope>> _waiters = new();
    private readonly SemaphoreSlim _signal = new(0, int.MaxValue), _reconf = new(0, int.MaxValue);
    private CancellationTokenSource? _cts, _sessionCts;
    private long _lastRx, _reqCounter;
    private int _backoffMs = 500, _pingMs = 1000, _liveMs = 3000;
    private volatile bool _pullNeeded, _bootstrapping, _halt;

    public string Host { get; private set; }
    public int Port { get; private set; }
    public string Username { get; private set; }
    public string Password { get; private set; }
    public string ClientId { get; }
    public string BranchCode => _db.GetMeta("branchCode") ?? "LOCAL";
    public ConnState State { get; private set; } = ConnState.Offline;

    public event Action<ConnState>? StateChanged;
    public event Action? ProductsChanged;
    public event Action? QueueChanged;
    public event Action<string>? Log;
    public event Action? ConflictRaised;
    public event Action<string>? AuthFailed;

    public SyncEngine(LocalDb db)
    {
        _db = db; ClientId = db.GetOrCreateClientId();
        Host = db.GetMeta("host") ?? "127.0.0.1";
        Port = int.TryParse(db.GetMeta("port"), out var p) ? p : 5600;
        Username = db.GetMeta("user") ?? "branch.a";
        Password = db.GetMeta("pass") ?? "demo-password";   // lab: lưu cục bộ để tự kết nối lại sau khi mở app
    }

    public void Start() { _cts = new(); _ = Task.Run(() => RunAsync(_cts.Token)); }
    public void Stop() { _cts?.Cancel(); }
    public void Kick() { _signal.Release(); }
    public void Connect(string host, int port, string user, string pass)
    {
        Host = host; Port = port; Username = user; Password = pass;
        _db.SetMeta("host", host); _db.SetMeta("port", port.ToString()); _db.SetMeta("user", user); _db.SetMeta("pass", pass);
        _backoffMs = 500; _halt = false; _reconf.Release();
        try { _sessionCts?.Cancel(); } catch (ObjectDisposedException) { }
    }

    private void SetState(ConnState s) { if (State == s) return; State = s; StateChanged?.Invoke(s); }
    private void L(string m) => Log?.Invoke($"{DateTime.Now:HH:mm:ss.fff} {m}");
    private string NextId() => "c-" + Interlocked.Increment(ref _reqCounter);

    // =========== API cho UI: luôn ghi local (đĩa) trước, rồi mới báo engine gửi ===========
    private string DocNo(long seq) => $"{BranchCode}-{DateTime.Now:yyyyMMdd}-{seq:D4}";
    private void Done() { ProductsChanged?.Invoke(); QueueChanged?.Invoke(); Kick(); }

    private void Doc(string type, string kind, string sku, int qty, int delta, string? reason = null)
    {
        var seq = _db.ReserveSeq(); var opId = Guid.NewGuid().ToString(); var docId = Guid.NewGuid().ToString(); var no = DocNo(seq);
        object body = type == OpTypes.Adjust
            ? (object)new { documentId = docId, documentNo = no, reason, lines = new[] { new { sku, quantityDelta = delta } } }
            : new { documentId = docId, documentNo = no, lines = new[] { new { sku, quantity = qty } } };
        _db.CreateOp(seq, opId, type, sku, JsonSerializer.Serialize(body, Envelope.Json), null, new() { (sku, delta) }, new DocInfo(docId, no, kind, sku, Math.Abs(delta)));
        Done();
    }
    public void Sell(string sku, int qty) => Doc(OpTypes.Sale, "Bán", sku, qty, -qty);
    public void Receive(string sku, int qty) => Doc(OpTypes.Receipt, "Nhập", sku, qty, qty);
    /// Gửi DELTA = tồn mới - tồn đang hiển thị (không bao giờ gửi tồn tuyệt đối).
    public void AdjustTo(string sku, int shownStock, int target, string reason)
    { if (target != shownStock) Doc(OpTypes.Adjust, "Điều chỉnh", sku, 0, target - shownStock, reason); }

    public void Rename(string sku, string newName)
    {
        var b = _db.GetBase(sku); if (b == null) return;
        var seq = _db.ReserveSeq();
        var body = JsonSerializer.Serialize(new { sku, newName, baseVersion = b.Value.MetaVersion, baseValue = b.Value.Name }, Envelope.Json);
        _db.CreateOp(seq, Guid.NewGuid().ToString(), OpTypes.Rename, sku, body, newName, null, null);
        Done();
    }
    public void CreateProduct(string sku, string name)
    {
        var seq = _db.ReserveSeq();
        _db.CreateOp(seq, Guid.NewGuid().ToString(), OpTypes.Create, sku, JsonSerializer.Serialize(new { sku, name }, Envelope.Json), null, null, null);
        Done();
    }
    /// decision: KEEP_SERVER | KEEP_LOCAL | CUSTOM
    public void ResolveConflict(string conflictId, string decision, string? customName)
    {
        _db.ResolveConflict(conflictId, decision, customName);
        L($"[AUDIT] Giải quyết conflict {conflictId[..8]}: {decision} {customName}");
        Done();
    }

    // =========== vòng đời kết nối ===========
    private async Task RunAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            if (_halt) { SetState(ConnState.Offline); try { await _reconf.WaitAsync(ct); } catch { break; } continue; }
            SetState(ConnState.Connecting);
            try { await RunSessionAsync(ct); }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { break; }
            catch (AuthException ex) { L("Đăng nhập thất bại: " + ex.Message); _halt = true; AuthFailed?.Invoke(ex.Message); }
            catch (Exception ex) { L("Mất kết nối: " + ex.Message); }
            _db.ResetSent();                       // op đang gửi dở -> PENDING, gửi lại CÙNG operationId
            SetState(ConnState.Offline); QueueChanged?.Invoke();
            if (_halt) continue;
            var d = (int)(_backoffMs * (0.8 + Random.Shared.NextDouble() * 0.4));   // 500ms→1s→2s→3s, jitter ±20%
            try { await Task.Delay(d, ct); } catch { break; }
            _backoffMs = Math.Min(_backoffMs * 2, 3000);
        }
    }

    private async Task RunSessionAsync(CancellationToken ct)
    {
        using var tr = new TcpTransport();
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        _sessionCts = cts; var tk = cts.Token;
        try
        {
            await tr.ConnectAsync(Host, Port, TimeSpan.FromSeconds(2), tk);
            _lastRx = Environment.TickCount64;
            var recv = Task.Run(() => ReceiveLoop(tr, tk));
            var main = Task.Run(() => SessionMain(tr, tk));
            var first = await Task.WhenAny(recv, main);
            cts.Cancel();
            try { await Task.WhenAll(recv, main); } catch { }
            if (main.IsFaulted && main.Exception?.InnerException is AuthException ae) throw ae;   // server đóng socket ngay sau AUTH_FAILED: ưu tiên báo lỗi đăng nhập
            await first;                           // ném lại lỗi gốc
            if (!ct.IsCancellationRequested) throw new IOException("Phiên kết nối kết thúc");
        }
        finally
        {
            foreach (var w in _waiters.Values) w.TrySetCanceled();
            _waiters.Clear();
        }
    }

    private async Task SessionMain(TcpTransport tr, CancellationToken tk)
    {
        var hello = await HelloAsync(tr, tk);
        _backoffMs = 500;
        var hb = Task.Run(() => HeartbeatLoop(tr, tk));
        var work = Task.Run(() => WorkLoop(tr, hello, tk));
        var t = await Task.WhenAny(hb, work);
        await t;
    }

    private async Task<HelloResult> HelloAsync(TcpTransport tr, CancellationToken tk)
    {
        Envelope e;
        try
        {
            e = await RequestAsync(tr, "session.hello", new
            {
                protocolVersion = 1, clientId = ClientId, username = Username, password = Password,
                deviceName = Environment.MachineName, appVersion = "0.1.0",
                lastSeq = _db.GetLastSeq(), dataEpoch = _db.GetMeta("dataEpoch")
            }, tk);
        }
        catch (ProtocolException ex) when (ex.Code is "AUTH_FAILED" or "CLIENT_BRANCH_MISMATCH" or "UNSUPPORTED_VERSION")
        { throw new AuthException($"{ex.Code}: {ex.Message}"); }
        var h = e.As<HelloResult>() ?? throw new InvalidDataException("hello rỗng");
        if (h.Heartbeat != null) { _pingMs = Math.Max(200, h.Heartbeat.ClientPingIntervalMs); _liveMs = Math.Max(1000, h.Heartbeat.ClientLivenessTimeoutMs); }
        if (h.BranchCode != null) _db.SetMeta("branchCode", h.BranchCode);
        L($"Đăng nhập OK, chi nhánh {h.BranchCode}, needsBootstrap={h.NeedsBootstrap}");
        return h;
    }

    // Contract §5.3: mọi frame nhận được reset đồng hồ liveness; quá _liveMs => Offline.
    private async Task HeartbeatLoop(TcpTransport tr, CancellationToken tk)
    {
        while (!tk.IsCancellationRequested)
        {
            await Task.Delay(_pingMs, tk);
            if (Environment.TickCount64 - _lastRx > _liveMs) throw new TimeoutException("Heartbeat timeout (không nhận frame nào)");
            await tr.SendAsync(Envelope.Create("ping", NextId(), new { clientTime = Util.Iso() }), tk);
        }
    }

    private async Task ReceiveLoop(TcpTransport tr, CancellationToken tk)
    {
        while (!tk.IsCancellationRequested)
        {
            var e = await tr.ReadAsync(tk);
            _lastRx = Environment.TickCount64;
            if (e.Type == "evt.server.shutdown") throw new IOException("Server sắp tắt");
            try { Dispatch(e); } catch (Exception ex) { L($"Lỗi xử lý {e.Type}: {ex.Message}"); }
        }
    }

    private void Dispatch(Envelope e)
    {
        if (e.Type == "pong")
        {
            if (e.Payload is JsonElement pl && pl.TryGetProperty("serverLastSeq", out var v) && v.TryGetInt64(out var sl))
            { var last = _db.GetLastSeq(); if (!_bootstrapping && last != null && sl > last) { _pullNeeded = true; Kick(); } }
            return;
        }
        if (e.ReplyTo != null) { if (_waiters.TryGetValue(e.ReplyTo, out var w)) w.TrySetResult(e); return; }   // result trễ/trùng: bỏ qua
        if (e.Type == "evt.changes") { if (e.As<ChangesEvt>() is { } ev) HandleChanges(ev); return; }
        if (e.Type == "error") L($"Server báo lỗi: {e.Error?.Code} {e.Error?.Message}");
        // type lạ: bỏ qua (tương thích ngược)
    }

    // Contract §8.1
    private void HandleChanges(ChangesEvt ev)
    {
        var last = _db.GetLastSeq();
        if (_bootstrapping || last == null) { ApplyChanges(ev.Changes); return; }   // version-guard bảo vệ; con trỏ do bootstrap đặt
        if (ev.PrevSeq > last) { _pullNeeded = true; Kick(); return; }              // thủng số: không áp, đi pull
        ApplyChanges(ev.Changes.Where(c => c.Seq > last).ToList());
        _db.SetLastSeq(ev.Seq, null);
    }

    private void ApplyChanges(IEnumerable<Change> changes)
    {
        foreach (var c in changes)
        {
            if (c.Entity != "PRODUCT" || c.Op != "UPSERT") continue;                 // entity lạ: bỏ qua
            var p = c.Data.Deserialize<ProductState>(Envelope.Json);
            if (p != null) _db.ApplyProducts(new[] { p }, c.OriginOperationId);
        }
        ProductsChanged?.Invoke(); QueueChanged?.Invoke();
    }

    private async Task WorkLoop(TcpTransport tr, HelloResult hello, CancellationToken tk)
    {
        SetState(ConnState.Syncing);
        if (hello.NeedsBootstrap || _db.GetLastSeq() == null) await BootstrapAsync(tr, tk); else await PullAsync(tr, tk);
        try { var cl = (await RequestAsync(tr, "conflict.list", new { status = "OPEN" }, tk)).As<ConflictList>(); if (cl != null) { _db.MergeServerConflicts(cl.Conflicts); } }
        catch (ProtocolException ex) { L("conflict.list lỗi: " + ex.Code); }
        if (_db.GetOpenConflicts().Count > 0) ConflictRaised?.Invoke();

        while (!tk.IsCancellationRequested)
        {
            if (_pullNeeded) { _pullNeeded = false; SetState(ConnState.Syncing); await PullAsync(tr, tk); }
            if (await FlushOutboxAsync(tr, tk)) continue;
            SetState(ConnState.Online); QueueChanged?.Invoke();
            await _signal.WaitAsync(1000, tk);
        }
    }

    // Contract §8.2
    private async Task PullAsync(TcpTransport tr, CancellationToken tk)
    {
        while (true)
        {
            var since = _db.GetLastSeq(); if (since == null) { await BootstrapAsync(tr, tk); return; }
            PullResult pr;
            try { pr = (await RequestAsync(tr, "sync.pull", new { sinceSeq = since.Value, limit = 500 }, tk)).As<PullResult>()!; }
            catch (ProtocolException ex) when (ex.Code == "RESYNC_REQUIRED") { await BootstrapAsync(tr, tk); return; }
            ApplyChanges(pr.Changes);
            _db.SetLastSeq(pr.ToSeq, pr.DataEpoch);
            if (!pr.HasMore) break;
        }
    }

    // Contract §8.3 (D6): snapshot phân trang -> pull từ snapshotSeq. KHÔNG đụng outbox.
    private async Task BootstrapAsync(TcpTransport tr, CancellationToken tk)
    {
        _bootstrapping = true;
        try
        {
            L("Bootstrap: tải toàn bộ dữ liệu…");
            _db.ClearProducts(); ProductsChanged?.Invoke();
            var b = (await RequestAsync(tr, "snapshot.begin", new { entities = new[] { "PRODUCT" } }, tk)).As<SnapBegin>()!;
            long after = 0;
            while (true)
            {
                var pg = (await RequestAsync(tr, "snapshot.page", new { entity = "PRODUCT", afterId = after, limit = 500 }, tk)).As<SnapPage>()!;
                _db.ApplyProducts(pg.Items, null); ProductsChanged?.Invoke();
                if (pg.NextAfterId == null) break;
                after = pg.NextAfterId.Value;
            }
            long since = b.SnapshotSeq; long toSeq = since; string? epoch = b.DataEpoch;
            while (true)
            {
                var pr = (await RequestAsync(tr, "sync.pull", new { sinceSeq = since, limit = 500 }, tk)).As<PullResult>()!;
                ApplyChanges(pr.Changes);
                since = pr.ToSeq; toSeq = pr.ToSeq; epoch = pr.DataEpoch ?? epoch;
                if (!pr.HasMore) break;
            }
            _db.CompleteBootstrap(toSeq, epoch);
            L($"Bootstrap xong, seq={toSeq}");
        }
        finally { _bootstrapping = false; }
    }

    // Contract §6.6 + §11.1: gửi từng đợt tối đa 50, chờ result rồi mới gửi đợt tiếp.
    private async Task<bool> FlushOutboxAsync(TcpTransport tr, CancellationToken tk)
    {
        var items = _db.TakePending(50);
        if (items.Count == 0) return false;
        SetState(ConnState.Syncing); QueueChanged?.Invoke();
        var ops = items.Select(i => new
        {
            operationId = i.OpId, type = i.Type, clientSeq = i.ClientSeq, createdAtClient = i.CreatedAt,
            body = JsonSerializer.Deserialize<JsonElement>(i.BodyJson)
        }).ToList();
        Envelope resp;
        try { resp = await RequestAsync(tr, "op.submitBatch", new { operations = ops }, tk, 10000); }
        catch (ProtocolException ex)
        {
            if (ex.Retryable) { _db.ResetSent(); L($"Lỗi tạm thời {ex.Code}, thử lại sau"); await Task.Delay(1000, tk); return true; }
            foreach (var i in items) _db.SetStatus(i.OpId, OpStatus.Rejected, $"{ex.Code}: {ex.Message}");
            L($"[REJECTED] batch: {ex.Code} {ex.Message}"); QueueChanged?.Invoke(); return true;
        }
        bool notProcessed = false, raised = false;
        foreach (var r in resp.As<BatchResult>()?.Results ?? new())
        {
            if (r.Outcome == "NOT_PROCESSED") { notProcessed = true; continue; }
            var c = _db.ApplyOutcome(r);
            L($"{r.Outcome}{(r.Duplicate ? " (duplicate)" : "")} {r.OperationId[..8]} {r.Reject?.Code}");
            if (c != null) raised = true;
        }
        _db.ResetSent();                            // op nào chưa có result -> PENDING
        ProductsChanged?.Invoke(); QueueChanged?.Invoke();
        if (raised) ConflictRaised?.Invoke();
        if (notProcessed) await Task.Delay(1000, tk);
        return true;
    }

    // =========== request/response theo id ↔ replyTo ===========
    private async Task<Envelope> RequestAsync(TcpTransport tr, string type, object? payload, CancellationToken ct, int timeoutMs = 5000)
    {
        var id = NextId();
        var w = new TaskCompletionSource<Envelope>(TaskCreationOptions.RunContinuationsAsynchronously);
        _waiters[id] = w;
        using var dcts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        try
        {
            await tr.SendAsync(Envelope.Create(type, id, payload), ct);
            var done = await Task.WhenAny(w.Task, Task.Delay(timeoutMs, dcts.Token));
            if (done != w.Task) { ct.ThrowIfCancellationRequested(); throw new TimeoutException($"Chờ {type} quá hạn"); }
            var e = await w.Task;
            if (e.Type == "error") throw new ProtocolException(e.Error);
            return e;
        }
        finally { dcts.Cancel(); _waiters.TryRemove(id, out _); }
    }
}
