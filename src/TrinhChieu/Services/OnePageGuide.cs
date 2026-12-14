using System.Diagnostics;
using Avalonia;
using Avalonia.Platform;

namespace TrinhChieu.Services;

/// <summary>10.4b: mở hướng dẫn một trang cho người chiếu (nhúng trong exe) bằng trình duyệt của máy.
/// Mỗi lần mở app ghi lại file ở %AppData%\\TrinhChieu\\huong-dan\\huong-dan-1-trang.html để luôn khớp phiên bản đang chạy.</summary>
public static class OnePageGuide
{
    const string Resource = "avares://TrinhChieu/Assets/huong-dan-1-trang.html";

    public static string FilePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "TrinhChieu", "huong-dan", "huong-dan-1-trang.html");

    /// <summary>Ghi file ra đĩa rồi mở. Trả về (đã mở được, thông báo ngắn cho người dùng).</summary>
    public static (bool Ok, string Message) Open()
    {
        string path;
        try
        {
            path = FilePath;
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            using var src = AssetLoader.Open(new Uri(Resource));
            using var dst = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.Read);
            src.CopyTo(dst);
        }
        catch (Exception ex)
        {
            Logger.Error("Ghi hướng dẫn một trang lỗi", ex);
            return (false, "Không ghi được file hướng dẫn: " + ex.Message);
        }
        try
        {
            Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
            return (true, "Đã mở hướng dẫn một trang bằng trình duyệt. Muốn in: trong trình duyệt bấm Ctrl+P, chọn khổ A4 hoặc \"Lưu thành PDF\".");
        }
        catch (Exception ex)
        {
            Logger.Error("Mở hướng dẫn một trang lỗi", ex);
            return (false, "Không mở được trình duyệt. File hướng dẫn nằm ở: " + path);
        }
    }
}
