namespace Inventory.UnitTests;

/// <summary>Nối test với code production (do QA/owner điền sau khi có project). Để null => test SKIP (= BLOCKED, không phải PASS).
/// Test double chỉ dùng ở unit test; chứng minh "DB thật" nằm ở Inventory.IntegrationTests.</summary>
public static class ProductionBindings
{
    /// <summary>Tách frame từ chuỗi chunk byte: trả danh sách payload JSON theo thứ tự. Ném lỗi nếu length > maxPayload.</summary>
    public static Func<IEnumerable<byte[]>, int, IReadOnlyList<string>>? DecodeFrames = null;
    /// <summary>Đóng gói JSON thành frame.</summary>
    public static Func<string, byte[]>? EncodeFrame = null;
    /// <summary>Áp dụng danh sách delta lên tồn ban đầu.</summary>
    public static Func<long, IEnumerable<long>, long>? ApplyDeltas = null;
    /// <summary>Trình xử lý idempotent: (operationId, delta) => true nếu áp dụng; false nếu trùng.</summary>
    public static Func<Func<string, long, bool>>? NewIdempotentApplier = null;
}
