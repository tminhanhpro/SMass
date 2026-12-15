using Avalonia.Platform;

namespace TrinhChieu.Services;

/// <summary>Phép thử nhỏ cho chế độ --smoke (các bước 9.1b, 9.1c, 9.2, 9.3a, 9.3b, 9.3c, 10.3, 10.4b, 10.6, 12.4c, 12.7a, 12.7c, 13.5d). Trả về chuỗi rỗng nếu đạt, ngược lại liệt kê từng lỗi.</summary>
public static class SmokeChecks
{
    public static string Run()
    {
        Loc.ForceLang("vi");   // 14.7: các câu so chữ tiếng Việt trong tự kiểm tra luôn chạy ở Tiếng Việt
        var bad = new List<string>();
        void Check(string name, Func<string> test)
        {
            try { string r = test(); if (r.Length > 0) bad.Add($"{name}: {r}"); }
            catch (Exception ex) { bad.Add($"{name}: {ex.GetType().Name} {ex.Message}"); }
        }

        // 10.4b: file hướng dẫn một trang phải nằm trong exe (nếu Link trong csproj không có tác dụng thì lỗi ở đây)
        Check("Hướng dẫn một trang", () =>
        {
            using var s = AssetLoader.Open(new Uri("avares://TrinhChieu/Assets/huong-dan-1-trang.html"));
            using var r = new StreamReader(s);
            string t = r.ReadToEnd();
            if (t.Length < 1000) return "file quá ngắn (" + t.Length + " ký tự)";
            if (!t.Contains("<html", StringComparison.OrdinalIgnoreCase)) return "không phải trang HTML";
            return "";
        });

        // 14.9d: bản English cũng phải nằm trong exe
        Check("Hướng dẫn một trang English", () =>
        {
            using var s = AssetLoader.Open(new Uri("avares://TrinhChieu/Assets/quick-guide-1-page.html"));
            using var r = new StreamReader(s);
            return r.ReadToEnd().Contains("<html lang=\"en\">") ? "" : "không phải bản English";
        });

        // 10.2: so phiên bản, đọc bản phát hành, quy tắc không báo trong giờ lễ (không cần mạng)
        Check("Kiểm tra bản mới", UpdateCheck.SelfTest);

        // 10.3: kiểm ảnh QR đóng góp (tên, dung lượng, tỉ lệ), không đụng ảnh thật
        Check("QR đóng góp", DonateQr.SelfTest);

        // 12.7a: ghi thử file .pptx có video nhúng (video giả), mở lại và đọc XML
        Check("Chèn video vào slide", VideoSlide.SelfTest);

        // 12.7c: nhắc dung lượng gói lễ
        Check("Dung lượng gói lễ", ServicePackage.SelfTest);

        // 14.9c: bản English của trang điện thoại còn khớp trang gốc
        Check("Trang điện thoại English", () => PhoneLang.Check(Views.ShowView.PhonePage));

        // 12.4c: phân loại đuôi file bài
        Check("Đuôi file bài", () =>
        {
            if (!DeckKind.IsOpenXml("a.pptx") || !DeckKind.IsOpenXml("A.PPSX")) return ".pptx/.ppsx phải là Open XML";
            if (DeckKind.IsOpenXml("a.ppt") || DeckKind.IsOpenXml("a.pps") || DeckKind.IsOpenXml("")) return ".ppt/.pps không được là Open XML";
            if (!DeckKind.IsLegacy("a.ppt") || !DeckKind.IsLegacy("a.PPS") || DeckKind.IsLegacy("a.pptx")) return "IsLegacy sai";
            return "";
        });

        // 13.5d: lọc font thiếu khi mở gói lễ
        Check("Font thiếu của gói lễ", () =>
        {
            var installed = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "Arial" };
            var miss = FontChecker.MissingAmong(new[] { "arial", "Wingdings", " Be Vietnam Pro ", "Be Vietnam Pro", "" }, installed);
            if (miss.Count != 1 || miss[0] != "Be Vietnam Pro") return "kết quả sai: " + string.Join("|", miss);
            return "";
        });

        // 10.6: tạo file báo lỗi không được lỗi và không rỗng
        Check("File báo lỗi", () =>
        {
            var (zip, _) = BugReport.Build();
            return zip.Length < 100 ? "file zip rỗng" : "";
        });

