using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Fonts;
using TrinhChieu.Services;

namespace TrinhChieu;

internal static class Program
{
    /// <summary>true khi chạy bằng "SMass.exe --smoke": app tự mở, kiểm tra, rồi tự thoát (dùng trên GitHub Actions để biết exe có chạy được không).</summary>
    public static bool SmokeMode { get; private set; }

    /// <summary>Lỗi ghi nhận trong lúc chạy thử (smoke). null = chưa thấy lỗi.</summary>
    public static string? SmokeError { get; set; }

    /// <summary>Câu thông báo cho người dùng sau khi khôi phục thư viện ở lần mở app này (null = không có việc khôi phục).</summary>
    public static string? StartupNotice { get; private set; }

    [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "MessageBoxW")]
    static extern int MessageBox(IntPtr hWnd, string text, string caption, uint type);

    [STAThread]
    public static int Main(string[] args)
    {
        SmokeMode = args.Contains("--smoke");
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
        {
            Logger.Error("Lỗi không bắt được", e.ExceptionObject as Exception);
            if (SmokeMode) SmokeError ??= "Lỗi không bắt được: " + e.ExceptionObject;
        };
        TaskScheduler.UnobservedTaskException += (_, e) => Logger.Error("Lỗi trong tác vụ nền", e.Exception);

        // 3.9: có khôi phục thư viện đang chờ thì áp dụng NGAY ở đây, trước khi cài đặt hay cơ sở dữ liệu được mở
        Loc.Init();   // 14.9e: nạp ngôn ngữ sớm (chỉ đọc) để thông báo khôi phục và hộp báo lỗi đúng ngôn ngữ
        try { StartupNotice = LibraryBackup.ApplyPendingNow(); }
        catch (Exception ex) { Logger.Error("Áp dụng khôi phục thư viện lỗi", ex); }

        try
        {
            Logger.Info($"Mở app {(SmokeMode ? "(chạy thử --smoke) " : "")}· {Environment.OSVersion} · .NET {Environment.Version}");
            return BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
        }
        catch (Exception ex)
        {
            Logger.Error("App dừng do lỗi", ex);
            ShowFatal(ex);
            return 1;
        }
    }

    /// <summary>App tắt vì lỗi thì hiện hộp báo (trước đây app đóng im lặng nên không biết lỗi gì).</summary>
    static void ShowFatal(Exception ex)
    {
        var root = ex.GetBaseException();
        string text = Loc.TF("SMass không khởi động được.\n\n{0}: {1}\n\nNhật ký lỗi nằm ở:\n{2}\n\nHãy gửi file nhật ký mới nhất cho người hỗ trợ.",
            root.GetType().Name, root.Message, Logger.Dir);
        if (SmokeMode || !OperatingSystem.IsWindows())
        {
            Console.Error.WriteLine(text);
            return;
        }
        try { MessageBox(IntPtr.Zero, text, "SMass", 0x10); } catch { /* không hiện được hộp thoại thì thôi, nhật ký đã ghi */ }
    }

    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>().UsePlatformDetect().WithInterFont()
            // 13.5a: font Be Vietnam Pro đóng gói trong exe làm font mặc định của giao diện (Inter giữ làm dự phòng)
            .ConfigureFonts(fm => fm.AddFontCollection(new EmbeddedFontCollection(
                new Uri(AppFonts.CollectionKey, UriKind.Absolute),
                new Uri("avares://TrinhChieu/Assets/Fonts", UriKind.Absolute))))
            .With(new FontManagerOptions { DefaultFamilyName = $"{AppFonts.CollectionKey}#{AppFonts.Default}" })
            .LogToTrace();
}
