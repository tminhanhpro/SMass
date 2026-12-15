using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace TrinhChieu.Services;

/// <summary>9.1b: máy quay và micro đã chọn cho chế độ tự phát (không qua OBS). Lưu ở %AppData%\TrinhChieu\live.json
/// (không nằm trong gói sao lưu, vì tên thiết bị chỉ đúng trên máy này). Lưu tên thiết bị, bố cục (9.2) và nơi phát: địa chỉ máy chủ + khoá luồng cất mã hoá (9.3).</summary>
public static class LiveSetup
{
    public sealed class Config
    {
        public string VideoName { get; set; } = "";   // rỗng = không dùng máy quay (chỉ phát slide)
        public string VideoAlt { get; set; } = "";    // tên thay thế của DirectShow, dùng khi tên hiển thị trùng hoặc đổi
        public string AudioName { get; set; } = "";   // rỗng = không dùng micro
        public string AudioAlt { get; set; } = "";
        /// <summary>9.1c: địa chỉ mạng của camera điện thoại (rtsp://, http://...). Có địa chỉ thì dùng nó thay cho máy quay ở VideoName. Cất mã hoá vì có thể kèm mật khẩu.</summary>
        public string NetUrlProtected { get; set; } = "";
        [JsonIgnore]
        public string NetUrl
        {
            get => SecretText.Unprotect(NetUrlProtected);
            set => NetUrlProtected = string.IsNullOrWhiteSpace(value) ? "" : SecretText.Protect(value.Trim());
        }
        /// <summary>9.1c: lấy cả tiếng từ luồng của điện thoại (khi không chọn micro riêng).</summary>
        public bool NetAudio { get; set; }
        /// <summary>9.2: bố cục hình khi tự phát: "camera" (toàn máy quay), "slide" (toàn slide), "bottom" (slide ở đáy). Xem <see cref="LiveLayout"/>.</summary>
        public string Layout { get; set; } = "bottom";
        /// <summary>9.2: chiều cao dải slide ở đáy, theo phần trăm chiều cao màn (25 đến 50).</summary>
        public int BottomPercent { get; set; } = LiveLayout.DefaultPercent;

        /// <summary>9.3: địa chỉ máy chủ phát (không có khoá), vd rtmps://a.rtmps.youtube.com:443/live2. Không phải bí mật nên lưu rõ.</summary>
        public string StreamUrl { get; set; } = "";
        /// <summary>9.3: khoá luồng, CẤT MÃ HOÁ (DPAPI) như mật khẩu OBS và địa chỉ camera. Không bao giờ ghi ra nhật ký.</summary>
        public string StreamKeyProtected { get; set; } = "";
        [JsonIgnore]
        public string StreamKey
        {
            get => SecretText.Unprotect(StreamKeyProtected);
            set => StreamKeyProtected = string.IsNullOrWhiteSpace(value) ? "" : SecretText.Protect(value.Trim());
        }
        /// <summary>9.3: chiều cao hình phát: 1080 hoặc 720 (máy yếu, mạng yếu). 9.5 sẽ tự hạ khi máy quá tải.</summary>
        public int Quality { get; set; } = 1080;
        /// <summary>9.3: kiểm tra chứng chỉ của máy chủ RTMPS. Chỉ tắt khi bản FFmpeg báo lỗi chứng chỉ mà chắc chắn địa chỉ đúng.</summary>
        public bool TlsVerify { get; set; } = true;
        /// <summary>9.4b: ghi một bản dự phòng trên máy trong lúc phát. Mặc định tắt vì tốn đĩa (1080p khoảng 2 GB mỗi giờ).</summary>
        public bool Record { get; set; }
        /// <summary>9.4c: số mili giây làm trễ tiếng khi phát (âm = cho tiếng sớm lên). Đo ở <see cref="LiveSync"/>.</summary>
        public int AudioDelayMs { get; set; }
        /// <summary>9.4b: thư mục ghi; rỗng = Video\\SMass (xem <see cref="LiveRecording.DefaultDir"/>).</summary>
        public string RecordDir { get; set; } = "";
        /// <summary>9.5: dấu máy (bộ mã hoá + số nhân, xem <see cref="LiveLoad.Signature"/>) đã được báo "máy yếu, đã chọn 720p". Còn trùng dấu mà người dùng chọn lại 1080p thì
        /// app chỉ nhắc, không tự hạ nữa. Đổi máy hoặc đổi bộ mã hoá thì dấu đổi và app đoán lại.</summary>
        public string WeakNoticeSig { get; set; } = "";

