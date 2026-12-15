using System.Globalization;

namespace TrinhChieu.Services;

/// <summary>9.2: bố cục hình khi tự phát (không qua OBS): toàn máy quay, toàn slide, slide ở đáy.
/// Lõi này chỉ tính vị trí và dựng đối số FFmpeg; chưa phát gì (phát ở 9.3).
///
/// Cách làm (để 9.3 đổi bố cục NGAY LÚC ĐANG PHÁT mà không phải khởi động lại FFmpeg): bộ mã hoá luôn chạy cùng MỘT đồ thị cố định
/// "hình máy quay (nền) + một khung hình RGBA phủ cả màn". Khung phủ do app dựng mỗi khi đổi slide hoặc đổi bố cục
/// (<see cref="OverlayArgs"/>, một lệnh FFmpeg ngắn) rồi đẩy vào đầu vào thứ hai của bộ mã hoá:
///  - Toàn máy quay: khung phủ trong suốt hoàn toàn.
///  - Toàn slide: khung phủ đặc, slide vừa khít giữa màn (viền đen nếu tỉ lệ khác 16:9).
///  - Slide ở đáy: máy quay phủ cả màn, dải tối ở đáy (25 đến 50% chiều cao, mặc định 40%) chứa slide vừa khít, phần trên trong suốt.
/// Không có máy quay thì luôn là toàn slide. Kích thước luôn là số chẵn (yuv420p yêu cầu).</summary>
public static class LiveLayout
{
    public enum Mode { Camera, Slide, Bottom }

    public const int MinPercent = 25, MaxPercent = 50, DefaultPercent = 40;
    /// <summary>Màu dải ở đáy (gần đen, không đen hẳn để phân biệt với viền đen của slide).</summary>
    public const string BandColor = "0x101010";
    public const double SlideAspect = 16.0 / 9.0;

    public sealed record Rect(int X, int Y, int W, int H);
    /// <summary>Vị trí từng phần trên khung hình ra. Camera/Slide/Band null nghĩa là phần đó không có ở bố cục này.</summary>
    public sealed record Plan(Mode Mode, int Width, int Height, Rect? Camera, Rect? Slide, Rect? Band);

    public static string Key(Mode m) => m switch { Mode.Camera => "camera", Mode.Slide => "slide", _ => "bottom" };

    /// <summary>Đọc từ live.json; rỗng hoặc lạ thì dùng "slide ở đáy" (bố cục mặc định khi có máy quay).</summary>
    public static Mode Parse(string? s) => (s ?? "").Trim().ToLowerInvariant() switch
    {
        "camera" => Mode.Camera,
        "slide" => Mode.Slide,
        _ => Mode.Bottom,
    };

    public static string Name(Mode m) => m switch
    {
        Mode.Camera => Loc.T("Toàn máy quay"),
        Mode.Slide => Loc.T("Toàn slide"),
        _ => Loc.T("Slide ở đáy"),
    };

    public static string Describe(Mode m) => m switch
    {
        Mode.Camera => Loc.T("Chỉ thấy hình máy quay, không hiện slide. Dùng lúc giảng hoặc khi không cần lời."),
        Mode.Slide => Loc.T("Slide phủ cả màn, không thấy máy quay. Dùng lúc hát hoặc đọc lời cần to rõ."),
        _ => Loc.T("Hình máy quay phủ cả màn, slide nằm trong một dải ở đáy. Vừa thấy người vừa thấy lời."),
    };

    public static int ClampPercent(int p) => Math.Clamp(p, MinPercent, MaxPercent);

    /// <summary>Bố cục thực sự dùng: chưa chọn máy quay thì chỉ có thể là toàn slide.</summary>
    public static Mode Effective(Mode wanted, bool hasCamera) => hasCamera ? wanted : Mode.Slide;

    /// <summary>Bố cục thực sự dùng theo cấu hình đã lưu.</summary>
    public static Mode ModeOf(LiveSetup.Config c) => Effective(Parse(c.Layout), LiveSetup.HasVideo(c));