        // 9.1a: đọc kết quả FFmpeg (không cần cài FFmpeg)
        Check("Đọc kết quả FFmpeg", () =>
        {
            string newer = "[dshow @ 0000020a1b2c3d40] \"Cam Link 4K\" (video)\r\n[dshow @ 0000020a1b2c3d40]   Alternative name \"@device_pnp_x\"\r\n[dshow @ 0000020a1b2c3d40] \"Micro (USB)\" (audio)\r\n";
            var d = FfmpegInfo.ParseDevices(newer);
            if (d.Count != 2 || d[0].Name != "Cam Link 4K" || d[0].Kind != "video" || d[0].AltName != "@device_pnp_x" || d[1].Kind != "audio")
                return "kiểu mới sai: " + string.Join("|", d.Select(x => x.Name + "/" + x.Kind));
            string older = "[dshow @ 00000001] DirectShow video devices\n[dshow @ 00000001]  \"HD Webcam\"\n[dshow @ 00000001] DirectShow audio devices\n[dshow @ 00000001]  \"Mic\"\n";
            var o = FfmpegInfo.ParseDevices(older);
            if (o.Count != 2 || o[0].Kind != "video" || o[1].Kind != "audio") return "kiểu cũ sai";
            if (FfmpegInfo.ParseVersion("ffmpeg version 7.0.1-essentials_build Copyright") != "7.0.1-essentials_build") return "phiên bản sai";
            var enc = FfmpegInfo.ParseEncoders(" V....D libx264   H.264\n V....D h264_qsv  Intel\n A....D aac  AAC\n");
            if (enc.Length != 2 || FfmpegInfo.BestEncoder(enc) != "h264_qsv") return "bộ mã hoá sai";
            if (FfmpegInfo.BestEncoder(new[] { "libx264" }) != "libx264" || FfmpegInfo.BestEncoder(Array.Empty<string>()) != "") return "BestEncoder sai";
            return "";
        });

        // 9.1b: đọc mức micro, phân loại và tìm lại thiết bị, đối số FFmpeg (không cần FFmpeg, không cần máy quay)
        Check("Máy quay và micro (9.1b)", () =>
        {
            var v = LiveSetup.ParseVolume("[Parsed_volumedetect_0 @ 0x1] mean_volume: -21.1 dB\n[Parsed_volumedetect_0 @ 0x1] max_volume: -18.1 dB\n");
            if (v == null || Math.Abs(v.MaxDb + 18.1) > 0.01) return "đọc mức micro sai";
            var quiet = LiveSetup.ParseVolume("mean_volume: -inf dB\nmax_volume: -inf dB");
            if (quiet == null || !LiveSetup.DescribeVolume(quiet).StartsWith("Gần như không có tiếng")) return "micro im lặng sai";
            if (LiveSetup.ParseVolume("không có gì") != null) return "đọc nhầm khi không có kết quả";
            var devs = new List<FfmpegInfo.Device> { new("Cam Link 4K", "video", "@a"), new("DroidCam Source 3", "video", "@b"), new("Micro (USB)", "audio", "@m") };
            if (LiveSetup.Classify(devs[0]) != LiveSetup.DeviceKind.HdmiCapture || LiveSetup.Classify(devs[1]) != LiveSetup.DeviceKind.PhoneCamera || LiveSetup.Classify(devs[2]) != LiveSetup.DeviceKind.Microphone) return "phân loại sai";
            if (LiveSetup.Find(devs, "video", "tên cũ", "@a")?.Name != "Cam Link 4K") return "không tìm lại được theo tên thay thế";
            if (LiveSetup.Find(devs, "audio", "Cam Link 4K", "") != null) return "tìm nhầm loại";
            var a = LiveSetup.SnapshotArgs(new LiveSetup.Config { VideoName = "Cam Link 4K" }, "x.jpg");
            if (!a.Contains("video=Cam Link 4K")) return "đối số chụp thử sai";
            if (!FfmpegInfo.EncoderTestArgs("h264_nvenc").Contains("h264_nvenc")) return "đối số thử bộ mã hoá sai";
            return "";
        });

        // 9.1c: địa chỉ camera điện thoại: kiểm tra, che mật khẩu, cất mã hoá, đối số FFmpeg
        Check("Camera điện thoại (9.1c)", () =>
        {
            if (LiveSetup.ValidateNetUrl("rtsp://192.168.1.20:8554/live").Length > 0 || LiveSetup.ValidateNetUrl("http://192.168.1.20:8080/video").Length > 0) return "từ chối địa chỉ đúng";
            if (LiveSetup.ValidateNetUrl("file:///c:/windows/win.ini").Length == 0) return "để lọt địa chỉ file://";
            if (LiveSetup.ValidateNetUrl("rtsp://a b/c").Length == 0) return "để lọt địa chỉ có dấu cách";
            if (LiveSetup.MaskUrl("rtsp://admin:mk@192.168.1.5/live") != "rtsp://***@192.168.1.5/live") return "không che được mật khẩu";
            var c = new LiveSetup.Config { NetUrl = "rtsp://u:mk@10.0.0.2/live" };
            if (c.NetUrlProtected.Contains("mk") || c.NetUrl != "rtsp://u:mk@10.0.0.2/live") return "cất mã hoá địa chỉ sai";
            var a = LiveSetup.VideoInputArgs(c);
            if (!a.Contains("-protocol_whitelist") || a[^1] != "rtsp://u:mk@10.0.0.2/live") return "đối số FFmpeg sai";
            if (SecretText.Unprotect(SecretText.Protect("khoá thử")) != "khoá thử") return "SecretText không đọc lại được";
            return "";
        });

