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
        Loc.Init();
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
                var ft = AppFonts.SelfTest();   // 13.5a
                Logger.Info("Smoke: font đóng gói " + (ft.Length == 0 ? "đạt" : "LỖI " + ft));
                if (ft.Length > 0) Program.SmokeError ??= "Font đóng gói: " + ft;
                var sc = SmokeChecks.Run();     // 10.4b, 10.6, 12.4c, 13.5d
                Logger.Info("Smoke: các phép thử bước mới " + (sc.Length == 0 ? "đạt" : "LỖI " + sc));
                if (sc.Length > 0) Program.SmokeError ??= "Phép thử: " + sc;
            }
            catch (Exception ex) { Program.SmokeError ??= "Smoke: " + ex; Logger.Error("Smoke lỗi", ex); }
            Logger.Info(Program.SmokeError == null ? "Smoke: ĐẠT" : "Smoke: LỖI " + Program.SmokeError);
            desktop.Shutdown(Program.SmokeError == null ? 0 : 3);
        };
        t.Start();
    }
}
