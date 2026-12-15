using Xunit;
namespace Inventory.IntegrationTests;

/// <summary>TC-NET-001, TC-NET-002, TC-NET-004, TC-NET-005. Cần Server thật đang chạy (INV_SERVER_HOST/PORT).</summary>
public class ProtocolRobustnessTests
{
    static void NeedServer() => Skip.IfNot(TestEnv.ServerReachable(), $"BLOCKED: Server không truy cập được {TestEnv.Host}:{TestEnv.Port}");
    static async Task AssertServerStillServesAsync()
    {
        using var ok = new WireClient(); await ok.ConnectAsync();   // client hợp lệ khác vẫn nối được
        if (ContractAdapter.ContractVerified)
        { await ok.SendJsonAsync(ContractAdapter.Heartbeat("alive-check")); Assert.NotNull(await ok.ReadJsonAsync()); }
    }

    [SkippableFact] // TC-NET-002
    public async Task Oversize_length_header_closes_connection_and_server_survives()
    {
        NeedServer();
        using var bad = new WireClient(); await bad.ConnectAsync();
        await bad.SendRawAsync(new byte[] { 0xFF, 0xFF, 0xFF, 0xFF, 0x7B });        // length ~4 GiB > 1 MiB
        Assert.True(await bad.ClosedByPeerAsync(), "Server phải đóng kết nối vi phạm");
        await AssertServerStillServesAsync();
    }
    [SkippableFact] // TC-NET-002
    public async Task Invalid_json_does_not_crash_server()
    {
        NeedServer();
        using var bad = new WireClient(); await bad.ConnectAsync(); await bad.SendJsonAsync("{not-json");
        await bad.ClosedByPeerAsync(); await AssertServerStillServesAsync();
    }
    [SkippableFact] // TC-NET-004
    public async Task Disconnect_mid_payload_does_not_hang_server()
    {
        NeedServer();
        using (var c = new WireClient())
        { await c.ConnectAsync(); var f = WireClient.Frame("{\"x\":\"" + new string('a', 100) + "\"}"); await c.SendRawAsync(f[..30]); }  // dispose giữa payload
        await Task.Delay(300); await AssertServerStillServesAsync();
    }
    [SkippableFact] // TC-NET-001 (sticky)
    public async Task Sticky_messages_in_one_send_are_all_answered_in_order()
    {
        NeedServer(); Skip.IfNot(ContractAdapter.ContractVerified, "BLOCKED: contract adapter chưa xác minh");
        using var c = new WireClient(); await c.ConnectAsync();
        var all = Enumerable.Range(0, 50).SelectMany(i => WireClient.Frame(ContractAdapter.Heartbeat($"hb-{i}"))).ToArray();
        await c.SendRawAsync(all);
        for (int i = 0; i < 50; i++) { var r = await c.ReadJsonAsync(); Assert.NotNull(r); Assert.Contains($"hb-{i}", r); }
    }
    [SkippableFact] // TC-NET-001 (fragmented)
    public async Task Fragmented_message_1_to_5_bytes_is_reassembled()
    {
        NeedServer(); Skip.IfNot(ContractAdapter.ContractVerified, "BLOCKED: contract adapter chưa xác minh");
        using var c = new WireClient(); await c.ConnectAsync();
        await c.SendFragmentedAsync(WireClient.Frame(ContractAdapter.Heartbeat("frag-1")), chunk: 3, delayMs: 5);
        var r = await c.ReadJsonAsync(); Assert.NotNull(r); Assert.Contains("frag-1", r);
    }
    [SkippableFact] // TC-NET-005
    public async Task One_garbage_client_does_not_break_other_clients()
    {
        NeedServer();
        using var good = new WireClient(); await good.ConnectAsync();
        for (int i = 0; i < 20; i++) { using var bad = new WireClient(); await bad.ConnectAsync(); await bad.SendRawAsync(new byte[] { 0, 0, 0, 5, 1, 2, 3, 4, 5 }); }
        if (ContractAdapter.ContractVerified) { await good.SendJsonAsync(ContractAdapter.Heartbeat("still-ok")); Assert.NotNull(await good.ReadJsonAsync()); }
        else Assert.True(good.Tcp.Connected);
    }
}