        // 9.2: bố cục hình khi tự phát (hình học, mặc định, đối số FFmpeg; không cần FFmpeg)
        Check("Bố cục hình (9.2)", () =>
        {
            var b = LiveLayout.Compute(LiveLayout.Mode.Bottom, 1920, 1080, 40);
            if (b.Band != new LiveLayout.Rect(0, 648, 1920, 432)) return "dải ở đáy sai: " + b.Band;
            if (b.Slide != new LiveLayout.Rect(576, 648, 768, 432)) return "slide ở đáy sai: " + b.Slide;
            var s = LiveLayout.Compute(LiveLayout.Mode.Slide, 1280, 720);
            if (s.Slide != new LiveLayout.Rect(0, 0, 1280, 720) || s.Camera != null) return "toàn slide sai";
            var c = LiveLayout.Compute(LiveLayout.Mode.Camera, 1280, 720);
            if (c.Camera != new LiveLayout.Rect(0, 0, 1280, 720) || c.Slide != null) return "toàn máy quay sai";
            var odd = LiveLayout.Compute(LiveLayout.Mode.Bottom, 1281, 721, 33);
            if (odd.Width % 2 != 0 || odd.Height % 2 != 0 || odd.Band!.H % 2 != 0 || odd.Slide!.W % 2 != 0 || odd.Slide.H % 2 != 0) return "kích thước lẻ";
            if (LiveLayout.ClampPercent(5) != 25 || LiveLayout.ClampPercent(99) != 50) return "giới hạn phần trăm sai";
            foreach (var m in Enum.GetValues<LiveLayout.Mode>()) if (LiveLayout.Parse(LiveLayout.Key(m)) != m) return "đọc/ghi tên bố cục sai: " + m;
            if (LiveLayout.Parse("") != LiveLayout.Mode.Bottom || LiveLayout.Parse("lạ") != LiveLayout.Mode.Bottom) return "bố cục mặc định phải là slide ở đáy";
            if (LiveLayout.Effective(LiveLayout.Mode.Bottom, false) != LiveLayout.Mode.Slide || LiveLayout.Effective(LiveLayout.Mode.Camera, false) != LiveLayout.Mode.Slide) return "không máy quay phải là toàn slide";
            if (LiveLayout.Effective(LiveLayout.Mode.Camera, true) != LiveLayout.Mode.Camera) return "có máy quay mà đổi bố cục";
            var cfg = System.Text.Json.JsonSerializer.Deserialize<LiveSetup.Config>("{\"VideoName\":\"x\"}")!;
            if (cfg.Layout != "bottom" || cfg.BottomPercent != LiveLayout.DefaultPercent) return "live.json cũ (9.1) không ra mặc định";
            string g = LiveLayout.MainGraph(1920, 1080, 30, 0, 1);
            if (!g.Contains("[0:v]scale=1920:1080") || !g.Contains("[1:v]format=rgba") || !g.EndsWith("[vout]")) return "đồ thị chính sai: " + g;
            if (!LiveLayout.MainGraph(1920, 1080, 30, null, 0).StartsWith("color=c=black:s=1920x1080")) return "đồ thị không máy quay sai";
            string o = LiveLayout.OverlayChain(b, true, "0:v", "ov", 1);
            if (!o.Contains("pad=1920:432") || !o.Contains("pad=1920:1080:0:648:color=black@0")) return "khung phủ ở đáy sai: " + o;
            if (!LiveLayout.OverlayChain(c, false, "0:v", "ov", 1).Contains("black@0")) return "khung phủ toàn máy quay phải trong suốt";
            return "";
        });

        // 9.3b: bộ phát chạy nền (phần không cần FFmpeg)
        Check("Bộ phát (9.3b)", LiveStreamerChecks.Run);

