using System.Buffers.Binary;
using System.Net.Sockets;
using System.Text.Json;
using Inventory.Client.Protocol;
namespace Inventory.Client.Net;

/// Contract §2: [4 byte LENGTH uint32 big-endian][BODY JSON UTF-8], 1 <= LENGTH <= 1 MiB. NoDelay = true.
public sealed class TcpTransport : IDisposable
{
    public const int MaxFrame = 1_048_576;
    private TcpClient? _tcp; private NetworkStream? _ns;
    private readonly SemaphoreSlim _writeLock = new(1, 1);

    public async Task ConnectAsync(string host, int port, TimeSpan timeout, CancellationToken ct)
    {
        _tcp = new TcpClient { NoDelay = true };
        using var to = CancellationTokenSource.CreateLinkedTokenSource(ct);
        to.CancelAfter(timeout);
        try { await _tcp.ConnectAsync(host, port, to.Token); }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested) { throw new TimeoutException("Kết nối server quá hạn"); }
        _ns = _tcp.GetStream();
    }

    /// Mỗi frame ghi bằng MỘT thao tác, có khóa để 2 luồng không xen kẽ.
    public async Task SendAsync(Envelope e, CancellationToken ct)
    {
        var body = JsonSerializer.SerializeToUtf8Bytes(e, Envelope.Json);
        if (body.Length > MaxFrame) throw new InvalidOperationException("Message vượt maxFrameBytes");
        var buf = new byte[4 + body.Length];
        BinaryPrimitives.WriteUInt32BigEndian(buf, (uint)body.Length);
        body.CopyTo(buf, 4);
        await _writeLock.WaitAsync(ct);
        try
        {
            using var to = CancellationTokenSource.CreateLinkedTokenSource(ct);
            to.CancelAfter(3000);   // ghi treo khi mạng đứt thì bỏ
            await _ns!.WriteAsync(buf, to.Token);
        }
        finally { _writeLock.Release(); }
    }

    public async Task<Envelope> ReadAsync(CancellationToken ct)
    {
        var head = new byte[4];
        await ReadExactAsync(head, ct);
        uint len = BinaryPrimitives.ReadUInt32BigEndian(head);
        if (len == 0 || len > MaxFrame) throw new InvalidDataException($"LENGTH không hợp lệ: {len}");   // kiểm tra TRƯỚC khi cấp phát
        var body = new byte[len];
        await ReadExactAsync(body, ct);
        return JsonSerializer.Deserialize<Envelope>(body, Envelope.Json) ?? throw new InvalidDataException("Frame rỗng");
    }

    private async Task ReadExactAsync(byte[] buf, CancellationToken ct)
    {
        int off = 0;
        while (off < buf.Length)
        {
            int n = await _ns!.ReadAsync(buf.AsMemory(off), ct);
            if (n == 0) throw new EndOfStreamException("Server đóng kết nối");
            off += n;
        }
    }

    public void Dispose() { try { _ns?.Dispose(); _tcp?.Dispose(); } catch { } }
}
