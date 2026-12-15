namespace Inventory.IntegrationTests;

/// <summary>
/// ĐIỂM DUY NHẤT phải khớp với docs/INTEGRATION_CONTRACT.md (QA chưa nhận được file này khi viết).
/// Envelope lấy từ QUYET_DINH_KY_THUAT_CHUNG §7.2. Payload của Sale.Create / heartbeat là GIẢ ĐỊNH -> sửa khi contract v1 được chốt,
/// rồi đổi ContractVerified = true. Khi false, các test cần payload nghiệp vụ sẽ bị SKIP (= BLOCKED, KHÔNG phải PASS).
/// </summary>
public static class ContractAdapter
{
    public const bool ContractVerified = false;   // <-- đổi sang true sau khi review INTEGRATION_CONTRACT.md v1
    public static string Heartbeat(string reqId) =>
        $$"""{"protocolVersion":1,"messageType":"REQUEST","requestId":"{{reqId}}","operationId":null,"type":"Heartbeat","payload":{}}""";
    public static string SaleCreate(string opId, string sku, int qty, string branchId = "BR-A") =>
        $$"""{"protocolVersion":1,"messageType":"REQUEST","requestId":"{{Guid.NewGuid()}}","operationId":"{{opId}}","type":"Sale.Create","payload":{"branchId":"{{branchId}}","lines":[{"sku":"{{sku}}","quantity":{{qty}}}]}}""";
    public static bool IsAccepted(string? resp) => resp != null && resp.Contains("\"status\"") && (resp.Contains("\"OK\"", StringComparison.OrdinalIgnoreCase) || resp.Contains("ACCEPTED", StringComparison.OrdinalIgnoreCase));
}
