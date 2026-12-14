using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;

namespace TrinhChieu.Services;

/// <summary>
/// 10.6: gom nhật ký, phiên bản và thông tin máy thành MỘT file zip để gửi người hỗ trợ.
/// Không kèm cài đặt, mật khẩu OBS, khoá luồng, mã PIN hay file bài của người dùng; trong nhật ký, chuỗi giống địa chỉ phát trực tiếp,
/// khoá, mật khẩu và mã phiên điện thoại bị thay bằng *** trước khi đưa vào zip.
/// </summary>
public static class BugReport
{
    const int MaxLogFiles = 7;
    const long MaxLogBytes = 2L * 1024 * 1024;   // mỗi file nhật ký lấy tối đa phần cuối 2 MB

    static readonly (Regex Rx, string To)[] Redact =
    {
        (new Regex(@"rtmps?://\S+", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant), "rtmp://***"),
        (new Regex(@"(?i)(token|key|password|passwd|pin|mật khẩu|mat khau|khoá|khoa|secret)\s*[=:]\s*\S+"), "$1=***"),
        (new Regex(@"(?i)([?&](?:t|k|s|token|key|view)=)[^&\s]+"), "$1***"),
        (new Regex(@"\b[0-9a-fA-F]{24,}\b"), "***"),
    };

    /// <summary>Thay các chuỗi nhạy cảm trong một dòng nhật ký.</summary>
    public static string Clean(string line)
    {
        foreach (var (rx, to) in Redact) line = rx.Replace(line, to);
        return line;
    }

    public static string Info()
    {
        var v = typeof(BugReport).Assembly.GetName().Version;
        var sb = new StringBuilder();
        sb.AppendLine("SMass - báo lỗi");
        sb.AppendLine($"Thời gian: {DateTime.Now:yyyy-MM-dd HH:mm:ss} (múi giờ {DateTimeOffset.Now:zzz})");
        sb.AppendLine($"Phiên bản app: {v?.Major}.{v?.Minor}.{v?.Build}");
        sb.AppendLine($"Hệ điều hành: {Environment.OSVersion} · {(Environment.Is64BitOperatingSystem ? "64-bit" : "32-bit")}");
        sb.AppendLine($".NET: {Environment.Version}");
        sb.AppendLine($"Số lõi CPU: {Environment.ProcessorCount}");
        try { sb.AppendLine("Bộ nhớ app đang dùng: " + Environment.WorkingSet / (1024 * 1024) + " MB"); } catch { }
        try { sb.AppendLine("PowerPoint: " + PowerPointService.Instance.Check().Summary); } catch (Exception ex) { sb.AppendLine("PowerPoint: không đọc được (" + ex.GetType().Name + ")"); }
        try { sb.AppendLine("Thư viện: " + LibraryDb.Describe()); } catch (Exception ex) { sb.AppendLine("Thư viện: không đọc được (" + ex.GetType().Name + ")"); }
        sb.AppendLine($"Bộ font SMass cài cho PowerPoint: {(FontInstaller.Supported ? (FontInstaller.IsInstalled() ? "đã cài" : "chưa cài") : "không áp dụng")}");
        sb.AppendLine();
        sb.AppendLine("File này KHÔNG kèm mật khẩu, khoá luồng, mã PIN, cài đặt hay file bài của bạn.");
        sb.AppendLine("Nhật ký có thể ghi tên file bài và đường dẫn thư mục trên máy.");
        return sb.ToString();
    }

    /// <summary>Tạo nội dung file zip trong bộ nhớ. Trả về (nội dung, số file nhật ký đã gói).</summary>
    public static (byte[] Zip, int Logs) Build()
    {
        using var ms = new MemoryStream();
        int logs = 0;
        using (var za = new ZipArchive(ms, ZipArchiveMode.Create, leaveOpen: true))
        {
            Add(za, "thong-tin.txt", Info());
            try
            {
                if (Directory.Exists(Logger.Dir))
                    foreach (var f in new DirectoryInfo(Logger.Dir).GetFiles("*.log").OrderByDescending(x => x.Name).Take(MaxLogFiles))
                    {
                        try { Add(za, "nhat-ky/" + f.Name, CleanFile(f.FullName)); logs++; }
                        catch (Exception ex) { Add(za, "nhat-ky/" + f.Name + ".loi.txt", "Không đọc được: " + ex.GetType().Name); }
                    }
            }
            catch (Exception ex) { Add(za, "nhat-ky/loi.txt", "Không mở được thư mục nhật ký: " + ex.GetType().Name); }
        }
        return (ms.ToArray(), logs);
    }

    static string CleanFile(string path)
    {
        using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        bool cut = fs.Length > MaxLogBytes;
        if (cut) fs.Seek(-MaxLogBytes, SeekOrigin.End);
        using var rd = new StreamReader(fs, Encoding.UTF8);
        var sb = new StringBuilder();
        if (cut) { sb.AppendLine("(đã cắt bớt phần đầu, chỉ lấy khoảng 2 MB cuối của ngày này)"); rd.ReadLine(); }   // bỏ dòng đầu có thể bị cắt dở
        string? line;
        while ((line = rd.ReadLine()) != null) sb.AppendLine(Clean(line));
        return sb.ToString();
    }

    static void Add(ZipArchive za, string name, string text)
    {
        var e = za.CreateEntry(name, CompressionLevel.Optimal);
        using var w = new StreamWriter(e.Open(), new UTF8Encoding(true));
        w.Write(text);
    }

    public static string SuggestedName() => $"SMass-bao-loi-{DateTime.Now:yyyyMMdd-HHmm}.zip";

    /// <summary>Phép thử cho nút "Kiểm tra cơ sở dữ liệu".</summary>
    public static void SelfTest(Action<string, bool> check)
    {
        check("báo lỗi: địa chỉ phát trực tiếp bị che", !Clean("Phát tới rtmps://a.rtmp.youtube.com/live2/abcd-1234 xong").Contains("abcd"));
        check("báo lỗi: khoá, mật khẩu, mã phiên bị che", !Clean("password=hunter2 ok").Contains("hunter2") && !Clean("GET /?t=SECRETVALUE HTTP").Contains("SECRETVALUE")
            && !Clean("mã 0123456789abcdef0123456789abcdef").Contains("0123456789abcdef"));
        check("báo lỗi: dòng nhật ký bình thường giữ nguyên", Clean("12:00:00.000 [INFO] Mở app · Windows 10") == "12:00:00.000 [INFO] Mở app · Windows 10");
        var (zip, _) = Build();
        bool ok;
        using (var za = new ZipArchive(new MemoryStream(zip), ZipArchiveMode.Read)) ok = za.GetEntry("thong-tin.txt") != null;
        check("báo lỗi: file zip có thong-tin.txt", ok);
    }
}
