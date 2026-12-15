using System.Text.Json;
using System.Text.Json.Serialization;
namespace Inventory.Client.Protocol;

// Theo docs/INTEGRATION_CONTRACT.md v0.1.0-DRAFT (Thành viên 1).

public sealed class Envelope
{
    public int V { get; set; } = 1;
    public string Type { get; set; } = "";
    public string? Id { get; set; }          // RequestId (client sinh)
    public string? ReplyTo { get; set; }     // CorrelationId (response/error)
    public bool? Ok { get; set; }
    public JsonElement? Payload { get; set; }
    public ErrorInfo? Error { get; set; }

    public static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    public static Envelope Create(string type, string? id, object? payload = null) => new()
    {
        Type = type, Id = id,
        Payload = JsonSerializer.SerializeToElement(payload ?? new { }, Json)
    };

    public T? As<T>() => Payload.HasValue ? Payload.Value.Deserialize<T>(Json) : default;
}

public sealed class ProtocolException : Exception
{
    public string Code { get; }
    public bool Retryable { get; }
    public ProtocolException(ErrorInfo? e) : base(e?.Message ?? e?.Code ?? "error")
    { Code = e?.Code ?? "UNKNOWN"; Retryable = e?.Retryable ?? false; }
}
public sealed class AuthException : Exception { public AuthException(string m) : base(m) { } }

public sealed record ErrorInfo(string Code, string? Message, bool Retryable);
public sealed record ProductState(long ProductId, string Sku, string Name, int StockQty, long StockVersion, long MetaVersion, bool IsActive, string? UpdatedAt);
public sealed record HeartbeatInfo(int ClientPingIntervalMs, int ClientLivenessTimeoutMs, int ServerIdleTimeoutMs);
public sealed record HelloResult(string? SessionId, long BranchId, string? BranchCode, string? ServerTime, string? DataEpoch, long ServerLastSeq, bool NeedsBootstrap, HeartbeatInfo? Heartbeat);
public sealed record ConflictInfo(string ConflictId, string? Status, string? Field, string Sku, long BaseVersion, string? BaseValue, string? LocalValue, string? ServerValue, long ServerVersion, string? ServerUpdatedAt, string? DetectedAt);
public sealed record RejectInfo(string Code, string? Message);
// Outcome: APPLIED | REJECTED | CONFLICT | NOT_PROCESSED
public sealed record OpResult(string OperationId, string Outcome, bool Duplicate, string? DocumentId, List<ProductState>? Products, RejectInfo? Reject, ConflictInfo? Conflict);
public sealed record BatchResult(List<OpResult> Results);
public sealed record Change(long Seq, string Entity, string Op, string? OriginOperationId, JsonElement Data);
public sealed record ChangesEvt(long PrevSeq, long Seq, List<Change> Changes);
public sealed record PullResult(long SinceSeq, long ToSeq, bool HasMore, long ServerLastSeq, string? DataEpoch, List<Change> Changes);
public sealed record SnapBegin(string? DataEpoch, long SnapshotSeq);
public sealed record SnapPage(List<ProductState> Items, long? NextAfterId);
public sealed record ConflictList(List<ConflictInfo> Conflicts);

public static class OpTypes
{
    public const string Sale = "SALE_CREATE", Receipt = "STOCK_RECEIPT", Adjust = "STOCK_ADJUST",
        Create = "PRODUCT_CREATE", Rename = "PRODUCT_RENAME", Resolve = "CONFLICT_RESOLVE";
}
public static class OpStatus { public const string Pending = "PENDING", Sent = "SENT", Rejected = "REJECTED", Conflict = "CONFLICT"; }
public static class Util { public static string Iso() => DateTime.UtcNow.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'"); }
