using System.Text.RegularExpressions;
using Inventory.Client.Data;
using Inventory.Client.Sync;
namespace Inventory.Client.UI;

public sealed class MainForm : Form
{
    private readonly LocalDb _db; private readonly SyncEngine _sync;
    private readonly TextBox _host = new() { Width = 110 }, _user = new() { Width = 90 }, _pass = new() { Width = 90, UseSystemPasswordChar = true };
    private readonly NumericUpDown _port = new() { Minimum = 1, Maximum = 65535, Width = 65 };
    private readonly Label _state = new() { AutoSize = true, Font = new Font("Segoe UI", 12, FontStyle.Bold), Padding = new Padding(8, 4, 8, 4) };
    private readonly Label _queue = new() { AutoSize = true };
    private readonly DataGridView _grid = Grid(), _tickets = Grid();
    private readonly ListBox _log = new() { Dock = DockStyle.Fill, HorizontalScrollbar = true };
    private bool _conflictOpen;
    private static readonly Regex SkuRx = new("^[A-Z0-9][A-Z0-9._-]{0,63}$");

    private static DataGridView Grid() => new() { Dock = DockStyle.Fill, ReadOnly = true, AllowUserToAddRows = false, SelectionMode = DataGridViewSelectionMode.FullRowSelect, MultiSelect = false, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill, RowHeadersVisible = false };

    public MainForm(LocalDb db, SyncEngine sync)
    {
        _db = db; _sync = sync; Text = $"Kho hàng - Client {sync.ClientId[..8]}"; Width = 1050; Height = 740;
        _host.Text = sync.Host; _port.Value = sync.Port; _user.Text = sync.Username; _pass.Text = sync.Password;

        Label T(string s) => new() { Text = s, AutoSize = true, Margin = new Padding(6, 8, 0, 0) };
        var top = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(6) };
        var connect = new Button { Text = "Kết nối", AutoSize = true };
        connect.Click += (_, _) => _sync.Connect(_host.Text.Trim(), (int)_port.Value, _user.Text.Trim(), _pass.Text);
        top.Controls.AddRange(new Control[] { T("Server:"), _host, T("Port:"), _port, T("Tài khoản:"), _user, T("Mật khẩu:"), _pass, connect, _state, _queue });

