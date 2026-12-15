using System.Text.Json;
using Microsoft.Data.Sqlite;
using Inventory.Client.Protocol;
namespace Inventory.Client.Data;

public sealed record OutboxItem(long ClientSeq, string OpId, string Type, string BodyJson, string Status, int Attempts, string? LastError, string CreatedAt, string? Sku, string? DisplayName);
public sealed record ProductRow(string Sku, string ServerName, string Name, int ServerStock, int Pending, long StockVersion, long MetaVersion, bool IsActive, bool NamePending, bool InConflict)
{ public int Display => ServerStock + Pending; }
public sealed record ConflictRow(string ConflictId, string Sku, string? BaseValue, string? LocalValue, string? ServerValue, long ServerVersion, string Status, string? OpId);
public sealed record TicketRow(string DocumentNo, string Kind, string Sku, int Qty, string CreatedAt, string State);
public sealed record QueueCounts(int Pending, int Sent, int Rejected, int Conflict);
public sealed record DocInfo(string DocId, string DocNo, string Kind, string Sku, int Qty);

/// SQLite trên đĩa (WAL, synchronous=FULL): sản phẩm, outbox, phiếu, conflict, con trỏ đồng bộ. Contract §11.1.
public sealed class LocalDb
{
    private readonly string _cs;
    private readonly object _lock = new();

