using System.Globalization;
using System.Text.RegularExpressions;

namespace TrinhChieu.Services;

/// <summary>9.4b: file ghi dự phòng khi tự phát. Dùng đuôi .ts (MPEG-TS) vì tắt máy hay mất điện giữa chừng file vẫn mở được.
/// App không tự xoá bản ghi cũ; chỉ xoá file RỖNG do lần kết nối không thành để lại.</summary>
public static class LiveRecording
{
    /// <summary>File nhỏ hơn mức này coi là rỗng (ở 2500 kbps chưa tới một phần tư giây hình).</summary>
    public const long MinBytes = 64 * 1024;
    /// <summary>Còn trống dưới mức này thì nhắc người phát.</summary>
    public const long LowSpaceBytes = 3L * 1024 * 1024 * 1024;

    public static string DefaultDir
    {
        get
        {
            string v = Environment.GetFolderPath(Environment.SpecialFolder.MyVideos);
            if (string.IsNullOrEmpty(v)) v = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            return Path.Combine(v, "SMass");
        }
    }

    public static string DirFor(LiveSetup.Config c) => string.IsNullOrWhiteSpace(c.RecordDir) ? DefaultDir : c.RecordDir.Trim();

    /// <summary>Tạo thư mục và thử ghi. Trả về "" nếu dùng được, ngược lại là lý do bằng tiếng Việt.</summary>
    public static string Check(string dir)
    {
        try
        {
            Directory.CreateDirectory(dir);
            string probe = Path.Combine(dir, ".thu-ghi-" + Guid.NewGuid().ToString("N")[..8]);
            File.WriteAllBytes(probe, new byte[1]);
            File.Delete(probe);
            return "";
        }
        catch (Exception ex) { Logger.Error("Thư mục ghi dự phòng không dùng được", ex); return Loc.T("Không ghi được vào thư mục: ") + dir; }
    }

    /// <summary>Số byte còn trống, -1 nếu không biết (thư mục mạng).</summary>
    public static long FreeBytes(string dir)
    {
        try { return new DriveInfo(Path.GetFullPath(dir)).AvailableFreeSpace; }
        catch { return -1; }
    }

    /// <summary>Tên file mới, không bao giờ trùng file đã có (không đè bản ghi cũ).</summary>
    public static string NewName(string dir, DateTime now)
    {
        string stem = "SMass-ghi-" + now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
        string name = stem + ".ts";
        for (int i = 2; File.Exists(Path.Combine(dir, name)); i++) name = stem + "-" + i.ToString(CultureInfo.InvariantCulture) + ".ts";
        return name;
    }

    public static long Size(string path)
    {
        try { var f = new FileInfo(path); return f.Exists ? f.Length : 0; }
        catch { return 0; }
    }

    /// <summary>Xoá file nếu rỗng. Trả về true nếu file có nội dung và được giữ.</summary>
    public static bool KeepIfNotEmpty(string path)
    {
        try
        {
            if (!File.Exists(path)) return false;
            if (new FileInfo(path).Length >= MinBytes) return true;
            File.Delete(path);
        }
        catch (Exception ex) { Logger.Error("Dọn file ghi rỗng lỗi", ex); }
        return false;
    }

    public static string SizeText(long bytes) =>
        bytes >= 1L << 30 ? (bytes / (double)(1L << 30)).ToString("F1", CultureInfo.InvariantCulture).Replace('.', ',') + " GB"
                          : (bytes / (1L << 20)).ToString(CultureInfo.InvariantCulture) + " MB";

    static readonly Regex Address = new(@" @ (0x)?[0-9a-fA-F]+\]", RegexOptions.CultureInvariant);
    static readonly Regex RecordName = new(@"SMass-ghi-[0-9\-]+\.ts", RegexOptions.CultureInvariant);

    /// <summary>Bỏ địa chỉ bộ nhớ ("[flv @ 000001403a]") và tên file ghi (có giờ phút) trước khi đoán lỗi: các chữ số đó có thể chứa "403"
    /// và bị hiểu nhầm là khoá luồng bị từ chối, khiến app không tự nối lại.</summary>
    public static string CleanLog(string log) => RecordName.Replace(Address.Replace(log ?? "", "]"), "ban-ghi.ts");

    /// <summary>Dòng nhật ký FFmpeg báo nhánh ghi file (#1) hỏng trong khi vẫn phát.</summary>
    public static bool IsRecordFailure(string line) => line.Contains("Slave muxer #1 failed", StringComparison.Ordinal);
}
