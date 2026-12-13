using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Threading;
using TrinhChieu.Services;
using TrinhChieu.Views;

namespace TrinhChieu;

public partial class App : Application
{
    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        Logger.Info("Khởi động app");
        ThemeService.Apply();
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            desktop.MainWindow = new MainWindow();
            if (Program.SmokeMode) StartSmoke(desktop);
        }
        base.OnFrameworkInitializationCompleted();
    }

    /// <summary>Chạy thử: cửa sổ đã dựng xong (cả 3 màn), kiểm tra cơ sở dữ liệu SQLite, rồi tự thoát với mã 0 (đạt) hoặc 3 (lỗi).</summary>
    static void StartSmoke(IClassicDesktopStyleApplicationLifetime desktop)
    {
        var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(4) };
        t.Tick += (_, _) =>
        {
            t.Stop();
            try
            {
                var d = LibraryDb.Describe();
                Logger.Info("Smoke: " + d);
                if (d.Contains("chưa mở được")) Program.SmokeError ??= d;
                var st = LibraryDb.SelfTest();
                Logger.Info("Smoke: cơ sở dữ liệu\n" + st);
                if (st.Contains("LỖI")) Program.SmokeError ??= "Kiểm tra cơ sở dữ liệu có lỗi";
            }
            catch (Exception ex) { Program.SmokeError ??= "Smoke: " + ex; Logger.Error("Smoke lỗi", ex); }
            Logger.Info(Program.SmokeError == null ? "Smoke: ĐẠT" : "Smoke: LỖI " + Program.SmokeError);
            desktop.Shutdown(Program.SmokeError == null ? 0 : 3);
        };
        t.Start();
    }
}