        // 9.3a: phát RTMPS (địa chỉ, khoá luồng, che khoá, tham số bộ mã hoá, dòng lệnh; không cần FFmpeg)
        Check("Phát RTMPS (9.3a)", () =>
        {
            if (LiveStream.ValidateTarget("rtmps://a.rtmps.youtube.com:443/live2", "abcd-efgh-ijkl").Length > 0) return "từ chối địa chỉ + khoá đúng";
            if (LiveStream.ValidateTarget("rtmps://a.b.c/x", "").Length == 0 || LiveStream.ValidateTarget("", "k").Length == 0) return "để lọt thiếu khoá hoặc thiếu địa chỉ";
            if (LiveStream.ValidateTarget("file:///etc/passwd", "k").Length == 0 || LiveStream.ValidateTarget("http://a.b/x", "k").Length == 0) return "để lọt địa chỉ lạ";
            if (LiveStream.ValidateTarget("rtmps://a.b.c/x", "ab cd").Length == 0 || LiveStream.ValidateTarget("rtmps://a.b.c/x", "rtmps://x/y/z").Length == 0) return "để lọt khoá hỏng";
            if (LiveStream.FullUrl("rtmps://h:443/live2/", " K ") != "rtmps://h:443/live2/K") return "ghép địa chỉ đầy đủ sai";
            if (!LiveStream.TrySplit("rtmps://a.rtmps.youtube.com:443/live2/abcd-1", out var u, out var k) || u != "rtmps://a.rtmps.youtube.com:443/live2" || k != "abcd-1") return "không tách được địa chỉ/khoá dán chung";
            if (LiveStream.TrySplit("rtmps://a.rtmps.youtube.com:443/live2", out _, out _)) return "tách nhầm khi chỉ có địa chỉ";
            string r = LiveStream.Redact("to rtmps://h:443/live2/SECRET-KEY-1234 x rtsp://admin:pw123@10.0.0.2/live", "SECRET-KEY-1234");
            if (r.Contains("SECRET-KEY-1234") || r.Contains("pw123")) return "không che được khoá hoặc mật khẩu: " + r;
            if (LiveStream.Redact("to rtmps://h:443/app/KHOAKHAC").Contains("KHOAKHAC")) return "không che được khoá chưa biết trước";
            var cfg = new LiveSetup.Config { StreamUrl = "rtmps://a.rtmps.youtube.com:443/live2", StreamKey = "SECRET-KEY-1234", VideoName = "Cam Link 4K", AudioName = "Micro (USB)" };
            string json = System.Text.Json.JsonSerializer.Serialize(cfg);
            if (json.Contains("\"StreamKey\":") || (OperatingSystem.IsWindows() && json.Contains("SECRET-KEY-1234"))) return "khoá luồng nằm rõ trong live.json";
            if (System.Text.Json.JsonSerializer.Deserialize<LiveSetup.Config>(json)!.StreamKey != "SECRET-KEY-1234") return "không đọc lại được khoá đã cất";
            var old = System.Text.Json.JsonSerializer.Deserialize<LiveSetup.Config>("{\"VideoName\":\"x\"}")!;
            if (old.StreamUrl != "" || !old.TlsVerify || LiveStream.NormalizeQuality(old.Quality) != 1080) return "live.json cũ không ra mặc định";
            foreach (var enc in new[] { "h264_nvenc", "h264_qsv", "h264_amf", "libx264" })
            {
                var e = LiveStream.EncoderArgs(enc, LiveStream.SpecFor(1080));
                if (!e.Contains(enc) || e[Array.IndexOf(e, "-g") + 1] != "60") return "tham số bộ mã hoá " + enc + " sai";
            }
            var p = LiveStream.BuildArgs(cfg, "libx264", 1765700000.5);
            string line = string.Join(" ", p.Args);
            if (p.Args.Last() != "rtmps://a.rtmps.youtube.com:443/live2/SECRET-KEY-1234" || !p.Args.Contains("-tls_verify")) return "đích phát hoặc kiểm tra chứng chỉ sai";
            if (!line.Contains("-i pipe:0") || !line.Contains("-copyts") || !line.Contains("overlay=0:0:eof_action=endall") || !line.Contains("-shortest") || !line.Contains("-map 1:a -af")) return "dòng lệnh phát thiếu ống khung phủ, -copyts, endall hoặc -shortest: " + line;
            if (LiveStream.Describe(p).Contains("SECRET-KEY-1234")) return "mô tả lệnh để ghi nhật ký còn khoá luồng";
            var none = LiveStream.BuildArgs(new LiveSetup.Config { StreamUrl = "rtmps://h/x", StreamKey = "kkkkkkkk" }, "libx264", 100);
            if (none.HasCamera || none.AudioSource != "im lặng" || !string.Join(" ", none.Args).Contains("[1:v]setpts=PTS-100.000000/TB,fps=30,format=yuv420p[vout]")) return "không máy quay: đồ thị sai";
            if (!LiveStream.ExplainError("Server returned 403 Forbidden").Contains("khoá luồng")) return "lỗi 403 không nói về khoá";
            if (!LiveStream.IsEncoderFailure("No NVENC capable devices found") || LiveStream.IsEncoderFailure("Connection refused")) return "phân biệt lỗi bộ mã hoá và lỗi mạng sai";
            return "";
        });

        return string.Join("; ", bad);
    }
}
