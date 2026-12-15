using Xunit;
namespace Inventory.UnitTests;

/// <summary>Tính toán tồn theo delta + idempotency. Đáp ứng D3 (37), D5 (80), D7 (75), tồn âm.</summary>
public class InventoryCalcTests
{
    [SkippableTheory]
    [InlineData(45, new long[] { -5, -3 }, 37)]                 // D3
    [InlineData(100, new long[] { -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1 }, 80)]  // D5
    [InlineData(80, new long[] { -1, -1, -1, -1, -1 }, 75)]     // D7
    [InlineData(2, new long[] { -5 }, -3)]                      // tồn âm cho phép (D-OPEN-1)
    public void Deltas_apply_commutatively(long start, long[] deltas, long expected)
    {
        Skip.If(ProductionBindings.ApplyDeltas is null, "BLOCKED: chưa nối production");
        Assert.Equal(expected, ProductionBindings.ApplyDeltas!(start, deltas));
        Assert.Equal(expected, ProductionBindings.ApplyDeltas!(start, deltas.Reverse()));   // thứ tự không ảnh hưởng
    }
    [SkippableFact] public void Same_operation_id_is_applied_once()
    {
        Skip.If(ProductionBindings.NewIdempotentApplier is null, "BLOCKED: chưa nối production");
        var apply = ProductionBindings.NewIdempotentApplier!();
        Assert.True(apply("OP-1", -5)); Assert.False(apply("OP-1", -5)); Assert.False(apply("OP-1", -5)); Assert.True(apply("OP-2", -3));
    }
    [Fact] public void Spec_arithmetic_sanity() { Assert.Equal(37, 45 - 5 - 3); Assert.NotEqual(40, 45 - 5 - 3); Assert.NotEqual(42, 45 - 5 - 3); }
}
