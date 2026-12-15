using System.Globalization;
using System.Text.RegularExpressions;

namespace TrinhChieu.Services;

/// <summary>9.3a: dựng lệnh FFmpeg để app TỰ PHÁT lên YouTube / Facebook (RTMPS), không qua OBS. Lớp này chỉ tính toán (kiểm tra địa chỉ và khoá,
/// chọn tham số bộ mã hoá, dựng dòng lệnh, che khoá trước khi ghi nhật ký); chạy tiến trình là việc của <see cref="LiveStreamer"/> (9.3b).
///
/// Thiết kế (để đổi slide / bố cục lúc đang phát không ngắt luồng, xem <see cref="LiveLayout.StreamGraph"/>):
///  - Chỉ MỘT tiến trình FFmpeg chạy suốt buổi phát. Đầu vào: máy quay (nếu có), tiếng (micro, tiếng từ điện thoại, hoặc im lặng), và một ống rawvideo RGBA
///    (khung phủ) do app ghi vào stdin. Đổi slide hay bố cục chỉ là app ghi khung phủ mới vào ống; FFmpeg và kết nối RTMPS không bị đụng tới.
///  - Mọi đầu vào dùng đồng hồ treo tường (-use_wallclock_as_timestamps) và -copyts để tiếng, hình, khung phủ cùng một trục thời gian;
///    trong đồ thị dời về gần 0 bằng t0.
///  - Khoá luồng nằm trong địa chỉ đầu ra nên có trong dòng lệnh: mọi chỗ ghi nhật ký phải qua <see cref="Redact"/>.</summary>
public static class LiveStream
{
    /// <summary>Số khung phủ gửi mỗi giây. Khung phủ ít hơn khung hình máy quay nên FFmpeg phải chờ khung phủ kế tiếp mới ghép được:
    /// mỗi khung hình trễ tối đa 1/OverlayFps giây (100 ms ở 10), cũng là độ trễ lớn nhất khi đổi bố cục.</summary>
    public const int OverlayFps = 10;

    public sealed record Spec(int Width, int Height, int Fps, int VideoKbps, int AudioKbps);

    public static int NormalizeQuality(int q) => q == 720 ? 720 : 1080;

    /// <summary>Thông số phát. 1080p30 ở 4500 kbps và 720p30 ở 2500 kbps: giữa mức YouTube khuyến nghị, chịu được đường truyền nhà thờ.</summary>
    public static Spec SpecFor(int quality) =>
        NormalizeQuality(quality) == 720 ? new Spec(1280, 720, 30, 2500, 128) : new Spec(1920, 1080, 30, 4500, 128);

    // ---- địa chỉ máy chủ và khoá luồng ----

    public sealed record Preset(string Name, string Url, string Note);

    public static readonly Preset[] Presets =
    {
        new("YouTube", "rtmps://a.rtmps.youtube.com:443/live2", "YouTube Studio > Phát trực tiếp > Phát trực tiếp bằng phần mềm: chép \"Khoá luồng\" (Stream key)."),
        new("Facebook", "rtmps://live-api-s.facebook.com:443/rtmp/", "Facebook > Video trực tiếp > Phần mềm phát trực tiếp: chép \"Khoá luồng\"; khoá của Facebook chỉ dùng được một lần, mỗi buổi phải lấy khoá mới."),
    };

    static readonly string[] Schemes = { "rtmps", "rtmp" };