    public LocalDb(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        _cs = new SqliteConnectionStringBuilder { DataSource = path, Pooling = false }.ToString();
        using var c = Open();
        Exec(c, null, @"
CREATE TABLE IF NOT EXISTS products(sku TEXT PRIMARY KEY, product_id INTEGER, name TEXT NOT NULL, stock_qty INTEGER NOT NULL, stock_version INTEGER NOT NULL, meta_version INTEGER NOT NULL, is_active INTEGER NOT NULL, updated_at TEXT);
CREATE TABLE IF NOT EXISTS outbox(client_seq INTEGER PRIMARY KEY, op_id TEXT NOT NULL UNIQUE, type TEXT NOT NULL, sku TEXT, body_json TEXT NOT NULL, display_name TEXT,
  status TEXT NOT NULL, attempts INTEGER NOT NULL DEFAULT 0, last_error TEXT, created_at TEXT NOT NULL, reflected INTEGER NOT NULL DEFAULT 0);
CREATE TABLE IF NOT EXISTS outbox_lines(op_id TEXT NOT NULL, sku TEXT NOT NULL, delta INTEGER NOT NULL);
CREATE TABLE IF NOT EXISTS documents(document_id TEXT PRIMARY KEY, op_id TEXT NOT NULL, document_no TEXT, kind TEXT, sku TEXT, qty INTEGER, created_at TEXT);
CREATE TABLE IF NOT EXISTS conflicts(conflict_id TEXT PRIMARY KEY, sku TEXT, base_value TEXT, local_value TEXT, server_value TEXT, server_version INTEGER, status TEXT, op_id TEXT, detected_at TEXT);
CREATE TABLE IF NOT EXISTS conflict_log(id INTEGER PRIMARY KEY AUTOINCREMENT, at TEXT, conflict_id TEXT, sku TEXT, decision TEXT, note TEXT);
CREATE TABLE IF NOT EXISTS meta(k TEXT PRIMARY KEY, v TEXT);");
    }

    private SqliteConnection Open()
    {
        var c = new SqliteConnection(_cs); c.Open();
        Exec(c, null, "PRAGMA journal_mode=WAL; PRAGMA synchronous=FULL; PRAGMA busy_timeout=5000;");
        return c;
    }
    private static SqliteCommand Cmd(SqliteConnection c, SqliteTransaction? tx, string sql, (string, object?)[] ps)
    {
        var cmd = c.CreateCommand(); cmd.Transaction = tx; cmd.CommandText = sql;
        foreach (var (k, v) in ps) cmd.Parameters.AddWithValue(k, v ?? DBNull.Value);
        return cmd;
    }
    private static int Exec(SqliteConnection c, SqliteTransaction? tx, string sql, params (string, object?)[] ps)
    { using var cmd = Cmd(c, tx, sql, ps); return cmd.ExecuteNonQuery(); }
    private static object? Scalar(SqliteConnection c, SqliteTransaction? tx, string sql, params (string, object?)[] ps)
    { using var cmd = Cmd(c, tx, sql, ps); var r = cmd.ExecuteScalar(); return r is DBNull ? null : r; }
    private static string Now() => Util.Iso();

    // ---------- meta / con trỏ đồng bộ ----------
    public string? GetMeta(string k) { lock (_lock) { using var c = Open(); return Scalar(c, null, "SELECT v FROM meta WHERE k=$k", ("$k", k)) as string; } }
    public void SetMeta(string k, string? v)
    { lock (_lock) { using var c = Open(); SetMetaTx(c, null, k, v); } }
    private static void SetMetaTx(SqliteConnection c, SqliteTransaction? tx, string k, string? v)
        => Exec(c, tx, "INSERT INTO meta(k,v) VALUES($k,$v) ON CONFLICT(k) DO UPDATE SET v=excluded.v", ("$k", k), ("$v", v));

    public string GetOrCreateClientId()
    {
        var id = GetMeta("clientId"); if (id != null) return id;
        id = Guid.NewGuid().ToString(); SetMeta("clientId", id); return id;
    }

    /// null nếu chưa bootstrap xong (=> hello gửi lastSeq null, server yêu cầu bootstrap).
    public long? GetLastSeq()
    {
        if (GetMeta("bootstrapDone") != "1") return null;
        return long.TryParse(GetMeta("lastSeq"), out var n) ? n : null;
    }
    public void SetLastSeq(long seq, string? epoch)
    {
        lock (_lock)
        {
            using var c = Open();
            var cur = Scalar(c, null, "SELECT v FROM meta WHERE k='lastSeq'") as string;
            if (!long.TryParse(cur, out var curN) || seq > curN) SetMetaTx(c, null, "lastSeq", seq.ToString());
            if (epoch != null) SetMetaTx(c, null, "dataEpoch", epoch);
        }
    }
    public void ClearProducts() { lock (_lock) { using var c = Open(); Exec(c, null, "DELETE FROM products"); SetMetaTx(c, null, "bootstrapDone", "0"); } }
    public void CompleteBootstrap(long seq, string? epoch)
    {
        lock (_lock)
        {
            using var c = Open(); using var tx = c.BeginTransaction();
            SetMetaTx(c, tx, "lastSeq", seq.ToString());
            if (epoch != null) SetMetaTx(c, tx, "dataEpoch", epoch);
            SetMetaTx(c, tx, "bootstrapDone", "1");
            tx.Commit();
        }
    }

    // ---------- sản phẩm ----------
    /// Version-guard theo NHÓM (contract §3.4): tồn theo stockVersion, tên/isActive theo metaVersion.
    private static void UpsertProductTx(SqliteConnection c, SqliteTransaction tx, ProductState p)
        => Exec(c, tx, @"INSERT INTO products(sku,product_id,name,stock_qty,stock_version,meta_version,is_active,updated_at) VALUES($s,$pid,$n,$q,$sv,$mv,$a,$u)
 ON CONFLICT(sku) DO UPDATE SET
  product_id=excluded.product_id,
  stock_qty=CASE WHEN excluded.stock_version>products.stock_version THEN excluded.stock_qty ELSE products.stock_qty END,
  stock_version=MAX(products.stock_version,excluded.stock_version),
  name=CASE WHEN excluded.meta_version>products.meta_version THEN excluded.name ELSE products.name END,
  is_active=CASE WHEN excluded.meta_version>products.meta_version THEN excluded.is_active ELSE products.is_active END,
  meta_version=MAX(products.meta_version,excluded.meta_version),
  updated_at=excluded.updated_at",
            ("$s", p.Sku), ("$pid", p.ProductId), ("$n", p.Name), ("$q", p.StockQty), ("$sv", p.StockVersion), ("$mv", p.MetaVersion), ("$a", p.IsActive ? 1 : 0), ("$u", p.UpdatedAt));

    /// originOpId: change này ĐÃ bao gồm op đó => đánh dấu reflected để không cộng đôi (contract §8.1, §11.3).
    public void ApplyProducts(IEnumerable<ProductState>? list, string? originOpId)
    {
        lock (_lock)
        {
            using var c = Open(); using var tx = c.BeginTransaction();
            ApplyProductsTx(c, tx, list, originOpId);
            tx.Commit();
        }
    }
    private static void ApplyProductsTx(SqliteConnection c, SqliteTransaction tx, IEnumerable<ProductState>? list, string? originOpId)
    {
        if (list != null) foreach (var p in list) UpsertProductTx(c, tx, p);
        if (originOpId != null) Exec(c, tx, "UPDATE outbox SET reflected=1 WHERE op_id=$o", ("$o", originOpId));
    }

    /// Hiển thị = tồn server + Σ delta các op CHƯA được server phản ánh.
    public List<ProductRow> GetProducts()
    {
        lock (_lock)
        {
            using var c = Open();
            using var q = Cmd(c, null, @"SELECT p.sku, p.name,
 COALESCE((SELECT o.display_name FROM outbox o WHERE o.type='PRODUCT_RENAME' AND o.sku=p.sku AND o.status IN ('PENDING','SENT') ORDER BY o.client_seq DESC LIMIT 1), p.name),
 p.stock_qty,
 COALESCE((SELECT SUM(l.delta) FROM outbox_lines l JOIN outbox o ON o.op_id=l.op_id WHERE l.sku=p.sku AND o.status IN ('PENDING','SENT') AND o.reflected=0),0),
 p.stock_version, p.meta_version, p.is_active,
 EXISTS(SELECT 1 FROM outbox o WHERE o.type='PRODUCT_RENAME' AND o.sku=p.sku AND o.status IN ('PENDING','SENT')),
 EXISTS(SELECT 1 FROM conflicts k WHERE k.sku=p.sku AND k.status='OPEN')
 FROM products p ORDER BY p.sku", Array.Empty<(string, object?)>());
            var l = new List<ProductRow>(); using var r = q.ExecuteReader();
            while (r.Read()) l.Add(new(r.GetString(0), r.GetString(1), r.GetString(2), r.GetInt32(3), r.GetInt32(4), r.GetInt64(5), r.GetInt64(6), r.GetInt32(7) == 1, r.GetInt32(8) == 1, r.GetInt32(9) == 1));
            return l;
        }
    }

    /// (tên server, metaVersion) làm baseValue/baseVersion khi đổi tên.
    public (string Name, long MetaVersion)? GetBase(string sku)
    {
        lock (_lock)
        {
            using var c = Open();
            using var q = Cmd(c, null, "SELECT name, meta_version FROM products WHERE sku=$s", new (string, object?)[] { ("$s", sku) });
            using var r = q.ExecuteReader();
            return r.Read() ? (r.GetString(0), r.GetInt64(1)) : null;
        }
    }

    // ---------- outbox ----------
    public long ReserveSeq()
    {
        lock (_lock)
        {
            using var c = Open(); using var tx = c.BeginTransaction();
            var cur = long.TryParse(Scalar(c, tx, "SELECT v FROM meta WHERE k='clientSeq'") as string, out var n) ? n : 0;
            SetMetaTx(c, tx, "clientSeq", (cur + 1).ToString()); tx.Commit();
            return cur + 1;
        }
    }

    /// Phiếu + outbox (+ dòng delta) ghi trong CÙNG MỘT transaction, commit xuống đĩa rồi mới gửi.
    public void CreateOp(long seq, string opId, string type, string? sku, string bodyJson, string? displayName, List<(string sku, int delta)>? lines, DocInfo? doc)
    {
        lock (_lock)
        {
            using var c = Open(); using var tx = c.BeginTransaction();
            var now = Now();
            Exec(c, tx, "INSERT INTO outbox(client_seq,op_id,type,sku,body_json,display_name,status,created_at) VALUES($q,$o,$t,$s,$b,$d,'PENDING',$c)",
                ("$q", seq), ("$o", opId), ("$t", type), ("$s", sku), ("$b", bodyJson), ("$d", displayName), ("$c", now));
            if (lines != null) foreach (var (ls, d) in lines) Exec(c, tx, "INSERT INTO outbox_lines VALUES($o,$s,$d)", ("$o", opId), ("$s", ls), ("$d", d));
            if (doc != null) Exec(c, tx, "INSERT INTO documents VALUES($i,$o,$n,$k,$s,$q,$c)", ("$i", doc.DocId), ("$o", opId), ("$n", doc.DocNo), ("$k", doc.Kind), ("$s", doc.Sku), ("$q", doc.Qty), ("$c", now));
            tx.Commit();
        }
    }

    public List<OutboxItem> TakePending(int max)
    {
        lock (_lock)
        {
            using var c = Open(); using var tx = c.BeginTransaction();
            var items = ReadOps(c, tx, "WHERE status='PENDING' ORDER BY client_seq LIMIT " + max);
            foreach (var i in items) Exec(c, tx, "UPDATE outbox SET status='SENT', attempts=attempts+1 WHERE op_id=$o", ("$o", i.OpId));
            tx.Commit();
            return items;
        }
    }
    public void ResetSent() { lock (_lock) { using var c = Open(); Exec(c, null, "UPDATE outbox SET status='PENDING' WHERE status='SENT'"); } }
    public void SetStatus(string opId, string status, string? err)
    { lock (_lock) { using var c = Open(); Exec(c, null, "UPDATE outbox SET status=$s, last_error=$e WHERE op_id=$o", ("$s", status), ("$e", err), ("$o", opId)); } }
    public OutboxItem? GetOp(string opId) { lock (_lock) { using var c = Open(); return ReadOps(c, null, "WHERE op_id=$o", ("$o", opId)).FirstOrDefault(); } }

    private static List<OutboxItem> ReadOps(SqliteConnection c, SqliteTransaction? tx, string where, params (string, object?)[] ps)
    {
        using var q = Cmd(c, tx, "SELECT client_seq,op_id,type,body_json,status,attempts,last_error,created_at,sku,display_name FROM outbox " + where, ps);
        var l = new List<OutboxItem>(); using var r = q.ExecuteReader();
        while (r.Read()) l.Add(new(r.GetInt64(0), r.GetString(1), r.GetString(2), r.GetString(3), r.GetString(4), r.GetInt32(5),
            r.IsDBNull(6) ? null : r.GetString(6), r.GetString(7), r.IsDBNull(8) ? null : r.GetString(8), r.IsDBNull(9) ? null : r.GetString(9)));
        return l;
    }
    private static void DeleteOpTx(SqliteConnection c, SqliteTransaction tx, string opId)
    {
        Exec(c, tx, "DELETE FROM outbox WHERE op_id=$o", ("$o", opId));
        Exec(c, tx, "DELETE FROM outbox_lines WHERE op_id=$o", ("$o", opId));
    }

    /// Xử lý kết quả server cho 1 op, trong 1 transaction cục bộ: áp products[] + xóa/đổi trạng thái op.
    /// Chỉ xóa khỏi outbox khi APPLIED (kể cả duplicate:true). REJECTED/CONFLICT giữ lại cho người dùng thấy.
    public ConflictRow? ApplyOutcome(OpResult r)
    {
        lock (_lock)
        {
            using var c = Open(); using var tx = c.BeginTransaction();
            var op = ReadOps(c, tx, "WHERE op_id=$o", ("$o", r.OperationId)).FirstOrDefault();
            if (op == null) { tx.Commit(); return null; }
            ApplyProductsTx(c, tx, r.Products, null);
            ConflictRow? raised = null;
            switch (r.Outcome)
            {
                case "APPLIED":
                    DeleteOpTx(c, tx, op.OpId);
                    if (op.Type == OpTypes.Resolve) SetConflictStatusTx(c, tx, ConflictIdOf(op), "RESOLVED");
                    break;
                case "REJECTED":
                    Exec(c, tx, "UPDATE outbox SET status='REJECTED', last_error=$e WHERE op_id=$o", ("$e", $"{r.Reject?.Code}: {r.Reject?.Message}"), ("$o", op.OpId));
                    if (op.Type == OpTypes.Resolve && r.Reject?.Code is "CONFLICT_NOT_OPEN" or "CONFLICT_NOT_FOUND") SetConflictStatusTx(c, tx, ConflictIdOf(op), "RESOLVED");
                    break;
                case "CONFLICT":
                    if (r.Conflict != null) { UpsertConflictTx(c, tx, r.Conflict, op.Type == OpTypes.Rename ? op.OpId : null, true); raised = GetConflictTx(c, tx, r.Conflict.ConflictId); }
                    if (op.Type == OpTypes.Rename) Exec(c, tx, "UPDATE outbox SET status='CONFLICT' WHERE op_id=$o", ("$o", op.OpId));
                    else DeleteOpTx(c, tx, op.OpId);   // CONFLICT_RESOLVE bị làm mới: người dùng chọn lại
                    break;
                default: break;   // NOT_PROCESSED: giữ SENT, ResetSent sẽ đưa về PENDING
            }
            tx.Commit();
            return raised;
        }
    }
    private static string ConflictIdOf(OutboxItem op)
    {
        using var d = JsonDocument.Parse(op.BodyJson);
        return d.RootElement.GetProperty("conflictId").GetString() ?? "";
    }

    // ---------- conflict ----------
    private static void UpsertConflictTx(SqliteConnection c, SqliteTransaction tx, ConflictInfo k, string? opId, bool force)
        => Exec(c, tx, @"INSERT INTO conflicts(conflict_id,sku,base_value,local_value,server_value,server_version,status,op_id,detected_at) VALUES($i,$s,$b,$l,$v,$sv,'OPEN',$o,$d)
 ON CONFLICT(conflict_id) DO UPDATE SET server_value=excluded.server_value, server_version=excluded.server_version, op_id=COALESCE(excluded.op_id,conflicts.op_id),
   status=CASE WHEN $f=1 THEN 'OPEN' ELSE conflicts.status END
 WHERE conflicts.status<>'SUBMITTED' OR $f=1",
            ("$i", k.ConflictId), ("$s", k.Sku), ("$b", k.BaseValue), ("$l", k.LocalValue), ("$v", k.ServerValue), ("$sv", k.ServerVersion), ("$o", opId), ("$d", k.DetectedAt ?? Now()), ("$f", force ? 1 : 0));
    private static void SetConflictStatusTx(SqliteConnection c, SqliteTransaction tx, string id, string st)
        => Exec(c, tx, "UPDATE conflicts SET status=$s WHERE conflict_id=$i", ("$s", st), ("$i", id));
    private static ConflictRow? GetConflictTx(SqliteConnection c, SqliteTransaction? tx, string id)
        => ReadConflicts(c, tx, "WHERE conflict_id=$i", ("$i", id)).FirstOrDefault();
    private static List<ConflictRow> ReadConflicts(SqliteConnection c, SqliteTransaction? tx, string where, params (string, object?)[] ps)
    {
        using var q = Cmd(c, tx, "SELECT conflict_id,sku,base_value,local_value,server_value,server_version,status,op_id FROM conflicts " + where, ps);
        var l = new List<ConflictRow>(); using var r = q.ExecuteReader();
        while (r.Read()) l.Add(new(r.GetString(0), r.GetString(1), r.IsDBNull(2) ? null : r.GetString(2), r.IsDBNull(3) ? null : r.GetString(3), r.IsDBNull(4) ? null : r.GetString(4), r.GetInt64(5), r.GetString(6), r.IsDBNull(7) ? null : r.GetString(7)));
        return l;
    }
    public List<ConflictRow> GetOpenConflicts() { lock (_lock) { using var c = Open(); return ReadConflicts(c, null, "WHERE status='OPEN' ORDER BY detected_at"); } }

    /// Khôi phục conflict còn mở từ server (conflict.list) sau khi khởi động lại (contract §7.5).
    public void MergeServerConflicts(IEnumerable<ConflictInfo> list)
    {
        lock (_lock)
        {
            using var c = Open(); using var tx = c.BeginTransaction();
            foreach (var k in list.Where(k => k.Status == null || k.Status == "OPEN")) UpsertConflictTx(c, tx, k, null, false);
            tx.Commit();
        }
    }

    /// Người dùng chọn: tạo op CONFLICT_RESOLVE mới (operationId mới, idempotent + có audit); bỏ op đổi tên cũ.
    public void ResolveConflict(string conflictId, string decision, string? customName)
    {
        lock (_lock)
        {
            using var c = Open(); using var tx = c.BeginTransaction();
            var k = GetConflictTx(c, tx, conflictId); if (k == null || k.Status != "OPEN") { tx.Commit(); return; }
            var cur = long.TryParse(Scalar(c, tx, "SELECT v FROM meta WHERE k='clientSeq'") as string, out var n) ? n : 0;
            SetMetaTx(c, tx, "clientSeq", (cur + 1).ToString());
            var body = JsonSerializer.Serialize(new { conflictId, decision, customName, baseVersion = k.ServerVersion }, Envelope.Json);
            Exec(c, tx, "INSERT INTO outbox(client_seq,op_id,type,sku,body_json,status,created_at) VALUES($q,$o,'CONFLICT_RESOLVE',$s,$b,'PENDING',$c)",
                ("$q", cur + 1), ("$o", Guid.NewGuid().ToString()), ("$s", k.Sku), ("$b", body), ("$c", Now()));
            if (k.OpId != null) DeleteOpTx(c, tx, k.OpId);
            SetConflictStatusTx(c, tx, conflictId, "SUBMITTED");
            Exec(c, tx, "INSERT INTO conflict_log(at,conflict_id,sku,decision,note) VALUES($a,$i,$s,$d,$n)",
                ("$a", Now()), ("$i", conflictId), ("$s", k.Sku), ("$d", decision), ("$n", $"mine='{k.LocalValue}' server='{k.ServerValue}' custom='{customName}'"));
            tx.Commit();
        }
    }

    // ---------- hiển thị ----------
    public QueueCounts Counts()
    {
        lock (_lock)
        {
            using var c = Open();
            int N(string sql) => Convert.ToInt32(Scalar(c, null, sql));
            return new(N("SELECT COUNT(*) FROM outbox WHERE status='PENDING'"), N("SELECT COUNT(*) FROM outbox WHERE status='SENT'"),
                       N("SELECT COUNT(*) FROM outbox WHERE status='REJECTED'"), N("SELECT COUNT(*) FROM conflicts WHERE status='OPEN'"));
        }
    }

    public List<TicketRow> GetTickets()
    {
        lock (_lock)
        {
            using var c = Open();
            using var q = Cmd(c, null, @"SELECT d.document_no,d.kind,d.sku,d.qty,d.created_at,
 CASE WHEN o.op_id IS NULL THEN 'Đã đồng bộ' WHEN o.status='REJECTED' THEN 'BỊ TỪ CHỐI: '||COALESCE(o.last_error,'') ELSE o.status END
 FROM documents d LEFT JOIN outbox o ON o.op_id=d.op_id ORDER BY d.rowid DESC", Array.Empty<(string, object?)>());
            var l = new List<TicketRow>(); using var r = q.ExecuteReader();
            while (r.Read()) l.Add(new(r.GetString(0), r.GetString(1), r.GetString(2), r.GetInt32(3), r.GetString(4), r.GetString(5)));
            return l;
        }
    }
}
