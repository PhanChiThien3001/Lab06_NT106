using Inventory.Client.Data;
using Inventory.Client.Sync;
using Inventory.Client.UI;
namespace Inventory.Client;

static class Program
{
    [STAThread]
    static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        // args[0] = tên thư mục dữ liệu (chạy nhiều client trên 1 máy khi dev). Mỗi tên = 1 ClientId riêng.
        var name = args.Length > 0 ? args[0] : "default";
        var path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "InventoryClient", name, "client.db");
        var db = new LocalDb(path);
        Application.Run(new MainForm(db, new SyncEngine(db)));
    }
}