    static int Even(int v) => Math.Max(2, v & ~1);
    static int Floor2(int v) => Math.Max(0, v & ~1);

    /// <summary>Khung lớn nhất tỉ lệ <paramref name="aspect"/> nằm gọn trong <paramref name="box"/>, đặt giữa. Số chẵn.</summary>
    public static Rect FitInside(Rect box, double aspect = SlideAspect)
    {
        int sw = box.W, sh = (int)Math.Round(sw / aspect);
        if (sh > box.H) { sh = box.H; sw = (int)Math.Round(sh * aspect); }
        sw = Math.Min(Even(sw), Even(box.W));
        sh = Math.Min(Even(sh), Even(box.H));
        return new Rect(box.X + Floor2((box.W - sw) / 2), box.Y + Floor2((box.H - sh) / 2), sw, sh);
    }

    public static Plan Compute(Mode mode, int width, int height, int percent = DefaultPercent, double slideAspect = SlideAspect)
    {
        int w = Even(width), h = Even(height);
        var full = new Rect(0, 0, w, h);
        switch (mode)
        {
            case Mode.Camera:
                return new Plan(mode, w, h, full, null, null);
            case Mode.Slide:
                return new Plan(mode, w, h, null, FitInside(full, slideAspect), null);
            default:
                int bh = Even(h * ClampPercent(percent) / 100);
                var band = new Rect(0, h - bh, w, bh);
                return new Plan(mode, w, h, full, FitInside(band, slideAspect), band);
        }
    }

    // ---- đồ thị FFmpeg ----

    static string I(int v) => v.ToString(CultureInfo.InvariantCulture);

    /// <summary>Hình máy quay phủ kín khung (cắt phần thừa, không méo), đúng số khung hình mỗi giây.</summary>
    public static string CameraChain(int w, int h, int fps) =>
        $"scale={I(w)}:{I(h)}:force_original_aspect_ratio=increase,crop={I(w)}:{I(h)},setsar=1,fps={I(fps)}";

    /// <summary>Chuỗi bộ lọc dựng khung phủ RGBA cả màn từ ảnh slide. <paramref name="inLabel"/> là nhãn đầu vào của ảnh slide (vd "1:v");
    /// không có slide (<paramref name="hasSlide"/> = false) thì dùng nguồn màu thay: trong suốt (toàn máy quay, hoặc chưa có slide ở bố cục đáy),
    /// đen đặc (toàn slide mà chưa có slide: màn đen).</summary>
    public static string OverlayChain(Plan p, bool hasSlide, string inLabel, string outLabel, int fps)
    {
        int w = p.Width, h = p.Height;
        string src(string color) => $"color=c={color}:s={I(w)}x{I(h)}:r={I(fps)},format=rgba[{outLabel}]";
        switch (p.Mode)
        {
            case Mode.Camera:
                return src("black@0");
            case Mode.Slide:
                return hasSlide
                    ? $"[{inLabel}]scale={I(w)}:{I(h)}:force_original_aspect_ratio=decrease,format=rgba,pad={I(w)}:{I(h)}:(ow-iw)/2:(oh-ih)/2:color=black[{outLabel}]"
                    : src("black");
            default:
                if (!hasSlide || p.Band == null) return src("black@0");
                int bh = p.Band.H;
                return $"[{inLabel}]scale={I(w)}:{I(bh)}:force_original_aspect_ratio=decrease,format=rgba,"
                     + $"pad={I(w)}:{I(bh)}:(ow-iw)/2:(oh-ih)/2:color={BandColor},"
                     + $"pad={I(w)}:{I(h)}:0:{I(h - bh)}:color=black@0[{outLabel}]";
        }
    }

