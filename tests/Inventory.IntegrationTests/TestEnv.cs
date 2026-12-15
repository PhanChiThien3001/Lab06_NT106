using Npgsql;
namespace Inventory.IntegrationTests;

/// <summary>Cấu hình qua biến môi trường (KHÔNG hard-code/commit password).
/// INV_SERVER_HOST, INV_SERVER_PORT, INV_TEST_DB (vd "Host=..;Database=inventory_test;Username=qa_test;Password=..").</summary>
public static class TestEnv
{
    public static string Host => Environment.GetEnvironmentVariable("INV_SERVER_HOST") ?? "127.0.0.1";
    public static int Port => int.TryParse(Environment.GetEnvironmentVariable("INV_SERVER_PORT"), out var p) ? p : 5000;
    public static string? DbConn => Environment.GetEnvironmentVariable("INV_TEST_DB");
    public static bool Configured => !string.IsNullOrWhiteSpace(DbConn);

    /// <summary>Guard: tuyệt đối không chạm inventory_dev / inventory_demo.</summary>
    public static NpgsqlConnection OpenTestDb()
    {
        var csb = new NpgsqlConnectionStringBuilder(DbConn);
        if (!string.Equals(csb.Database, "inventory_test", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException($"REFUSED: QA tests chỉ chạy trên inventory_test (đang là '{csb.Database}').");
        var c = new NpgsqlConnection(csb.ConnectionString); c.Open(); return c;
    }
    public static bool ServerReachable()
    {
        try { using var t = new System.Net.Sockets.TcpClient(); return t.ConnectAsync(Host, Port).Wait(1500) && t.Connected; } catch { return false; }
    }
}
