using System.Buffers.Binary;
using System.Text;
using Xunit;
namespace Inventory.UnitTests;

/// <summary>Test vectors độc lập theo contract §7.1 (4-byte BIG-endian length + UTF-8 JSON). Reference codec bên dưới chỉ để tự kiểm chứng vector.</summary>
public class FrameCodecTests
{
    static byte[] Ref(string json) { var b = Encoding.UTF8.GetBytes(json); var f = new byte[4 + b.Length]; BinaryPrimitives.WriteUInt32BigEndian(f, (uint)b.Length); b.CopyTo(f, 4); return f; }

    [Fact] public void Vector_header_is_big_endian() { var f = Ref("{}"); Assert.Equal(new byte[] { 0, 0, 0, 2, 0x7B, 0x7D }, f); }
    [Fact] public void Vector_utf8_multibyte_length_counts_bytes_not_chars() { var f = Ref("{\"n\":\"Bút\"}"); Assert.Equal(Encoding.UTF8.GetByteCount("{\"n\":\"Bút\"}"), (int)BinaryPrimitives.ReadUInt32BigEndian(f)); }

    [SkippableFact] public void Encode_matches_vector() { Skip.If(ProductionBindings.EncodeFrame is null, "BLOCKED: chưa nối production"); Assert.Equal(Ref("{\"a\":1}"), ProductionBindings.EncodeFrame!("{\"a\":1}")); }

    [SkippableFact] public void Sticky_three_messages_in_one_read()
    {
        Skip.If(ProductionBindings.DecodeFrames is null, "BLOCKED: chưa nối production");
        var all = Ref("{\"i\":1}").Concat(Ref("{\"i\":2}")).Concat(Ref("{\"i\":3}")).ToArray();
        Assert.Equal(new[] { "{\"i\":1}", "{\"i\":2}", "{\"i\":3}" }, ProductionBindings.DecodeFrames!(new[] { all }, 1 << 20));
    }
    [SkippableTheory, InlineData(1), InlineData(2), InlineData(3), InlineData(5)]
    public void Fragmented_into_n_byte_reads(int n)
    {
        Skip.If(ProductionBindings.DecodeFrames is null, "BLOCKED: chưa nối production");
        var f = Ref("{\"hello\":\"world\"}"); var chunks = Enumerable.Range(0, (f.Length + n - 1) / n).Select(i => f.Skip(i * n).Take(n).ToArray());
        Assert.Equal(new[] { "{\"hello\":\"world\"}" }, ProductionBindings.DecodeFrames!(chunks, 1 << 20));
    }
    [SkippableFact] public void Length_above_max_is_rejected()
    {
        Skip.If(ProductionBindings.DecodeFrames is null, "BLOCKED: chưa nối production");
        var hdr = new byte[4]; BinaryPrimitives.WriteUInt32BigEndian(hdr, (1u << 20) + 1);
        Assert.ThrowsAny<Exception>(() => ProductionBindings.DecodeFrames!(new[] { hdr.Concat(new byte[10]).ToArray() }, 1 << 20));
    }
    [SkippableFact] public void Truncated_payload_yields_no_message_and_no_crash()
    {
        Skip.If(ProductionBindings.DecodeFrames is null, "BLOCKED: chưa nối production");
        var f = Ref("{\"a\":\"bbbbbbbbbb\"}"); Assert.Empty(ProductionBindings.DecodeFrames!(new[] { f[..8] }, 1 << 20));
    }
}
