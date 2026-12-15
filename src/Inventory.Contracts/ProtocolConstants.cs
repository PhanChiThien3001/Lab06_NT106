namespace Inventory.Contracts;

/// <summary>
/// Hằng số giao thức TCP v1 (INTEGRATION_CONTRACT.md v0.2.1-DRAFT).
/// Nguồn chuẩn duy nhất cho Server, Client (TV2) và QA Tests (TV3).
/// </summary>
public static class ProtocolConstants
{
    public const int ProtocolVersion = 1;
    public const int DefaultPort = 5600;
    public const int FrameHeaderBytes = 4;
    public const int HelloTimeoutMs = 5_000;
    public const int MaxFrameBytes = 1_048_576; // 1 MiB

    // Heartbeat & Liveness defaults (ms)
    public const int DefaultClientPingIntervalMs = 1000;
    public const int DefaultClientLivenessTimeoutMs = 3000;
    public const int DefaultServerIdleTimeoutMs = 6000;

    // Limits
    public const int DefaultMaxBatchOps = 50;
    public const int DefaultMaxLinesPerOp = 200;
    public const int DefaultMaxPullLimit = 500;
    public const int DefaultMaxSnapshotPageSize = 500;

    public static class MessageTypes
    {
        public const string SessionHello = "session.hello";
        public const string SessionHelloResult = "session.hello.result";
        public const string SessionBye = "session.bye";

        public const string Ping = "ping";
        public const string Pong = "pong";

        public const string OpSubmit = "op.submit";
        public const string OpSubmitResult = "op.submit.result";
        public const string OpSubmitBatch = "op.submitBatch";
        public const string OpSubmitBatchResult = "op.submitBatch.result";

        public const string SyncPull = "sync.pull";
        public const string SyncPullResult = "sync.pull.result";

        public const string SnapshotBegin = "snapshot.begin";
        public const string SnapshotBeginResult = "snapshot.begin.result";
        public const string SnapshotPage = "snapshot.page";
        public const string SnapshotPageResult = "snapshot.page.result";

        public const string ConflictList = "conflict.list";
        public const string ConflictListResult = "conflict.list.result";

        public const string EvtChanges = "evt.changes";
        public const string EvtServerShutdown = "evt.server.shutdown";

        public const string Error = "error";
    }

    public static class OperationTypes
    {
        public const string SaleCreate = "SALE_CREATE";
        public const string StockReceipt = "STOCK_RECEIPT";
        public const string StockAdjust = "STOCK_ADJUST";
        public const string ProductCreate = "PRODUCT_CREATE";
        public const string ProductRename = "PRODUCT_RENAME";
        public const string ConflictResolve = "CONFLICT_RESOLVE";
    }

    public static class Outcomes
    {
        public const string Applied = "APPLIED";
        public const string Rejected = "REJECTED";
        public const string Conflict = "CONFLICT";
        public const string NotProcessed = "NOT_PROCESSED";
    }

    public static class ConflictDecisions
    {
        // D-OPEN-2 v1: chỉ hỗ trợ 2 lựa chọn, không có CUSTOM
        public const string KeepServer = "KEEP_SERVER";
        public const string KeepLocal = "KEEP_LOCAL";
    }

    public static class EntityTypes
    {
        // D-OPEN-3: Snapshot và Change Feed bao gồm cả PRODUCT và DOCUMENT
        public const string Product = "PRODUCT";
        public const string Document = "DOCUMENT";
    }

    public static class WarningCodes
    {
        // D-OPEN-1: Chuẩn hóa mã cảnh báo tồn âm trên wire
        public const string NegativeStockWarning = "NEGATIVE_STOCK_WARNING";
    }

    public static class ErrorCodes
    {
        public const string FrameInvalid = "FRAME_INVALID";
        public const string BadRequest = "BAD_REQUEST";
        public const string UnknownType = "UNKNOWN_TYPE";
        public const string NotAuthenticated = "NOT_AUTHENTICATED";
        public const string UnsupportedVersion = "UNSUPPORTED_VERSION";
        public const string AuthFailed = "AUTH_FAILED";
        public const string ClientBranchMismatch = "CLIENT_BRANCH_MISMATCH";
        public const string LimitExceeded = "LIMIT_EXCEEDED";
        public const string OperationIdReused = "OPERATION_ID_REUSED";
        public const string ResyncRequired = "RESYNC_REQUIRED";
        public const string DbUnavailable = "DB_UNAVAILABLE";
        public const string Internal = "INTERNAL";
        public const string ServerShuttingDown = "SERVER_SHUTTING_DOWN";
    }

    public static class RejectCodes
    {
        public const string ValidationFailed = "VALIDATION_FAILED";
        public const string UnknownSku = "UNKNOWN_SKU";
        public const string ProductInactive = "PRODUCT_INACTIVE";
        public const string DuplicateSku = "DUPLICATE_SKU";
        public const string DuplicateLine = "DUPLICATE_LINE";
        public const string ConflictNotFound = "CONFLICT_NOT_FOUND";
        public const string ConflictNotOpen = "CONFLICT_NOT_OPEN";
        public const string ConflictForbidden = "CONFLICT_FORBIDDEN";
    }
}