    /// <summary>Đồ thị chính của bộ mã hoá (9.3): nền là máy quay (hoặc nền đen nếu không có), phủ khung RGBA lên. Ra nhãn [vout].
    /// <paramref name="cameraInput"/> null nghĩa là không có máy quay.</summary>
    public static string MainGraph(int w, int h, int fps, int? cameraInput, int overlayInput)
    {
        string bg = cameraInput is int c
            ? $"[{I(c)}:v]{CameraChain(w, h, fps)}[bg]"
            : $"color=c=black:s={I(w)}x{I(h)}:r={I(fps)}[bg]";
        return $"{bg};[{I(overlayInput)}:v]format=rgba[ov];[bg][ov]overlay=0:0:format=auto,format=yuv420p[vout]";
    }

    /// <summary>Đối số FFmpeg dựng MỘT khung phủ RGBA (png) cho slide và bố cục này. <paramref name="slideImage"/> null hoặc không có file thì dùng nguồn màu.</summary>
    public static string[] OverlayArgs(Plan p, string? slideImage, string outPng)
    {
        bool has = !string.IsNullOrEmpty(slideImage) && File.Exists(slideImage);
        var a = new List<string> { "-hide_banner", "-loglevel", "error", "-y" };
        if (has) a.AddRange(new[] { "-i", slideImage! });
        a.AddRange(new[] { "-filter_complex", OverlayChain(p, has, "0:v", "ov", 1), "-map", "[ov]", "-frames:v", "1", "-pix_fmt", "rgba", outPng });
        return a.ToArray();
    }

    /// <summary>9.3: đồ thị của bộ mã hoá khi PHÁT THẬT. Khác <see cref="MainGraph"/> ở chỗ mọi đầu vào dùng đồng hồ treo tường (đồng bộ tiếng/hình/khung phủ)
    /// và được dời về gần 0 bằng <paramref name="t0"/> (giây, đồng hồ lúc mở app phát). Không có máy quay thì khung phủ (đặc, toàn slide) chính là hình phát,
    /// không cần nền. Có máy quay: khung phủ kết thúc (đóng ống) thì cả luồng kết thúc êm (eof_action=endall); đó là cách DỪNG PHÁT mà không phải giết FFmpeg.</summary>
    public static string StreamGraph(int w, int h, int fps, string pixFmt, double t0, int? cameraInput, int overlayInput)
    {
        string shift = "setpts=PTS-" + t0.ToString("F6", CultureInfo.InvariantCulture) + "/TB";
        if (cameraInput is int c)
            return $"[{I(c)}:v]{shift},{CameraChain(w, h, fps)}[bg];[{I(overlayInput)}:v]{shift},format=rgba[ov];"
                 + $"[bg][ov]overlay=0:0:eof_action=endall:format=auto,format={pixFmt}[vout]";
        return $"[{I(overlayInput)}:v]{shift},fps={I(fps)},format={pixFmt}[vout]";
    }

    /// <summary>9.3: như <see cref="OverlayArgs"/> nhưng ghi ra file thô RGBA (đúng cỡ khung × 4 byte) để app đẩy vào bộ mã hoá qua ống.</summary>
    public static string[] OverlayRawArgs(Plan p, string? slideImage, string outRaw)
    {
        bool has = !string.IsNullOrEmpty(slideImage) && File.Exists(slideImage);
        var a = new List<string> { "-hide_banner", "-loglevel", "error", "-y" };
        if (has) a.AddRange(new[] { "-i", slideImage! });
        a.AddRange(new[] { "-filter_complex", OverlayChain(p, has, "0:v", "ov", 1), "-map", "[ov]", "-frames:v", "1", "-pix_fmt", "rgba", "-f", "rawvideo", outRaw });
        return a.ToArray();
    }

    /// <summary>9.3: khung phủ cho trường hợp KHÔNG có slide dựng thẳng bằng byte, khỏi chạy FFmpeg (tức thì). Trong suốt, hoặc đen đặc (toàn slide mà chưa có slide).
    /// Có slide thì trả null: phải dựng bằng <see cref="OverlayRawArgs"/>.</summary>
    public static byte[]? BlankOverlay(Plan p, bool hasSlide)
    {
        if (hasSlide) return null;
        var b = new byte[(long)p.Width * p.Height * 4];
        if (p.Mode == Mode.Slide) for (int i = 3; i < b.Length; i += 4) b[i] = 255;   // R=G=B=0, A=255
        return b;
    }

