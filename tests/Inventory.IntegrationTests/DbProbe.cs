using Npgsql;
namespace Inventory.IntegrationTests;

/// <summary>Truy vấn kiểm chứng trực tiếp inventory_test. MAP tên bảng theo sql/README.md (cập nhật khi DATABASE_SCHEMA v1 chốt).</summary>
public static class DbProbe
{
    public static long Scalar(NpgsqlConnection c, string sql, params (string, object)[] ps)
    { using var cmd = new NpgsqlCommand(sql, c); foreach (var (n, v) in ps) cmd.Parameters.AddWithValue(n, v); return Convert.ToInt64(cmd.ExecuteScalar() ?? 0); }
    public static long Stock(NpgsqlConnection c, string sku = "SKU-100") =>
        Scalar(c, "SELECT COALESCE(SUM(bi.quantity),0) FROM branch_inventory bi JOIN products p USING(product_id) WHERE p.sku=@s", ("s", sku));
    public static long ReceiptsWithOp(NpgsqlConnection c, string op) => Scalar(c, "SELECT COUNT(*) FROM sales_receipts WHERE operation_id=@o", ("o", op));
    public static long MovementsWithOp(NpgsqlConnection c, string op) => Scalar(c, "SELECT COUNT(*) FROM inventory_movements WHERE operation_id=@o", ("o", op));
    public static long DuplicateOps(NpgsqlConnection c) => Scalar(c, "SELECT COUNT(*) FROM (SELECT operation_id FROM sales_receipts GROUP BY 1 HAVING COUNT(*)>1) d");
    public static void ResetSku100(NpgsqlConnection c, int stock)
    {
        foreach (var t in new[] { "sales_receipt_lines", "sales_receipts", "inventory_movements", "sync_operations", "product_conflicts", "server_events" })
        { using var x = new NpgsqlCommand($"TRUNCATE {t} RESTART IDENTITY CASCADE", c); x.ExecuteNonQuery(); }
        using var u = new NpgsqlCommand("UPDATE branch_inventory SET quantity=@q WHERE product_id=(SELECT product_id FROM products WHERE sku='SKU-100')", c);
        u.Parameters.AddWithValue("q", stock); u.ExecuteNonQuery();
    }
}