    /// <summary>Kiểm tra địa chỉ máy chủ và khoá. Trả về lý do lỗi bằng tiếng Việt, hoặc "" nếu dùng được.</summary>
    public static string ValidateTarget(string url, string key)
    {
        url = (url ?? "").Trim(); key = (key ?? "").Trim();
        if (url.Length == 0) return Loc.T("Chưa có địa chỉ máy chủ phát. Chọn YouTube hoặc Facebook, hoặc dán địa chỉ bắt đầu bằng rtmps://");
        if (url.Any(ch => char.IsWhiteSpace(ch) || char.IsControl(ch))) return Loc.T("Địa chỉ máy chủ không được có dấu cách hay ký tự lạ. Chép lại đúng từ trang của YouTube hoặc Facebook.");
        if (!Uri.TryCreate(url, UriKind.Absolute, out var u)) return Loc.T("Địa chỉ máy chủ chưa đúng. Ví dụ: rtmps://a.rtmps.youtube.com:443/live2");
        if (!Schemes.Contains(u.Scheme.ToLowerInvariant())) return Loc.T("Địa chỉ máy chủ phải bắt đầu bằng rtmps:// (hoặc rtmp://).");
        if (u.Host.Length == 0) return Loc.T("Thiếu tên máy chủ trong địa chỉ.");
        if (key.Length == 0) return Loc.T("Chưa có khoá luồng. Lấy khoá trên trang tạo buổi phát của YouTube hoặc Facebook.");
        if (key.Any(ch => char.IsWhiteSpace(ch) || char.IsControl(ch))) return Loc.T("Khoá luồng không được có dấu cách hay xuống dòng. Chép lại cho đủ, đừng chép thừa.");
        if (key.Contains("://")) return Loc.T("Ô khoá luồng đang chứa cả địa chỉ. Khoá luồng chỉ là chuỗi chữ và số (vd abcd-efgh-ijkl-mnop).");
        return "";
    }

    /// <summary>Cảnh báo (không cấm): rtmp:// không mã hoá nên khoá luồng đi trên mạng dưới dạng rõ.</summary>
    public static string Warn(string url) =>
        url != null && url.TrimStart().StartsWith("rtmp://", StringComparison.OrdinalIgnoreCase)
            ? Loc.T("Địa chỉ rtmp:// không mã hoá: khoá luồng đi trên mạng dưới dạng rõ. Nên dùng rtmps:// nếu nơi phát có.")
            : "";

    /// <summary>Địa chỉ đầy đủ FFmpeg phát tới: máy chủ + "/" + khoá. CÓ KHOÁ, không được ghi ra nhật ký.</summary>
    public static string FullUrl(string url, string key) => (url ?? "").Trim().TrimEnd('/') + "/" + (key ?? "").Trim();

