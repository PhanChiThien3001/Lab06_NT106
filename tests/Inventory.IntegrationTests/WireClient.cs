using System.Buffers.Binary;
using System.Net.Sockets;
using System.Text;
namespace Inventory.IntegrationTests;

/// <summary>Client TCP thô theo contract §7.1: 4-byte unsigned length (BIG-endian) + UTF-8 JSON.</summary>
public sealed class WireClient : IDisposable
{
    public TcpClient Tcp { get; } = new();
    NetworkStream? _s;
    public async Task ConnectAsync() { await Tcp.ConnectAsync(TestEnv.Host, TestEnv.Port); _s = Tcp.GetStream(); }
    public static byte[] Frame(string json)
    {
        var body = Encoding.UTF8.GetBytes(json); var buf = new byte[4 + body.Length];
        BinaryPrimitives.WriteUInt32BigEndian(buf, (uint)body.Length); body.CopyTo(buf, 4); return buf;
    }
    public Task SendRawAsync(byte[] bytes) => _s!.WriteAsync(bytes, 0, bytes.Length);
    public Task SendJsonAsync(string json) => SendRawAsync(Frame(json));
    /// <summary>Gửi từng mảnh nhỏ (fragmented) với delay.</summary>
    public async Task SendFragmentedAsync(byte[] bytes, int chunk, int delayMs)
    { for (int i = 0; i < bytes.Length; i += chunk) { await _s!.WriteAsync(bytes, i, Math.Min(chunk, bytes.Length - i)); await _s.FlushAsync(); await Task.Delay(delayMs); } }
    public async Task<string?> ReadJsonAsync(int timeoutMs = 5000)
    {
        using var cts = new CancellationTokenSource(timeoutMs);
        try
        {
            var h = new byte[4]; if (!await ReadExactAsync(h, cts.Token)) return null;
            var len = (int)BinaryPrimitives.ReadUInt32BigEndian(h); var b = new byte[len];
            if (!await ReadExactAsync(b, cts.Token)) return null; return Encoding.UTF8.GetString(b);
        }
        catch (OperationCanceledException) { return null; }
        catch (IOException) { return null; }
    }
    async Task<bool> ReadExactAsync(byte[] buf, CancellationToken ct)
    { int o = 0; while (o < buf.Length) { int n = await _s!.ReadAsync(buf.AsMemory(o), ct); if (n == 0) return false; o += n; } return true; }
    /// <summary>true nếu Server đã đóng kết nối (đọc ra 0 byte / reset).</summary>
    public async Task<bool> ClosedByPeerAsync(int timeoutMs = 3000)
    {
        using var cts = new CancellationTokenSource(timeoutMs);
        try { var b = new byte[1]; return await _s!.ReadAsync(b, cts.Token) == 0; }
        catch (OperationCanceledException) { return false; } catch (IOException) { return true; }
    }
    public void Dispose() => Tcp.Dispose();
}
