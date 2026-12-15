using Inventory.Client.Data;
namespace Inventory.Client.UI;

/// Hộp thoại xung đột đổi tên (contract §7.3): giữ server / dùng của mình / nhập tên khác / quyết định sau.
public sealed class ConflictDialog : Form
{
    public string Decision { get; private set; } = "";   // "" = quyết định sau
    public string? CustomName { get; private set; }

    public ConflictDialog(ConflictRow c)
    {
        Text = "Xung đột dữ liệu - " + c.Sku; Width = 520; Height = 330; StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = false; MinimizeBox = false;
        var info = new Label
        {
            Left = 12, Top = 10, Width = 480, Height = 120,
            Text = $"Hai chi nhánh cùng đổi tên mặt hàng {c.Sku}.\r\n\r\nBản gốc (lúc bạn bắt đầu sửa):  {c.BaseValue}\r\nBản CỦA BẠN (offline):  {c.LocalValue}\r\nBản trên SERVER:  {c.ServerValue}  (v{c.ServerVersion})\r\n\r\nKhông bên nào bị ghi đè khi bạn chưa chọn."
        };
        var custom = new TextBox { Left = 12, Top = 145, Width = 480, Text = c.LocalValue };
        var lbl = new Label { Left = 12, Top = 128, Width = 480, Text = "Tên mới (chỉ dùng cho nút \"Nhập tên khác\"):" };
        Button B(string t, int x, int y, int w, Action a) { var b = new Button { Text = t, Left = x, Top = y, Width = w, Height = 32 }; b.Click += (_, _) => a(); return b; }
        void Pick(string d, string? n = null) { Decision = d; CustomName = n; DialogResult = DialogResult.OK; Close(); }
        Controls.AddRange(new Control[]
        {
            info, lbl, custom,
            B("Giữ tên SERVER", 12, 185, 235, () => Pick("KEEP_SERVER")),
            B("Dùng tên CỦA TÔI", 257, 185, 235, () => Pick("KEEP_LOCAL")),
            B("Nhập tên khác", 12, 225, 235, () => { if (custom.Text.Trim().Length == 0) { MessageBox.Show("Nhập tên."); return; } Pick("CUSTOM", custom.Text.Trim()); }),
            B("Quyết định sau", 257, 225, 235, () => { DialogResult = DialogResult.Cancel; Close(); })
        });
    }
}