    /// <summary>Người dùng hay dán cả "địa chỉ/khoá" vào ô địa chỉ. Nếu nhận ra đúng kiểu của YouTube (/live2/KHOÁ) hoặc Facebook (/rtmp/KHOÁ) thì tách ra.</summary>
    public static bool TrySplit(string full, out string url, out string key)
    {
        url = ""; key = "";
        full = (full ?? "").Trim();
        var m = Regex.Match(full, @"^(rtmps?://[^/\s]+/(?:live2|rtmp|live|app))/([^/\s]+)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        if (!m.Success) return false;
        url = m.Groups[1].Value; key = m.Groups[2].Value;
        return true;
    }

    // ---- che bí mật khỏi nhật ký ----

    static readonly Regex Creds = new(@"(?<=://)[^/@\s]+(?=@)", RegexOptions.CultureInvariant);
    static readonly Regex RtmpKey = new(@"(rtmps?://[^/\s'""]+/[^/\s'""]+/)[^\s'""]+", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

    /// <summary>Thay mọi bí mật trong <paramref name="text"/> bằng ***: các chuỗi đã biết (khoá, địa chỉ camera có mật khẩu), tên:mật khẩu trong địa chỉ,
    /// và phần cuối của địa chỉ rtmp(s):// (nơi khoá nằm). Dùng cho MỌI thứ ghi ra nhật ký hay hiện cho người dùng từ FFmpeg.</summary>
    public static string Redact(string text, params string[] secrets)
    {
        if (string.IsNullOrEmpty(text)) return text ?? "";
        foreach (var s in secrets)
            if (!string.IsNullOrEmpty(s) && s.Length >= 4) text = text.Replace(s, "***", StringComparison.Ordinal);
        text = Creds.Replace(text, "***");
        return RtmpKey.Replace(text, "$1***");
    }

    // ---- bộ mã hoá ----

    static string I(int v) => v.ToString(CultureInfo.InvariantCulture);

    /// <summary>Định dạng điểm ảnh cuối đồ thị: QSV cần nv12, còn lại yuv420p.</summary>
    public static string PixFmt(string encoder) => encoder == "h264_qsv" ? "nv12" : "yuv420p";

    public static bool IsHardware(string encoder) => FfmpegInfo.HardwareOrder.Contains(encoder);

    /// <summary>Tham số bộ mã hoá hình. Tốc độ bit cố định (CBR) vì livestream cần ổn định hơn là đẹp; khung chính mỗi 2 giây (YouTube yêu cầu không quá 4 giây);
    /// không dùng khung B ở card (đỡ trễ, đỡ lỗi trên card cũ).</summary>
    public static string[] EncoderArgs(string encoder, Spec s)
    {
        string b = I(s.VideoKbps) + "k", buf = I(s.VideoKbps * 2) + "k";
        int g = s.Fps * 2;
        switch (encoder)
        {
            case "h264_nvenc":
                return new[] { "-c:v", "h264_nvenc", "-preset", "p4", "-tune", "ll", "-rc", "cbr", "-b:v", b, "-maxrate", b, "-bufsize", buf, "-profile:v", "high", "-g", I(g), "-bf", "0" };
            case "h264_qsv":
                return new[] { "-c:v", "h264_qsv", "-preset", "veryfast", "-b:v", b, "-maxrate", b, "-bufsize", buf, "-profile:v", "high", "-g", I(g), "-bf", "0", "-look_ahead", "0" };
            case "h264_amf":
                return new[] { "-c:v", "h264_amf", "-usage", "lowlatency", "-quality", "speed", "-rc", "cbr", "-b:v", b, "-maxrate", b, "-bufsize", buf, "-profile:v", "high", "-g", I(g), "-bf", "0" };
            default:
                return new[] { "-c:v", "libx264", "-preset", "veryfast", "-b:v", b, "-maxrate", b, "-bufsize", buf, "-profile:v", "high", "-g", I(g), "-keyint_min", I(g), "-sc_threshold", "0" };
        }
    }

    public static string[] AudioEncoderArgs(Spec s) => new[] { "-c:a", "aac", "-b:a", I(s.AudioKbps) + "k", "-ar", "48000", "-ac", "2" };

    // ---- dựng dòng lệnh ----

    /// <summary>Chỉ dùng khi chạy thử (không có máy quay hay thẻ âm thanh thật): thay đầu vào hoặc đích bằng nguồn giả.</summary>
    public sealed class Hooks
    {
        /// <summary>Đối số mở nguồn hình thay cho máy quay (vd -re -f lavfi -i testsrc2=...). Tự thêm -use_wallclock_as_timestamps trước.</summary>
        public string[]? CameraInput { get; set; }
        public string[]? AudioInput { get; set; }
        /// <summary>Địa chỉ đầu ra thay cho máy chủ thật (vd file .flv, hoặc rtmp://127.0.0.1:...).</summary>
        public string? Target { get; set; }
        /// <summary>9.5: ngưỡng đo tải khác mặc định (chỉ dùng khi chạy thử, để không phải làm máy quá tải thật).</summary>
        public LiveLoad.Limits? LoadLimits { get; set; }
    }

    /// <param name="Args">Đối số truyền nguyên vẹn cho FFmpeg (từng tham số riêng, không qua shell).</param>
    /// <param name="Target">Địa chỉ đầu ra ĐẦY ĐỦ (có khoá). Bí mật.</param>
    /// <param name="Secrets">Mọi chuỗi bí mật có trong <paramref name="Args"/>, để <see cref="Redact"/>.</param>
    public sealed record Plan(string[] Args, string Target, Spec Spec, string Encoder, bool HasCamera, string AudioSource, string[] Secrets);

    /// <summary>Dựng đối số FFmpeg phát. <paramref name="t0"/> là đồng hồ treo tường (giây từ 1970) lúc bắt đầu; mọi mốc thời gian được dời đi bấy nhiêu.</summary>
    /// <param name="record">9.4b: TÊN file .ts ghi dự phòng (không kèm thư mục; FFmpeg phải chạy với thư mục làm việc là thư mục ghi), null = không ghi.</param>
    /// <param name="recordOnly">9.4b: chỉ ghi file, không phát (dùng trong lúc chờ nối lại mạng).</param>
    public static Plan BuildArgs(LiveSetup.Config c, string encoder, double t0, Hooks? h = null, string? record = null, bool recordOnly = false)
    {
        var spec = SpecFor(c.Quality);
        string key = c.StreamKey;
        string target = h?.Target ?? FullUrl(c.StreamUrl, key);
        var a = new List<string>
        {
            "-hide_banner", "-y", "-loglevel", "info", "-nostats", "-stats_period", "2", "-progress", "pipe:1",
            "-copyts",
        };
        var secrets = new List<string>();
        if (key.Length > 0) secrets.Add(key);
        if (c.NetUrl.Length > 0) secrets.Add(c.NetUrl);

        int idx = 0;
        int? cam = null;
        bool hasCam = h?.CameraInput != null || LiveSetup.HasVideo(c);
        if (hasCam)
        {
            if (c.NetAudio && c.NetUrl.Length > 0) a.AddRange(new[] { "-thread_queue_size", "1024" });   // tiếng đi chung đường với hình điện thoại
            a.AddRange(new[] { "-use_wallclock_as_timestamps", "1" });
            a.AddRange(h?.CameraInput ?? LiveSetup.VideoInputArgs(c));
            cam = idx++;
        }

        string audioSrc, audioFilter; int audioIn;
        bool mic = h?.AudioInput != null || c.AudioName.Length > 0 || c.AudioAlt.Length > 0;
        string t0s = t0.ToString("F6", CultureInfo.InvariantCulture);
        if (mic)
        {
            // hàng đợi dài: mốc giờ được gán lúc ĐỌC, hàng đợi ngắn mà đầy thì tiếng bị đọc muộn và sai giờ (đã gặp khi bù trễ tiếng)
            a.AddRange(new[] { "-thread_queue_size", "1024", "-use_wallclock_as_timestamps", "1" });
            a.AddRange(h?.AudioInput ?? new[] { "-f", "dshow", "-audio_buffer_size", "50", "-i", LiveSetup.DshowArg("audio", c.AudioName, c.AudioAlt) });
            audioSrc = "micro";
            audioIn = idx++;
            audioFilter = $"asetpts=PTS-{t0s}/TB,aresample=async=1000";
        }
        else if (c.NetAudio && cam is int ci && c.NetUrl.Length > 0)
        {
            audioSrc = "điện thoại";
            audioIn = ci;
            audioFilter = $"asetpts=PTS-{t0s}/TB,aresample=async=1000";
        }
        else
        {
            // Không có tiếng thật vẫn phát một đường tiếng im lặng: Facebook từ chối luồng không có tiếng, YouTube hay báo thiếu tiếng.
            a.AddRange(new[] { "-re", "-f", "lavfi", "-i", "anullsrc=r=48000:cl=stereo" });
            audioSrc = "im lặng";
            audioIn = idx++;
            audioFilter = $"asetpts=(time(0)-{t0s})/TB,aresample=async=1000";
        }

        // 9.4c: bù lệch đã đo, chỉ cho tiếng thật. Dịch mốc SAU aresample: dịch trước thì số dương làm tiếng lệch đi vài giây (đã gặp khi thử)
        int delay = LiveSync.Clamp(c.AudioDelayMs);
        if (delay != 0 && audioSrc != "im lặng")
            audioFilter += ",asetpts=PTS+(" + (delay / 1000.0).ToString("F3", CultureInfo.InvariantCulture) + ")/TB";

        a.AddRange(new[] { "-f", "rawvideo", "-pixel_format", "rgba", "-video_size", $"{I(spec.Width)}x{I(spec.Height)}", "-framerate", I(LiveStream.OverlayFps),
                           "-use_wallclock_as_timestamps", "1", "-i", "pipe:0" });
        int ov = idx++;

        // Tiếng đi bộ lọc RIÊNG (-af), không nằm chung đồ thị với hình: chung đồ thị thì khi khung phủ hết, nhánh tiếng (vô tận) giữ đồ thị sống
        // và -shortest không kết thúc được (đã gặp khi thử: FFmpeg treo sau khi đóng ống).
        string graph = LiveLayout.StreamGraph(spec.Width, spec.Height, spec.Fps, PixFmt(encoder), t0, cam, ov);
        a.AddRange(new[] { "-filter_complex", graph, "-map", "[vout]", "-map", I(audioIn) + ":a", "-af", audioFilter });
        a.AddRange(EncoderArgs(encoder, spec));
        a.AddRange(AudioEncoderArgs(spec));
        // -shortest: tiếng (micro, anullsrc) không bao giờ hết; khi đóng ống khung phủ thì HÌNH hết, và phải kết thúc luôn thay vì chờ mãi tiếng.
        a.Add("-shortest");
        bool verify = h?.Target == null && c.TlsVerify && c.StreamUrl.Trim().StartsWith("rtmps://", StringComparison.OrdinalIgnoreCase);
        if (recordOnly && record != null)
            a.AddRange(new[] { "-f", "mpegts", record });
        else if (record != null)
        {
            // 9.4b: MỘT lần mã hoá, hai nơi nhận. Nhánh mạng phải ghi rõ onfail=abort: không ghi thì FFmpeg có thể lặng lẽ chạy tiếp chỉ để ghi file
            // (đã gặp khi thử), người chiếu tưởng đang lên sóng. Nhánh file onfail=ignore: đĩa đầy không được làm đứt buổi phát.
            // tls_verify phải đặt trong ngoặc của nhánh mạng, đặt chung bên ngoài thì bị bỏ qua (đã thử).
            a.AddRange(new[] { "-flags:v", "+global_header", "-flags:a", "+global_header", "-f", "tee" });
            string escaped = TeeEscape(target);
            a.Add("[f=flv:flvflags=no_duration_filesize:onfail=abort" + (verify ? ":tls_verify=1" : "") + "]" + escaped + "|[f=mpegts:onfail=ignore]" + record);
            if (h?.Target == null && escaped != target) { secrets.Add(escaped); secrets.Add(TeeEscape(key)); }
        }
        else
        {
            a.AddRange(new[] { "-f", "flv", "-flvflags", "no_duration_filesize" });
            if (verify) a.AddRange(new[] { "-tls_verify", "1" });
            a.Add(target);
        }
        if (h?.Target == null) secrets.Add(target);
        return new Plan(a.ToArray(), target, spec, encoder, hasCam, audioSrc, secrets.ToArray());
    }

    /// <summary>9.4b: thoát các ký tự mà bộ ghép "tee" của FFmpeg hiểu riêng.</summary>
    public static string TeeEscape(string s) => s.Replace("\\", "\\\\").Replace("'", "\\'").Replace("|", "\\|");

    /// <summary>Dòng lệnh đã che bí mật, để ghi nhật ký.</summary>
    public static string Describe(Plan p) => Redact(string.Join(' ', p.Args.Select(x => x.Contains(' ') ? "\"" + x + "\"" : x)), p.Secrets);

    // ---- lời giải thích lỗi khi phát ----

    /// <summary>Đoán lý do từ nhật ký lỗi của FFmpeg khi phát và nói bằng tiếng Việt dễ hiểu. Đã che bí mật ở nơi gọi.</summary>
    public static string ExplainError(string log)
    {
        string l = (log ?? "").ToLowerInvariant();
        if (l.Contains("certificate") || l.Contains("ssl") && l.Contains("verif") || l.Contains("tls") && l.Contains("verif") || l.Contains("sec_e_untrusted_root") || l.Contains("unable to get local issuer"))
            return Loc.T("Không xác minh được chứng chỉ của máy chủ phát (RTMPS). Kiểm tra giờ và ngày của máy tính cho đúng. Nếu vẫn lỗi, bản FFmpeg này thiếu chứng chỉ gốc: dùng bản build của gyan.dev, hoặc tắt \"Kiểm tra chứng chỉ\" trong hộp phát (chỉ khi chắc địa chỉ đúng).");
        if (l.Contains("403") || l.Contains("forbidden") || l.Contains("authentication") || l.Contains("publish") && l.Contains("denied") || l.Contains("rtmp_publish") || l.Contains("netstream.publish.badname") || l.Contains("badname"))
            return Loc.T("Máy chủ từ chối khoá luồng. Khoá sai, đã hết hạn, hoặc buổi phát chưa được tạo. Facebook: khoá chỉ dùng được một lần, hãy lấy khoá mới; YouTube: kiểm tra đã tạo buổi phát và chép đúng khoá.");
        if (l.Contains("connection refused") || l.Contains("connection timed out") || l.Contains("network is unreachable") || l.Contains("no route to host") || l.Contains("timed out") || l.Contains("could not resolve") || l.Contains("name or service not known") || l.Contains("failed to resolve") || l.Contains("nodename nor servname"))
            return Loc.T("Không nối được tới máy chủ phát. Kiểm tra mạng có internet không, địa chỉ máy chủ có đúng không, và tường lửa hay modem có chặn cổng 443 (hoặc 1935) không.");
        if (l.Contains("broken pipe") || l.Contains("connection reset") || l.Contains("error writing trailer") || l.Contains("io error") && l.Contains("rtmp"))
            return Loc.T("Máy chủ ngắt kết nối giữa chừng. Thường do mạng yếu hoặc buổi phát đã bị kết thúc phía YouTube/Facebook.");
        if (l.Contains("no nvenc capable devices") || l.Contains("cannot load nvcuda") || l.Contains("openencodesessionex failed") || l.Contains("nvenc") && l.Contains("error"))
            return Loc.T("Card NVIDIA không chạy được bộ mã hoá (NVENC). Cập nhật driver card, hoặc dùng mã hoá bằng CPU.");
        if (l.Contains("mfx") && (l.Contains("error") || l.Contains("failed")) || l.Contains("qsv") && l.Contains("error"))
            return Loc.T("Card Intel không chạy được bộ mã hoá (QSV). Cập nhật driver đồ hoạ, hoặc dùng mã hoá bằng CPU.");
        if (l.Contains("amf") && (l.Contains("error") || l.Contains("failed") || l.Contains("dll")))
            return Loc.T("Card AMD không chạy được bộ mã hoá (AMF). Cập nhật driver card, hoặc dùng mã hoá bằng CPU.");
        if (l.Contains("unknown encoder") || l.Contains("encoder not found"))
            return Loc.T("Bản FFmpeg này không có bộ mã hoá H.264 cần dùng. Dùng bản FFmpeg đầy đủ (gyan.dev, bản \"full\" hoặc \"essentials\").");
        return LiveSetup.ExplainKnown(log ?? "", "máy quay hoặc micro") ?? Loc.T("Phát không được. Chi tiết đã ghi vào nhật ký.");
    }

    /// <summary>Lỗi do bộ mã hoá phần cứng (đáng thử lại bằng CPU), khác lỗi mạng hay khoá (thử lại bằng CPU cũng vô ích).</summary>
    public static bool IsEncoderFailure(string log)
    {
        string l = (log ?? "").ToLowerInvariant();
        return l.Contains("no nvenc capable devices") || l.Contains("cannot load nvcuda") || l.Contains("openencodesessionex failed") || l.Contains("nvenc") && l.Contains("error")
            || l.Contains("mfx") && (l.Contains("error") || l.Contains("failed")) || l.Contains("qsv") && l.Contains("error")
            || l.Contains("amf") && (l.Contains("error") || l.Contains("failed") || l.Contains("dll"))
            || l.Contains("error initializing output stream") || l.Contains("error while opening encoder") || l.Contains("could not open encoder")
            || l.Contains("unknown encoder") || l.Contains("incorrect codec parameters") || l.Contains("unable to parse option value") || l.Contains("error setting option");
    }
}