        var btns = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(6) };
        Button B(string t, Action a) { var b = new Button { Text = t, AutoSize = true }; b.Click += (_, _) => a(); return b; }
        btns.Controls.AddRange(new[] { B("Bán hàng", Sell), B("Nhập hàng", Receive), B("Sửa tồn…", Adjust), B("Đổi tên…", Rename), B("Thêm SKU…", AddSku), B("Xử lý xung đột", HandleConflicts), B("Đồng bộ ngay", () => _sync.Kick()) });

        var tabs = new TabControl { Dock = DockStyle.Fill };
        tabs.TabPages.Add(new TabPage("Tồn kho") { Controls = { _grid } });
        tabs.TabPages.Add(new TabPage("Lịch sử phiếu") { Controls = { _tickets } });
        var split = new SplitContainer { Dock = DockStyle.Fill, Orientation = Orientation.Horizontal, SplitterDistance = 430 };
        split.Panel1.Controls.Add(tabs); split.Panel2.Controls.Add(_log);
        Controls.Add(split); Controls.Add(btns); Controls.Add(top);

        // Engine chạy ở luồng nền: mọi cập nhật UI đi qua BeginInvoke.
        _sync.StateChanged += s => UI(() => ShowState(s));
        _sync.ProductsChanged += () => UI(Reload);
        _sync.QueueChanged += () => UI(ShowQueue);
        _sync.Log += m => UI(() => { _log.Items.Insert(0, m); if (_log.Items.Count > 500) _log.Items.RemoveAt(500); });
        _sync.ConflictRaised += () => UI(HandleConflicts);
        _sync.AuthFailed += m => UI(() => MessageBox.Show(this, "Đăng nhập thất bại: " + m + "\nSửa tài khoản/mật khẩu rồi bấm Kết nối.", "Đăng nhập"));
        Load += (_, _) => { Reload(); ShowState(_sync.State); _sync.Start(); };
        FormClosing += (_, _) => _sync.Stop();
    }

    private void UI(Action a) { if (IsHandleCreated && !IsDisposed) BeginInvoke(a); }

    private void ShowState(ConnState s)
    {
        _state.Text = s switch { ConnState.Online => "● TRỰC TUYẾN", ConnState.Syncing => "● ĐANG ĐỒNG BỘ", ConnState.Connecting => "● ĐANG KẾT NỐI…", _ => "● NGOẠI TUYẾN" };
        _state.ForeColor = Color.White;
        _state.BackColor = s switch { ConnState.Online => Color.SeaGreen, ConnState.Syncing => Color.DodgerBlue, ConnState.Connecting => Color.DarkOrange, _ => Color.Firebrick };
    }

    private void ShowQueue()
    {
        var c = _db.Counts();
        _queue.Text = $"Hàng chờ: PENDING {c.Pending} | SENT {c.Sent} | REJECTED {c.Rejected} | CONFLICT {c.Conflict}";
    }

    private void Reload()
    {
        var sel = SelectedSku();
        _grid.DataSource = _db.GetProducts().Select(p => new
        {
            SKU = p.Sku,
            Ten = p.Name + (p.NamePending ? " (chờ gửi)" : "") + (p.InConflict ? " (XUNG ĐỘT)" : ""),
            Ton = p.Display, TonServer = p.ServerStock, ChoDongBo = p.Pending, VerTon = p.StockVersion, VerTen = p.MetaVersion
        }).ToList();
        _tickets.DataSource = _db.GetTickets().Select(t => new { SoPhieu = t.DocumentNo, Loai = t.Kind, SKU = t.Sku, SL = t.Qty, Luc = t.CreatedAt, TrangThai = t.State }).ToList();
        if (sel != null) foreach (DataGridViewRow r in _grid.Rows) if ((string)r.Cells[0].Value == sel) { r.Selected = true; _grid.CurrentCell = r.Cells[0]; break; }
        ShowQueue();
    }

    private string? SelectedSku() => _grid.CurrentRow?.Cells[0].Value as string;
    private ProductRow? Selected() { var s = SelectedSku(); return s == null ? null : _db.GetProducts().FirstOrDefault(p => p.Sku == s); }

    private void Sell()
    {
        var p = Selected(); if (p == null) return;
        if (!Ask("Bán hàng", $"Số lượng bán {p.Sku} (tồn {p.Display}):", "1", out var t) || !int.TryParse(t, out var q) || q <= 0) return;
        if (p.Display < q) { MessageBox.Show("Không đủ tồn kho."); return; }   // chặn bán vượt tồn cục bộ là việc của UI (contract §6.7)
        _sync.Sell(p.Sku, q);
    }
    private void Receive()
    {
        var p = Selected(); if (p == null) return;
        if (Ask("Nhập hàng", $"Số lượng nhập {p.Sku}:", "1", out var t) && int.TryParse(t, out var q) && q > 0) _sync.Receive(p.Sku, q);
    }
    private void Adjust()
    {
        var p = Selected(); if (p == null) return;
        if (!Ask("Sửa tồn", $"Tồn mới của {p.Sku} (đang hiển thị {p.Display}):", p.Display.ToString(), out var t) || !int.TryParse(t, out var n) || n < 0) return;
        if (!Ask("Lý do", "Lý do điều chỉnh:", "Kiem ke", out var reason) || reason.Trim().Length == 0) return;
        _sync.AdjustTo(p.Sku, p.Display, n, reason.Trim());   // gửi delta
    }
    private void Rename()
    {
        var p = Selected(); if (p == null) return;
        if (Ask("Đổi tên", $"Tên mới của {p.Sku}:", p.Name, out var t) && t.Trim().Length is > 0 and <= 200) _sync.Rename(p.Sku, t.Trim());
    }
    private void AddSku()
    {
        if (!Ask("Thêm SKU", "Mã SKU (CHỮ HOA, vd SKU-300):", "SKU-", out var sku)) return;
        sku = sku.Trim();
        if (!SkuRx.IsMatch(sku)) { MessageBox.Show("SKU phải viết HOA, dạng ^[A-Z0-9][A-Z0-9._-]{0,63}$"); return; }
        if (Ask("Thêm SKU", "Tên sản phẩm:", "", out var name) && name.Trim().Length > 0) _sync.CreateProduct(sku, name.Trim());
    }

    private void HandleConflicts()
    {
        if (_conflictOpen) return; _conflictOpen = true;
        try
        {
            foreach (var c in _db.GetOpenConflicts())
            {
                using var d = new ConflictDialog(c);
                d.ShowDialog(this);
                if (d.Decision == "") break;
                _sync.ResolveConflict(c.ConflictId, d.Decision, d.CustomName);
            }
        }
        finally { _conflictOpen = false; Reload(); }
    }

    private static bool Ask(string title, string prompt, string def, out string value)
    {
        using var f = new Form { Text = title, Width = 380, Height = 150, StartPosition = FormStartPosition.CenterParent, FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false };
        var l = new Label { Text = prompt, Left = 10, Top = 10, Width = 340 }; var tb = new TextBox { Text = def, Left = 10, Top = 35, Width = 340 };
        var ok = new Button { Text = "OK", Left = 190, Top = 70, DialogResult = DialogResult.OK }; var cx = new Button { Text = "Hủy", Left = 275, Top = 70, DialogResult = DialogResult.Cancel };
        f.Controls.AddRange(new Control[] { l, tb, ok, cx }); f.AcceptButton = ok; f.CancelButton = cx;
        var r = f.ShowDialog(); value = tb.Text; return r == DialogResult.OK;
    }
}
