using Xunit;
namespace Inventory.IntegrationTests;

/// <summary>TC-IDEMP-001, TC-CONC-001, TC-CONC-002, TC-D3 (mức server). DB THẬT (PostgreSQL inventory_test), không in-memory.
/// Yêu cầu: INV_TEST_DB + Server thật + ContractAdapter.ContractVerified=true.</summary>
[Collection("db")]
public class SyncIdempotencyTests
{
    static void Need() { Skip.IfNot(TestEnv.Configured, "BLOCKED: INV_TEST_DB chưa cấu hình"); Skip.IfNot(TestEnv.ServerReachable(), "BLOCKED: Server không truy cập được");
                         Skip.IfNot(ContractAdapter.ContractVerified, "BLOCKED: ContractAdapter chưa khớp INTEGRATION_CONTRACT v1"); }
    static async Task<string?> SendSale(string op, int qty) { using var c = new WireClient(); await c.ConnectAsync(); await c.SendJsonAsync(ContractAdapter.SaleCreate(op, "SKU-100", qty)); return await c.ReadJsonAsync(8000); }

    [SkippableFact] // TC-IDEMP-001
    public async Task Same_operation_id_three_times_applies_once()
    {
        Need(); using var db = TestEnv.OpenTestDb(); DbProbe.ResetSku100(db, 50);
        for (int i = 0; i < 3; i++) Assert.True(ContractAdapter.IsAccepted(await SendSale("OP-IDEMP-001", 2)));
        Assert.Equal(48, DbProbe.Stock(db)); Assert.Equal(1, DbProbe.ReceiptsWithOp(db, "OP-IDEMP-001")); Assert.Equal(1, DbProbe.MovementsWithOp(db, "OP-IDEMP-001"));
    }
    [SkippableFact] // TC-CONC-001
    public async Task Same_operation_id_from_five_connections_applies_once()
    {
        Need(); using var db = TestEnv.OpenTestDb(); DbProbe.ResetSku100(db, 50);
        var rs = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => SendSale("OP-CONC-001", 5)));
        Assert.All(rs, r => Assert.True(ContractAdapter.IsAccepted(r), r));
        Assert.Equal(45, DbProbe.Stock(db)); Assert.Equal(1, DbProbe.ReceiptsWithOp(db, "OP-CONC-001")); Assert.Equal(0, DbProbe.DuplicateOps(db));
    }
    [SkippableFact] // TC-CONC-002 / mức server của D3: 45 - 5 - 3 = 37
    public async Task Two_concurrent_sales_apply_as_deltas_not_snapshots()
    {
        Need(); using var db = TestEnv.OpenTestDb(); DbProbe.ResetSku100(db, 45);
        await Task.WhenAll(SendSale("OP-D3-A", 5), SendSale("OP-D3-B", 3));
        Assert.Equal(37, DbProbe.Stock(db)); Assert.Equal(2, DbProbe.ReceiptsWithOp(db, "OP-D3-A") + DbProbe.ReceiptsWithOp(db, "OP-D3-B"));
    }
    [SkippableFact] // TC-BOUND-001 (D-OPEN-1): tồn âm vẫn commit + cảnh báo
    public async Task Negative_stock_is_accepted_with_warning()
    {
        Need(); using var db = TestEnv.OpenTestDb(); DbProbe.ResetSku100(db, 2);
        var r = await SendSale("OP-NEG-001", 5);
        Assert.True(ContractAdapter.IsAccepted(r)); Assert.Contains("NEGATIVE_STOCK_WARNING", r); Assert.Equal(-3, DbProbe.Stock(db));
    }
    [SkippableFact] // TC-BOUND-002
    public async Task Non_positive_quantity_is_rejected_without_side_effects()
    {
        Need(); using var db = TestEnv.OpenTestDb(); DbProbe.ResetSku100(db, 10);
        foreach (var q in new[] { 0, -1 }) Assert.False(ContractAdapter.IsAccepted(await SendSale($"OP-BAD-{q}", q)));
        Assert.Equal(10, DbProbe.Stock(db)); Assert.Equal(0, DbProbe.ReceiptsWithOp(db, "OP-BAD-0"));
    }
}
[CollectionDefinition("db", DisableParallelization = true)] public class DbCollection { }
