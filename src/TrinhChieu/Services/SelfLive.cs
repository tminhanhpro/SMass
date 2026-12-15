namespace TrinhChieu.Services;

/// <summary>9.3c: bộ phát tự động của app (không qua OBS), DUY NHẤT một cái cho cả app. Hộp thoại có thể đóng rồi mở lại mà buổi phát vẫn chạy;
/// màn chiếu gọi <see cref="Show"/> mỗi khi đổi slide, y như <see cref="ObsSlides"/> làm cho OBS. Sự kiện đến từ luồng nền: nơi nhận tự chuyển về luồng giao diện.</summary>
public static class SelfLive
{
    static readonly object Gate = new();
    static LiveStreamer? _s;
    static string? _slide;

    public static LiveStreamer.State State { get; private set; } = LiveStreamer.State.Idle;
    public static string Message { get; private set; } = "";
    public static LiveStreamer.Stats? Last => _s?.Last;
    public static string Encoder => _s?.Encoder ?? "";
    public static bool UsedFallback => _s?.UsedFallback == true;
    public static bool IsRunning => _s?.IsRunning == true;
    /// <summary>9.4a: số lần đã tự nối lại trong buổi phát hiện tại.</summary>
    public static int Reconnects => _s?.Reconnects ?? 0;

    /// <summary>9.4b: file đang ghi dự phòng ("" nếu không ghi) và lý do nếu không ghi được.</summary>
    public static string RecordFile => _s?.RecordFile ?? "";
    public static string RecordWarning => _s?.RecordWarning ?? "";
    public static event Action<string>? RecordWarned;

    /// <summary>9.5: app đã tự hạ xuống 720p trong buổi phát này (và đã nhớ 720p vào live.json cho lần sau).</summary>
    public static bool Lowered => _s?.Lowered == true;
    /// <summary>9.5: lời báo gần nhất về tải máy (hạ 720p, hoặc đã 720p mà vẫn chậm), rỗng nếu chưa có trong buổi này.</summary>
    public static string LoadNote { get; private set; } = "";
    /// <summary>9.5: vừa tự hạ xuống 720p (đối số là lời báo). Từ luồng nền: nơi nhận tự chuyển về luồng giao diện.</summary>
    public static event Action<string>? QualityLowered;
    /// <summary>9.5: đã 720p mà máy vẫn chậm. Từ luồng nền.</summary>
    public static event Action<string>? LoadWarned;

    public static event Action<LiveStreamer.State, string>? StateChanged;
    public static event Action<LiveStreamer.Stats>? StatsChanged;

    /// <summary>Slide đang chiếu (null = màn đen, hình giáo xứ, chữ...). Gọi mỗi khi đổi; đang phát thì đẩy lên luồng ngay, không ngắt.</summary>
    public static void Show(string? image)
    {
        LiveStreamer? s;
        lock (Gate) { _slide = image; s = _s; }
        if (s != null && s.IsRunning) s.SetSlide(image);
    }

    /// <summary>Bắt đầu phát. Trả về lý do lỗi (chưa chạy), hoặc "" nếu đã khởi động. Chạy trên luồng nền (dựng khung phủ đầu tiên mất vài trăm mili giây).</summary>
    public static string Start(string ffmpegExe, string encoder, LiveSetup.Config cfg)
    {
        LiveStreamer s;
        string? slide;
        lock (Gate)
        {
            if (_s != null && _s.IsRunning) return Loc.T("Đang phát rồi.");
            try { _s?.Dispose(); } catch { /* bộ cũ đã dừng */ }
            s = new LiveStreamer(ffmpegExe);
            s.StateChanged += (st, msg) =>
            {
                State = st; Message = msg;
                try { StateChanged?.Invoke(st, msg); } catch (Exception ex) { Logger.Error("Xử lý trạng thái phát lỗi", ex); }
            };
            s.StatsChanged += st => { try { StatsChanged?.Invoke(st); } catch { /* giao diện lỗi không được làm hỏng bộ phát */ } };
            s.LoweredQuality += msg =>
            {
                LoadNote = msg;
                RememberLowered();
                try { QualityLowered?.Invoke(msg); } catch (Exception ex) { Logger.Error("Xử lý báo hạ chất lượng lỗi", ex); }
            };
            s.LoadWarned += msg =>
            {
                LoadNote = msg;
                try { LoadWarned?.Invoke(msg); } catch (Exception ex) { Logger.Error("Xử lý cảnh báo tải lỗi", ex); }
            };
            s.RecordWarned += msg => { try { RecordWarned?.Invoke(msg); } catch (Exception ex) { Logger.Error("Xử lý cảnh báo ghi lỗi", ex); } };
            _s = s;
            slide = _slide;
            LoadNote = "";
        }
        return s.Start(cfg, encoder, slide);
    }

    /// <summary>9.5: nhớ 720p vào live.json (bắt đầu từ bản đang lưu để không mất khoá luồng, máy quay, micro) để lần phát sau không phải chậm lại lần nữa.
    /// Người dùng chọn lại 1080p ở hộp phát bất cứ lúc nào.</summary>
    static void RememberLowered()
    {
        try
        {
            var c = LiveSetup.Load();
            if (c.Quality == 720) return;
            c.Quality = 720;
            LiveSetup.Save(c);
        }
        catch (Exception ex) { Logger.Error("Không nhớ được 720p vào live.json", ex); }
    }

    public static Task StopAsync() => _s?.StopAsync() ?? Task.CompletedTask;

    /// <summary>Đổi bố cục lúc đang phát (không ngắt luồng). Chưa phát thì không làm gì (bố cục đã lưu trong live.json sẽ được dùng khi bắt đầu).</summary>
    public static void SetLayout(LiveLayout.Mode mode, int percent)
    {
        var s = _s;
        if (s != null && s.IsRunning) s.SetLayout(mode, percent);
    }

    /// <summary>Gọi khi tắt app: dừng phát cho êm (không để FFmpeg mồ côi).</summary>
    public static void Shutdown()
    {
        try { _s?.Dispose(); } catch (Exception ex) { Logger.Error("Dừng phát khi tắt app lỗi", ex); }
    }
}