    // ---- xem thử bố cục (hộp 9.1b) ----

    /// <summary>Slide mẫu cho phần xem thử: nền xanh đậm với vài dòng trắng giả làm chữ (không dùng chữ thật vì drawtext cần file font).</summary>
    public const string SampleSlideSource =
        "color=c=0x1b2a49:s=1280x720:r=1,"
        + "drawbox=x=220:y=180:w=840:h=44:color=white:t=fill,"
        + "drawbox=x=300:y=280:w=680:h=44:color=white:t=fill,"
        + "drawbox=x=180:y=380:w=920:h=44:color=0xf5d77a:t=fill,"
        + "drawbox=x=360:y=480:w=560:h=44:color=white:t=fill";

    /// <summary>Đối số FFmpeg dựng một ảnh xem thử đúng như sẽ lên livestream: ảnh chụp thử máy quay (hoặc hình thử nếu chưa chụp) cộng slide mẫu.</summary>
    public static string[] PreviewArgs(Plan p, string? cameraJpg, string outJpg)
    {
        bool cam = p.Camera != null;
        var a = new List<string> { "-hide_banner", "-loglevel", "error", "-y" };
        // đầu vào 0: máy quay (chỉ khi bố cục có máy quay); đầu vào kế tiếp: slide mẫu
        if (cam)
        {
            // ảnh chụp chỉ có MỘT khung hình: phải lặp lại (-loop 1 -t 2), nếu không bộ lọc fps/overlay chờ mãi khung sau và FFmpeg treo (đã gặp khi thử)
            if (!string.IsNullOrEmpty(cameraJpg) && File.Exists(cameraJpg)) a.AddRange(new[] { "-loop", "1", "-t", "2", "-i", cameraJpg! });
            else a.AddRange(new[] { "-f", "lavfi", "-i", $"testsrc2=s=1280x720:r=1" });
        }
        a.AddRange(new[] { "-f", "lavfi", "-i", SampleSlideSource });
        int slideIdx = cam ? 1 : 0;
        string chain = OverlayChain(p, true, I(slideIdx) + ":v", "ov", 1);
        string bg = cam
            ? $"[0:v]{CameraChain(p.Width, p.Height, 1)}[bg]"
            : $"color=c=black:s={I(p.Width)}x{I(p.Height)}:r=1[bg]";
        string graph = $"{bg};{chain};[bg][ov]overlay=0:0:format=auto,format=yuv420p[vout]";
        a.AddRange(new[] { "-filter_complex", graph, "-map", "[vout]", "-frames:v", "1", "-q:v", "3", outJpg });
        return a.ToArray();
    }

    /// <summary>Dựng ảnh xem thử (640×360) rồi ghi ra <paramref name="outJpg"/>. Trả về lý do lỗi bằng tiếng Việt, hoặc "" nếu được.</summary>
    public static string RenderPreview(string exe, Mode mode, int percent, string? cameraJpg, string outJpg)
    {
        try { if (File.Exists(outJpg)) File.Delete(outJpg); } catch { /* file cũ bị khoá: FFmpeg sẽ báo */ }
        var plan = Compute(mode, 640, 360, percent);
        string log = FfmpegInfo.RunArgs(exe, PreviewArgs(plan, cameraJpg, outJpg), 15000);
        if (File.Exists(outJpg) && new FileInfo(outJpg).Length > 500) return "";
        Logger.Info("Dựng ảnh xem thử bố cục không được: " + LiveSetup.Tail(log));
        return Loc.T("Không dựng được ảnh xem thử. Chi tiết đã ghi vào nhật ký.");
    }
}
