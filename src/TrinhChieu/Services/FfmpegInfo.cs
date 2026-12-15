using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;

namespace TrinhChieu.Services;

/// <summary>9.1a: tìm FFmpeg trên máy, đọc phiên bản, các bộ mã hoá phần cứng (NVIDIA, Intel, AMD) và liệt kê máy quay, thiết bị thu HDMI, micro (DirectShow).
/// App KHÔNG đóng gói FFmpeg (giấy phép riêng); người dùng chép ffmpeg.exe vào một trong các thư mục ở <see cref="SearchDirs"/> hoặc cài vào PATH.
/// Chưa phát gì: đây chỉ là bước dò để các bước 9.2 đến 9.5 biết máy có gì.</summary>
public static class FfmpegInfo
{
    public sealed record Device(string Name, string Kind, string AltName);
    public sealed record Probe(string? Path, string Version, string Encoder, string[] HardwareEncoders, string Note);

    /// <summary>Bộ mã hoá phần cứng H.264 theo thứ tự ưu tiên; libx264 (CPU) là dự phòng cuối.</summary>
    public static readonly string[] HardwareOrder = { "h264_nvenc", "h264_qsv", "h264_amf" };
    public const string Software = "libx264";

    public static IEnumerable<string> SearchDirs()
    {
        yield return Path.Combine(AppContext.BaseDirectory, "ffmpeg");
        yield return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "TrinhChieu", "ffmpeg");
    }

    /// <summary>Đường dẫn ffmpeg.exe tìm thấy (thư mục của app, %AppData%\TrinhChieu\ffmpeg, rồi PATH), hoặc null.</summary>
    public static string? Locate()
    {
        string exe = OperatingSystem.IsWindows() ? "ffmpeg.exe" : "ffmpeg";
        foreach (var d in SearchDirs())
        {
            string p = Path.Combine(d, exe);
            if (File.Exists(p)) return p;
        }
        foreach (var d in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            try { string p = Path.Combine(d.Trim().Trim('"'), exe); if (File.Exists(p)) return p; }
            catch { /* một mục PATH hỏng thì bỏ qua */ }
        }
        return null;
    }

    // ---- phân tích kết quả (tách riêng để chạy thử không cần FFmpeg) ----

    static readonly Regex VersionRx = new(@"ffmpeg version (\S+)", RegexOptions.CultureInvariant);
    static readonly Regex EncoderRx = new(@"^\s*V\S*\s+(\S+)", RegexOptions.CultureInvariant);
    static readonly Regex DshowPrefix = new(@"^\[dshow @ [0-9a-fA-F]+\]\s*(.*)$", RegexOptions.CultureInvariant);
    static readonly Regex NewDevice = new(@"^""(.+)""\s+\((video|audio|none)\)\s*$", RegexOptions.CultureInvariant);
    static readonly Regex OldDevice = new(@"^""(.+)""\s*$", RegexOptions.CultureInvariant);
    static readonly Regex AltName = new(@"^Alternative name ""(.+)""\s*$", RegexOptions.CultureInvariant);

    public static string ParseVersion(string text)
    {
        var m = VersionRx.Match(text ?? "");
        return m.Success ? m.Groups[1].Value : "";
    }

    /// <summary>Các bộ mã hoá H.264 có trong kết quả của "ffmpeg -encoders", chỉ lấy những tên app dùng.</summary>
    public static string[] ParseEncoders(string text)
    {
        var have = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var line in (text ?? "").Split('\n'))
        {
            var m = EncoderRx.Match(line.TrimEnd('\r'));
            if (m.Success) have.Add(m.Groups[1].Value);
        }
        return HardwareOrder.Append(Software).Where(have.Contains).ToArray();
    }

    /// <summary>Đọc kết quả của "ffmpeg -list_devices true -f dshow -i dummy": cả kiểu mới ("tên" (video)) lẫn kiểu cũ (có dòng tiêu đề DirectShow video devices).</summary>
    public static List<Device> ParseDevices(string text)
    {
        var res = new List<Device>();
        string section = "";
        foreach (var raw in (text ?? "").Split('\n'))
        {
            string line = raw.TrimEnd('\r').Trim();
            var pre = DshowPrefix.Match(line);
            if (pre.Success) line = pre.Groups[1].Value.Trim();
            if (line.Length == 0) continue;
            if (line.StartsWith("DirectShow video devices", StringComparison.OrdinalIgnoreCase)) { section = "video"; continue; }
            if (line.StartsWith("DirectShow audio devices", StringComparison.OrdinalIgnoreCase)) { section = "audio"; continue; }
            var a = AltName.Match(line);
            if (a.Success)
            {
                if (res.Count > 0 && res[^1].AltName.Length == 0) res[^1] = res[^1] with { AltName = a.Groups[1].Value };
                continue;
            }
            var n = NewDevice.Match(line);
            if (n.Success) { res.Add(new Device(n.Groups[1].Value, n.Groups[2].Value, "")); continue; }
            var o = OldDevice.Match(line);
            if (o.Success && section.Length > 0) res.Add(new Device(o.Groups[1].Value, section, ""));
        }
        return res;
    }

    /// <summary>Bộ mã hoá nên dùng: phần cứng đầu tiên có, không thì libx264, không có gì thì rỗng.</summary>
    public static string BestEncoder(IEnumerable<string> available)
    {
        var set = new HashSet<string>(available, StringComparer.OrdinalIgnoreCase);
        foreach (var e in HardwareOrder) if (set.Contains(e)) return e;
        return set.Contains(Software) ? Software : "";
    }

    // ---- chạy FFmpeg ----

    /// <summary>Chạy ffmpeg với tham số, gom cả stdout và stderr (FFmpeg ghi danh sách thiết bị ra stderr). Quá thời hạn thì dừng và trả những gì đã nhận.</summary>
    public static string Run(string exe, string args, int timeoutMs = 8000) => RunCore(new ProcessStartInfo(exe, args), timeoutMs).Output;

    /// <summary>9.1b: như <see cref="Run(string,string,int)"/> nhưng truyền từng tham số riêng (tên thiết bị có dấu cách, ngoặc... không bị lỗi dấu nháy).</summary>
    public static string RunArgs(string exe, IEnumerable<string> args, int timeoutMs = 8000)
    {
        var psi = new ProcessStartInfo(exe);
        foreach (var a in args) psi.ArgumentList.Add(a);
        return RunCore(psi, timeoutMs).Output;
    }

    /// <summary>9.1b: như <see cref="RunArgs"/> nhưng trả thêm mã thoát (-1 nếu quá thời hạn và bị dừng).</summary>
    /// <param name="lowPriority">9.5: chạy ở mức ưu tiên thấp (việc phụ lúc đang chiếu, vd dựng khung phủ khi đổi slide lúc đang phát).</param>
    public static (string Output, int Code) RunArgsWithCode(string exe, IEnumerable<string> args, int timeoutMs = 8000, bool lowPriority = false)
    {
        var psi = new ProcessStartInfo(exe);
        foreach (var a in args) psi.ArgumentList.Add(a);
        return RunCore(psi, timeoutMs, lowPriority);
    }

    static (string Output, int Code) RunCore(ProcessStartInfo psi, int timeoutMs, bool lowPriority = false)
    {
        var sb = new StringBuilder();
        psi.RedirectStandardOutput = true; psi.RedirectStandardError = true; psi.UseShellExecute = false; psi.CreateNoWindow = true;
        psi.StandardOutputEncoding = Encoding.UTF8; psi.StandardErrorEncoding = Encoding.UTF8;
        using var p = Process.Start(psi) ?? throw new InvalidOperationException(Loc.T("Không chạy được FFmpeg"));
        if (lowPriority) LiveLoad.LowerPriority(p);
        p.OutputDataReceived += (_, e) => { if (e.Data != null) lock (sb) sb.AppendLine(e.Data); };
        p.ErrorDataReceived += (_, e) => { if (e.Data != null) lock (sb) sb.AppendLine(e.Data); };
        p.BeginOutputReadLine();
        p.BeginErrorReadLine();
        int code;
        if (!p.WaitForExit(timeoutMs))
        {
            try { p.Kill(true); } catch { /* đã thoát */ }
            code = -1;
        }
        else { p.WaitForExit(); code = p.ExitCode; }   // chờ luồng đọc xả hết
        lock (sb) return (sb.ToString(), code);
    }

    /// <summary>Dò FFmpeg: có không, phiên bản, bộ mã hoá. Không ném lỗi; có vấn đề thì ghi vào Note.</summary>
    public static Probe Check()
    {
        string? exe = Locate();
        if (exe == null)
            return new Probe(null, "", "", Array.Empty<string>(), Loc.TF("Chưa thấy FFmpeg. Chép ffmpeg.exe vào {0} (hoặc cài vào PATH) rồi kiểm tra lại.", SearchDirs().Last()));
        try
        {
            string ver = ParseVersion(Run(exe, "-hide_banner -version"));
            var listed = ParseEncoders(Run(exe, "-hide_banner -encoders", 15000));
            // "ffmpeg -encoders" liệt kê cả bộ mã hoá của card mà máy KHÔNG có (bản build đầy đủ luôn ghi NVENC/QSV/AMF), nên phải thử mã hoá thật
            var enc = listed.Where(e => e == Software || EncoderWorks(exe, e)).ToArray();
            string best = BestEncoder(enc);
            if (ver.Length == 0) return new Probe(exe, "", "", enc, Loc.T("File này không phải FFmpeg hoặc không chạy được: ") + exe);
            if (best.Length == 0) return new Probe(exe, ver, "", enc, Loc.T("FFmpeg này không có bộ mã hoá H.264 (cần bản có libx264 hoặc NVENC/QSV/AMF)."));
            return new Probe(exe, ver, best, enc.Where(e => e != Software).ToArray(), "");
        }
        catch (Exception ex)
        {
            Logger.Error("Dò FFmpeg lỗi", ex);
            return new Probe(exe, "", "", Array.Empty<string>(), Loc.T("Không chạy được FFmpeg: ") + ex.Message);
        }
    }

    /// <summary>Thử mã hoá vài khung hình đen bằng bộ mã hoá này; chạy được (mã thoát 0) thì máy có phần cứng tương ứng.</summary>
    public static bool EncoderWorks(string exe, string encoder)
    {
        try
        {
            var (log, code) = RunArgsWithCode(exe, EncoderTestArgs(encoder), 15000);
            if (code != 0) Logger.Info($"Bộ mã hoá {encoder} không chạy được trên máy này: {LiveSetup.Tail(log, 300)}");
            return code == 0;
        }
        catch (Exception ex) { Logger.Error("Thử bộ mã hoá " + encoder + " lỗi", ex); return false; }
    }

    public static string[] EncoderTestArgs(string encoder) => new[]
    {
        "-hide_banner", "-loglevel", "error", "-f", "lavfi", "-i", "color=c=black:s=1280x720:r=30:d=0.5",
        "-frames:v", "5", "-pix_fmt", "yuv420p", "-c:v", encoder, "-f", "null", "-",
    };

    /// <summary>Liệt kê máy quay, thiết bị thu HDMI, micro qua DirectShow (chỉ Windows).</summary>
    public static List<Device> Devices(string exe)
    {
        if (!OperatingSystem.IsWindows()) return new List<Device>();
        return ParseDevices(Run(exe, "-hide_banner -list_devices true -f dshow -i dummy", 12000));
    }
}
