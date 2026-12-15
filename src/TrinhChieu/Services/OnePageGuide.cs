using System.Diagnostics;
using Avalonia;
using Avalonia.Platform;

namespace TrinhChieu.Services;

/// <summary>10.4b: mở hướng dẫn một trang cho người chiếu (nhúng trong exe) bằng trình duyệt của máy.
/// Mỗi lần mở app ghi lại file ở %AppData%\\TrinhChieu\\huong-dan\\huong-dan-1-trang.html để luôn khớp phiên bản đang chạy.</summary>
public static class OnePageGuide
{
    /// <summary>14.9d: bản hướng dẫn theo ngôn ngữ đang chọn.</summary>
    static string FileName => Loc.IsEn ? "quick-guide-1-page.html" : "huong-dan-1-trang.html";

    public static string FilePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "TrinhChieu", "huong-dan", FileName);

    /// <summary>Ghi file ra đĩa rồi mở. Trả về (đã mở được, thông báo ngắn cho người dùng).</summary>
    public static (bool Ok, string Message) Open()
    {
        string path;
        try
        {
            path = FilePath;
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            using var src = AssetLoader.Open(new Uri("avares://TrinhChieu/Assets/" + FileName));
            using var dst = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.Read);
            src.CopyTo(dst);
        }
        catch (Exception ex)
        {
            Logger.Error("Ghi hướng dẫn một trang lỗi", ex);
            return (false, Loc.T("Không ghi được file hướng dẫn: ") + ex.Message);
        }
        try
        {
            Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
            return (true, Loc.T("Đã mở hướng dẫn một trang bằng trình duyệt. Muốn in: trong trình duyệt bấm Ctrl+P, chọn khổ A4 hoặc \"Lưu thành PDF\"."));
        }
        catch (Exception ex)
        {
            Logger.Error("Mở hướng dẫn một trang lỗi", ex);
            return (false, Loc.T("Không mở được trình duyệt. File hướng dẫn nằm ở: ") + path);
        }
    }
}