        /// <summary>9.5: bản sao nông (mọi trường đều là số, chữ, bool nên đủ). Bộ phát giữ bản sao riêng vì nó có thể tự hạ <see cref="Quality"/> giữa buổi phát.</summary>
        public Config Copy() => (Config)MemberwiseClone();
    }

    static string FilePath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "TrinhChieu", "live.json");

    public static Config Load()
    {
        try
        {
            if (File.Exists(FilePath))
            {
                var c = JsonSerializer.Deserialize<Config>(File.ReadAllText(FilePath)) ?? new Config();
                c.BottomPercent = LiveLayout.ClampPercent(c.BottomPercent == 0 ? LiveLayout.DefaultPercent : c.BottomPercent);   // file cũ (9.1) chưa có trường này, hoặc sửa tay sai
                c.Quality = LiveStream.NormalizeQuality(c.Quality);   // file cũ (9.1, 9.2) chưa có trường này (0), hoặc sửa tay sai
                return c;
            }
        }
        catch (Exception ex) { Logger.Error("Không đọc được live.json, dùng mặc định", ex); }
        return new Config();
    }

    public static void Save(Config c)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        string tmp = FilePath + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(c, new JsonSerializerOptions { WriteIndented = true }));
        File.Move(tmp, FilePath, true);
    }

    // ---- phân loại thiết bị theo tên (chỉ để gợi ý cho người dùng, không quyết định gì) ----

    public enum DeviceKind { Other, HdmiCapture, PhoneCamera, Webcam, VirtualCamera, Microphone, HdmiAudio }

    static readonly string[] Hdmi = { "cam link", "elgato", "hdmi", "capture", "avermedia", "magewell", "game capture", "usb video", "uvc", "mirabox", "ezcap", "video grabber" };
    static readonly string[] Phone = { "droidcam", "iriun", "camo", "epoccam", "ivcam", "phone link", "android", "iphone", "ip webcam", "irium" };
    static readonly string[] Virtual = { "obs virtual", "obs-camera", "virtual", "snap camera", "manycam", "xsplit", "ndi" };
    static readonly string[] Webcam = { "webcam", "web cam", "integrated camera", "facetime", "hd camera", "logitech", "c920", "c922", "c270", "brio" };

    static bool Has(string lower, string[] keys) => keys.Any(k => lower.Contains(k));

    public static DeviceKind Classify(FfmpegInfo.Device d)
    {
        string n = (d.Name ?? "").ToLowerInvariant();
        if (d.Kind == "audio")
            return Has(n, new[] { "hdmi", "capture", "cam link", "elgato", "usb audio", "line" }) && !n.Contains("microphone") && !n.Contains("micro") ? DeviceKind.HdmiAudio : DeviceKind.Microphone;
        if (Has(n, Phone)) return DeviceKind.PhoneCamera;
        if (Has(n, Virtual)) return DeviceKind.VirtualCamera;
        if (Has(n, Webcam)) return DeviceKind.Webcam;
        if (Has(n, Hdmi)) return DeviceKind.HdmiCapture;
        return DeviceKind.Other;
    }

    public static string Label(DeviceKind k) => k switch
    {
        DeviceKind.HdmiCapture => Loc.T("thiết bị thu HDMI (máy quay chuyên nghiệp)"),
        DeviceKind.PhoneCamera => Loc.T("điện thoại làm máy quay"),
        DeviceKind.Webcam => Loc.T("máy quay máy tính"),
        DeviceKind.VirtualCamera => Loc.T("camera ảo (OBS hoặc phần mềm khác)"),
        DeviceKind.Microphone => Loc.T("micro"),
        DeviceKind.HdmiAudio => Loc.T("tiếng từ thiết bị thu HDMI / đường line"),
        _ => "",
    };

    /// <summary>Tìm lại thiết bị đã chọn trong danh sách vừa quét: theo tên thay thế trước (chắc nhất), rồi theo tên hiển thị. Không thấy thì null.</summary>
    public static FfmpegInfo.Device? Find(IEnumerable<FfmpegInfo.Device> all, string kind, string name, string alt)
    {
        if (name.Length == 0 && alt.Length == 0) return null;
        var list = all.Where(d => d.Kind == kind).ToList();
        if (alt.Length > 0)
        {
            var a = list.FirstOrDefault(d => string.Equals(d.AltName, alt, StringComparison.OrdinalIgnoreCase));
            if (a != null) return a;
        }
        return name.Length == 0 ? null : list.FirstOrDefault(d => string.Equals(d.Name, name, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Đối số "video=..." cho FFmpeg. Dùng tên thay thế nếu có (không nhầm khi hai máy cùng tên); truyền như MỘT tham số, không cần dấu nháy.</summary>
    public static string DshowArg(string kind, string name, string alt) => kind + "=" + (alt.Length > 0 ? alt : name);

    // ---- máy quay: thiết bị của Windows hoặc địa chỉ mạng (điện thoại) ----

    static readonly string[] NetSchemes = { "rtsp", "rtsps", "http", "https", "rtmp" };
    /// <summary>Chỉ cho FFmpeg mở các giao thức mạng này; chặn playlist (HLS...) trỏ sang file:// hay giao thức lạ.</summary>
    public const string ProtocolWhitelist = "rtsp,rtp,udp,tcp,tls,http,https,rtmp,crypto";

    /// <summary>Kiểm tra địa chỉ mạng của camera: trả về lý do lỗi bằng tiếng Việt, hoặc "" nếu dùng được.</summary>
    public static string ValidateNetUrl(string url)
    {
        url = (url ?? "").Trim();
        if (url.Length == 0) return "";
        if (url.Any(ch => char.IsWhiteSpace(ch) || char.IsControl(ch))) return Loc.T("Địa chỉ không được có dấu cách hay ký tự lạ. Chép lại đúng từ app trên điện thoại.");
        if (!Uri.TryCreate(url, UriKind.Absolute, out var u)) return Loc.T("Địa chỉ chưa đúng. Ví dụ: rtsp://192.168.1.20:8554/live hoặc http://192.168.1.20:8080/video");
        if (!NetSchemes.Contains(u.Scheme.ToLowerInvariant())) return Loc.T("Chỉ nhận địa chỉ bắt đầu bằng rtsp://, rtsps://, http://, https:// hoặc rtmp://.");
        if (u.Host.Length == 0) return Loc.T("Thiếu địa chỉ máy (ví dụ 192.168.1.20).");
        return "";
    }

    /// <summary>Che tên và mật khẩu trong địa chỉ trước khi hiện hoặc ghi nhật ký.</summary>
    public static string MaskUrl(string url)
    {
        if (string.IsNullOrEmpty(url)) return "";
        return Regex.Replace(url, @"^([a-zA-Z][a-zA-Z0-9+.-]*://)[^/@]*@", "$1***@");
    }

    public static bool HasVideo(Config c) => c.NetUrl.Length > 0 || c.VideoName.Length > 0 || c.VideoAlt.Length > 0;

    public static string VideoLabel(Config c) => c.NetUrl.Length > 0 ? Loc.TF("điện thoại qua mạng ({0})", MaskUrl(c.NetUrl)) : c.VideoName.Length > 0 ? c.VideoName : "";

    /// <summary>Đối số FFmpeg để mở nguồn hình (và tiếng nếu NetAudio). Dùng chung cho chụp thử (9.1) và phát (9.3).</summary>
    public static string[] VideoInputArgs(Config c)
    {
        string url = c.NetUrl;
        if (url.Length > 0)
        {
            var a = new List<string> { "-protocol_whitelist", ProtocolWhitelist };
            string scheme = new Uri(url).Scheme.ToLowerInvariant();
            if (scheme.StartsWith("rtsp")) a.AddRange(new[] { "-rtsp_transport", "tcp", "-timeout", "8000000" });   // TCP ổn định hơn UDP trên Wi-Fi nhà thờ; 8 giây không có dữ liệu thì báo lỗi
            else if (scheme.StartsWith("http")) a.AddRange(new[] { "-reconnect", "1", "-reconnect_streamed", "1", "-reconnect_delay_max", "4", "-rw_timeout", "8000000" });
            a.AddRange(new[] { "-i", url });
            return a.ToArray();
        }
        return new[] { "-f", "dshow", "-rtbufsize", "64M", "-i", DshowArg("video", c.VideoName, c.VideoAlt) };
    }

    // ---- chụp thử máy quay ----

    public static string[] SnapshotArgs(Config c, string outFile) =>
        new[] { "-hide_banner", "-loglevel", "error", "-y" }
        .Concat(VideoInputArgs(c))
        .Concat(new[] { "-frames:v", "1", "-an", "-vf", "scale=640:-2", "-q:v", "3", outFile }).ToArray();

    /// <summary>Chụp một khung hình từ máy quay đã chọn vào file jpg. Trả về lý do lỗi bằng tiếng Việt, hoặc "" nếu được.</summary>
    public static string Snapshot(string exe, Config c, string outFile)
    {
        if (!HasVideo(c)) return Loc.T("Chưa chọn máy quay.");
        string bad = ValidateNetUrl(c.NetUrl);
        if (bad.Length > 0) return bad;
        try { if (File.Exists(outFile)) File.Delete(outFile); } catch { /* file cũ bị khoá: ffmpeg sẽ báo */ }
        string log = FfmpegInfo.RunArgs(exe, SnapshotArgs(c, outFile), 15000);
        if (File.Exists(outFile) && new FileInfo(outFile).Length > 500) return "";
        Logger.Info("Chụp thử máy quay không được: " + MaskUrl(Tail(log)));
        return ExplainError(log, c.NetUrl.Length > 0 ? "camera điện thoại" : "máy quay");
    }

    // ---- thử micro ----

    public static string[] VolumeArgs(Config c, int seconds) => new[]
    {
        "-hide_banner", "-nostats", "-f", "dshow", "-i", DshowArg("audio", c.AudioName, c.AudioAlt),
        "-t", seconds.ToString(), "-af", "volumedetect", "-vn", "-f", "null", "-",
    };

    public sealed record Volume(double MeanDb, double MaxDb);

    static readonly Regex MeanRx = new(@"mean_volume:\s*(-?[0-9.]+|-inf)\s*dB", RegexOptions.CultureInvariant);
    static readonly Regex MaxRx = new(@"max_volume:\s*(-?[0-9.]+|-inf)\s*dB", RegexOptions.CultureInvariant);

    static double Db(string s) => s == "-inf" ? -99 : double.Parse(s, System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>Đọc kết quả bộ lọc volumedetect của FFmpeg; null nếu không có (thiết bị không mở được).</summary>
    public static Volume? ParseVolume(string text)
    {
        var a = MeanRx.Match(text ?? ""); var b = MaxRx.Match(text ?? "");
        if (!a.Success || !b.Success) return null;
        return new Volume(Db(a.Groups[1].Value), Db(b.Groups[1].Value));
    }

    /// <summary>Lời nhận xét cho người dùng về mức micro (đỉnh âm lượng: gần 0 dB là to, dưới -40 dB là gần như im).</summary>
    public static string DescribeVolume(Volume? v)
    {
        if (v == null) return Loc.T("Không đo được. Micro đang bị app khác dùng, hoặc đã rút.");
        if (v.MaxDb <= -60) return Loc.TF("Gần như không có tiếng (đỉnh {0} dB). Kiểm tra micro đã bật chưa, đã cắm đúng chưa, hoặc nút tắt tiếng trên mixer.", v.MaxDb.ToString("0"));
        if (v.MaxDb < -30) return Loc.TF("Tiếng RẤT NHỎ (đỉnh {0} dB). Tăng âm lượng micro hoặc đến gần hơn.", v.MaxDb.ToString("0"));
        if (v.MaxDb < -12) return Loc.TF("Tiếng vừa, nghe rõ (đỉnh {0} dB).", v.MaxDb.ToString("0"));
        if (v.MaxDb < -1) return Loc.TF("Tiếng to, vẫn còn chỗ dư (đỉnh {0} dB).", v.MaxDb.ToString("0"));
        return Loc.TF("Tiếng QUÁ TO, bị vỡ (đỉnh {0} dB). Giảm âm lượng micro.", v.MaxDb.ToString("0"));
    }

    /// <summary>Đo micro trong vài giây. Trả về (nhận xét, có đo được không).</summary>
    public static (string Text, bool Ok) TestMic(string exe, Config c, int seconds = 3)
    {
        if (c.AudioName.Length == 0 && c.AudioAlt.Length == 0) return (Loc.T("Chưa chọn micro."), false);
        string log = FfmpegInfo.RunArgs(exe, VolumeArgs(c, seconds), (seconds + 12) * 1000);
        var v = ParseVolume(log);
        if (v == null) { Logger.Info("Thử micro không được: " + Tail(log)); return (ExplainError(log, "micro"), false); }
        return (DescribeVolume(v), true);
    }

    /// <summary>Đoán lý do từ nhật ký lỗi của FFmpeg và nói bằng tiếng Việt dễ hiểu.</summary>
    public static string ExplainError(string log, string what) =>
        ExplainKnown(log, what) ?? Loc.TF("Không dùng được {0}. Chi tiết đã ghi vào nhật ký.", Loc.T(what));

    /// <summary>Như <see cref="ExplainError"/> nhưng trả null khi không nhận ra lỗi (để nơi gọi tự nói câu chung của mình, không phải so chữ).</summary>
    public static string? ExplainKnown(string log, string what)
    {
        string w = Loc.T(what);
        string l = (log ?? "").ToLowerInvariant();
        if (l.Contains("401 unauthorized") || l.Contains("authorization failed") || l.Contains("unauthorized"))
            return Loc.T("Điện thoại từ chối vì sai tên hoặc mật khẩu. Kiểm tra lại trong app trên điện thoại.");
        if (l.Contains("connection refused") || l.Contains("connection timed out") || l.Contains("network is unreachable") || l.Contains("no route to host") || l.Contains("timed out"))
            return Loc.T("Không nối được tới điện thoại. Kiểm tra: điện thoại và máy tính cùng Wi-Fi, app camera trên điện thoại đang chạy và đang phát, địa chỉ và cổng đúng, Windows Firewall không chặn.");
        if (l.Contains("404 not found") || l.Contains("server returned 404"))
            return Loc.T("Điện thoại có trả lời nhưng không có luồng ở địa chỉ này. Kiểm tra đoạn đuôi của địa chỉ (ví dụ /live hay /video).");
        if (l.Contains("could not run graph") || l.Contains("i/o error") || l.Contains("could not find video device") || l.Contains("could not find audio device"))
            return Loc.TF("Không mở được {0}. Có thể đã rút ra, hoặc tên đã đổi: bấm \"Quét lại\" rồi chọn lại.", w);
        if (l.Contains("device or resource busy") || l.Contains("already in use") || l.Contains("could not set video options") || l.Contains("could not set audio options"))
            return Loc.TF("{0} đang bị phần mềm khác dùng (Zoom, OBS, ứng dụng Camera...). Đóng chúng rồi thử lại.", Cap(w));
        if (l.Contains("permission denied") || l.Contains("access is denied"))
            return Loc.TF("Windows không cho app dùng {0}. Vào Cài đặt Windows > Quyền riêng tư > {1} và bật cho ứng dụng trên máy tính.", w, what == "micro" ? Loc.T("Micrô") : "Camera");
        if (l.Contains("unknown input format") || l.Contains("dshow"))
            return Loc.T("Bản FFmpeg này không đọc được thiết bị của Windows (thiếu DirectShow). Dùng bản FFmpeg build cho Windows (gyan.dev hoặc BtbN).");
        return null;
    }

    /// <summary>Phần cuối nhật ký FFmpeg (đủ để chẩn đoán, không dài làm đầy file log).</summary>
    public static string Tail(string log, int max = 600)
    {
        log = (log ?? "").Trim();
        return log.Length <= max ? log : "…" + log[^max..];
    }

    static string Cap(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s[1..];
}
