using System.Diagnostics;
using System.Globalization;

namespace TrinhChieu.Services;

/// <summary>9.3b: bộ phát chạy nền. Chạy MỘT tiến trình FFmpeg suốt buổi phát (lệnh do <see cref="LiveStream.BuildArgs"/> dựng) và nuôi nó bằng
/// khung phủ RGBA qua stdin, 10 khung/giây. Đổi slide hoặc đổi bố cục chỉ là dựng khung phủ mới rồi thay vào chỗ đang ghi; kết nối RTMPS và bộ mã hoá
/// không bị đụng tới, nên luồng không ngắt.
///
///  - Dựng khung phủ chạy nền, "cái mới nhất thắng": đổi slide liên tục thì chỉ dựng cái cuối. Giao diện không bao giờ bị chặn.
///  - Dừng êm: đóng stdin, FFmpeg ghi nốt và thoát mã 0. Quá hạn mới giết.
///  - Bộ mã hoá phần cứng lỗi lúc mới bật (driver, card không hỗ trợ): tự chạy lại bằng CPU (libx264), chỉ một lần, chỉ khi chưa lên sóng được bao lâu.
///  - Mọi chữ FFmpeg ghi ra đều qua <see cref="LiveStream.Redact"/> trước khi vào nhật ký hay hiện cho người dùng (khoá luồng không lộ).
///  - 9.4a: rớt mạng giữa buổi (đã từng lên sóng) thì tự nối lại, chờ 2, 4, 8, 15, 30 giây (xem <see cref="LiveRecover"/>); khoá bị từ chối thì không thử lại.
///    Người dùng bấm Dừng trong lúc đang chờ nối lại thì dừng ngay, không chờ hết thời gian.
///  - 9.4b: ghi file dự phòng (.ts) cùng lúc phát, ghi tiếp cả trong lúc chờ nối lại (xem <see cref="LiveRecording"/>).
///  - 9.4c: đo lệch tiếng/hình (xem <see cref="LiveSync"/>), bù khi phát.
///  - 9.5: máy yếu. FFmpeg chạy ưu tiên THẤP (màn chiếu và PowerPoint luôn được trước); đang phát 1080p mà chậm kéo dài thì tự hạ 720p và chạy lại
///    FFmpeg (luồng ngắt vài giây, tương tự nối lại), đã 720p mà vẫn chậm thì chỉ cảnh báo (xem <see cref="LiveLoad"/>).</summary>
public sealed class LiveStreamer : IDisposable
{
    public enum State { Idle, Starting, Live, Stopping, Failed, Reconnecting }

    /// <summary>Số liệu từ <c>-progress</c> của FFmpeg.</summary>
    public sealed record Stats(double Seconds, double Kbps, double Fps, double Speed, int Dropped);

    /// <summary>Quá thời gian này sau khi bật mà FFmpeg thoát vì lỗi bộ mã hoá thì mới tự chuyển sang CPU (chưa chắc là lỗi card nếu đã phát được lâu).</summary>
    public static readonly TimeSpan FallbackWindow = TimeSpan.FromSeconds(30);

    /// <summary>9.4b: đang phát mà quá chừng này không tiến thêm (rút dây mạng, đường truyền đứng im không báo lỗi) thì ngắt để nối lại.
    /// Đã gặp khi thử: FFmpeg kẹt ở lệnh gửi, không thoát, app vẫn báo "Đang phát" và file ghi cũng ngừng lớn.</summary>
    public static readonly TimeSpan StallAfter = TimeSpan.FromSeconds(12);

    static readonly TimeSpan ConnectTimeout = TimeSpan.FromSeconds(30);

    readonly string _exe;
    readonly LiveStream.Hooks? _hooks;
    readonly string _work;
    readonly object _gate = new();

    LiveSetup.Config _cfg = new();
    bool _hasCamera;
    LiveLayout.Mode _mode = LiveLayout.Mode.Slide;
    int _percent = LiveLayout.DefaultPercent;
    string? _slide;

    volatile byte[] _frame = Array.Empty<byte>();
    int _frameVersion;          // tăng mỗi khi cần dựng lại khung phủ
    int _renderRunning;         // 1 nếu đang có luồng dựng
    int _framesSent;

    Session? _session;
    bool _stopping, _fallbackTried, _disposed;
    // 9.4a: tự nối lại
    readonly ManualResetEventSlim _wake = new(false);   // đánh thức luồng đang chờ nối lại khi người dùng bấm Dừng
    bool _everLive;          // trong lần Bắt đầu này đã từng lên sóng
    int _attempt;            // số lần thử nối lại liên tiếp
    int _reconnects;         // tổng số lần đã nối lại thành công trong buổi

    // 9.5: máy yếu
    readonly LiveLoad.Monitor _load;
    bool _lowerPending;      // đã quyết định hạ 720p, đang chờ FFmpeg cũ thoát để chạy lại
    bool _lowered;           // trong lần Bắt đầu này đã hạ 720p (chỉ hạ một lần)

    // 9.4b: ghi dự phòng
    string _recordDir = "";          // rỗng = không ghi
    volatile string _recordFile = ""; // file đang ghi
    volatile bool _recordBroken;     // đĩa đầy, rút ổ...: ngừng ghi trong buổi này, vẫn phát

    /// <summary>9.4b: đường dẫn file đang ghi, "" nếu lúc này không ghi.</summary>
    public string RecordFile => _recordFile;
    /// <summary>9.4b: lý do không ghi được, "" nếu ổn.</summary>
    public string RecordWarning { get; private set; } = "";
    public event Action<string>? RecordWarned;

    void WarnRecord(string msg)
    {
        RecordWarning = msg;
        Logger.Info("Ghi dự phòng: " + msg);
        try { RecordWarned?.Invoke(msg); } catch (Exception ex) { Logger.Error("Xử lý cảnh báo ghi lỗi", ex); }
    }

    /// <summary>Đóng một đoạn ghi: xoá nếu rỗng.</summary>
    void FinishRecord(string path)
    {
        if (path.Length == 0) return;
        if (LiveRecording.KeepIfNotEmpty(path)) Logger.Info($"Đã ghi dự phòng: {path} ({LiveRecording.SizeText(LiveRecording.Size(path))})");
        if (_recordFile == path) _recordFile = "";
    }

    public State Current { get; private set; } = State.Idle;
    public string Message { get; private set; } = "";
    public string Encoder { get; private set; } = "";
    public bool UsedFallback { get; private set; }
    /// <summary>9.4a: số lần đã tự nối lại thành công trong buổi phát này.</summary>
    public int Reconnects => Volatile.Read(ref _reconnects);
    /// <summary>9.5: đã tự hạ xuống 720p trong buổi phát này.</summary>
    public bool Lowered => Volatile.Read(ref _lowered);
    public Stats? Last { get; private set; }
    /// <summary>Số khung phủ đã ghi vào ống từ đầu buổi (để thử và để đo sức khoẻ ở 9.4).</summary>
    public int FramesSent => Volatile.Read(ref _framesSent);
    public LiveLayout.Mode Layout => _mode;
    public bool IsRunning { get { lock (_gate) return Current is State.Starting or State.Live or State.Stopping or State.Reconnecting; } }

    /// <summary>Gọi mỗi khi đổi trạng thái (có thể từ luồng nền: giao diện phải tự chuyển về luồng giao diện).</summary>
    public event Action<State, string>? StateChanged;
    public event Action<Stats>? StatsChanged;
    /// <summary>9.5: vừa tự hạ xuống 720p (đối số là lời báo). Từ luồng nền.</summary>
    public event Action<string>? LoweredQuality;
    /// <summary>9.5: đã 720p mà máy vẫn chậm (đối số là lời báo). Từ luồng nền.</summary>
    public event Action<string>? LoadWarned;

    public LiveStreamer(string ffmpegExe, LiveStream.Hooks? hooks = null, string? workDir = null)
    {
        _exe = ffmpegExe;
        _hooks = hooks;
        _load = new LiveLoad.Monitor(hooks?.LoadLimits);
        _work = workDir ?? Path.Combine(Path.GetTempPath(), "TrinhChieu-live-" + Environment.ProcessId.ToString(CultureInfo.InvariantCulture));
    }

    // ---------------------------------------------------------------- bắt đầu / dừng

    /// <summary>Bắt đầu phát. Trả về lý do lỗi bằng tiếng Việt (chưa chạy gì), hoặc "" nếu đã khởi động.
    /// <paramref name="encoder"/> là bộ mã hoá muốn dùng (thường <c>FfmpegInfo.Check().Encoder</c>); rỗng thì dùng CPU.</summary>
    public string Start(LiveSetup.Config cfg, string encoder, string? slideImage)
    {
        lock (_gate)
        {
            if (_disposed) return Loc.T("Bộ phát đã đóng.");
            if (IsRunning) return Loc.T("Đang phát rồi.");
            string bad = _hooks?.Target != null ? "" : LiveStream.ValidateTarget(cfg.StreamUrl, cfg.StreamKey);
            if (bad.Length > 0) return bad;
            if (Path.IsPathRooted(_exe) && !File.Exists(_exe)) return Loc.T("Không tìm thấy FFmpeg.");
            _cfg = cfg.Copy();   // 9.5: bộ phát có thể hạ Quality giữa buổi, không đụng bản của người gọi
            _lowerPending = false; Volatile.Write(ref _lowered, false);
            _hasCamera = _hooks?.CameraInput != null || LiveSetup.HasVideo(cfg);
            _mode = LiveLayout.Effective(LiveLayout.Parse(cfg.Layout), _hasCamera);
            _percent = LiveLayout.ClampPercent(cfg.BottomPercent);
            _slide = slideImage;
            _stopping = false; _fallbackTried = false; UsedFallback = false; Last = null;
            _everLive = false; _attempt = 0; Volatile.Write(ref _reconnects, 0); _wake.Reset();
            Volatile.Write(ref _framesSent, 0);
            Directory.CreateDirectory(_work);
            _recordDir = ""; _recordFile = ""; _recordBroken = false; RecordWarning = "";
        }
        if (cfg.Record)
        {
            string dir = Path.GetFullPath(LiveRecording.DirFor(cfg));
            string no = LiveRecording.Check(dir);
            if (no.Length > 0) WarnRecord(no + Loc.T(" Vẫn phát nhưng KHÔNG ghi dự phòng."));
            else
            {
                _recordDir = dir;
                long free = LiveRecording.FreeBytes(dir);
                if (free >= 0 && free < LiveRecording.LowSpaceBytes) WarnRecord(Loc.TF("Ổ đĩa chỉ còn {0} trống, bản ghi có thể bị cụt.", LiveRecording.SizeText(free)));
            }
        }
        string enc = string.IsNullOrEmpty(encoder) ? FfmpegInfo.Software : encoder;
        string warn = LiveStream.Warn(cfg.StreamUrl);
        if (warn.Length > 0) Logger.Info("Phát: " + warn);
        // khung phủ đầu tiên dựng ĐỒNG BỘ, để hình đầu tiên lên sóng đã đúng slide và bố cục
        _frame = RenderNow();
        try { Launch(enc); }
        catch (Exception ex)
        {
            Logger.Error("Không chạy được FFmpeg để phát", ex);
            SetState(State.Failed, Loc.T("Không chạy được FFmpeg. Kiểm tra lại đường dẫn FFmpeg."));
            return Message;
        }
        return "";
    }

    /// <summary>Dừng phát êm: đóng ống để FFmpeg ghi nốt rồi thoát; quá <paramref name="graceMs"/> thì mới giết.</summary>
    public Task StopAsync(int graceMs = 8000) => Task.Run(() => Stop(graceMs));

    public void Stop(int graceMs = 8000)
    {
        Session? s;
        lock (_gate)
        {
            if (_session == null || Current is State.Idle or State.Failed) { _session = null; return; }
            _stopping = true;
            s = _session;
        }
        _wake.Set();   // đang chờ nối lại thì dừng ngay
        SetState(State.Stopping, Loc.T("Đang dừng phát..."));
        s.Stop(graceMs);
        s.WaitDone(graceMs + 3000);
        lock (_gate) { if (_session == s) _session = null; }
        if (Current != State.Idle) SetState(State.Idle, Loc.T("Đã dừng phát."));
    }

    public void Dispose()
    {
        lock (_gate) { if (_disposed) return; _disposed = true; }
        try { Stop(2500); } catch { /* đang đóng app */ }
        try { if (Directory.Exists(_work)) Directory.Delete(_work, true); } catch { /* file còn bị khoá: bỏ */ }
    }

    // ---------------------------------------------------------------- đổi slide và bố cục LÚC ĐANG PHÁT

    /// <summary>Đổi slide đang chiếu (null = không có slide: màn đen, hình giáo xứ, chữ chạy...). Dựng nền, không chặn; luồng không ngắt.</summary>
    public void SetSlide(string? imagePath)
    {
        lock (_gate) _slide = imagePath;
        Rerender();
    }

    /// <summary>Đổi bố cục. Không có máy quay thì bố cục thực sự luôn là toàn slide. Không ngắt luồng.</summary>
    public void SetLayout(LiveLayout.Mode mode, int? bottomPercent = null)
    {
        lock (_gate)
        {
            _mode = LiveLayout.Effective(mode, _hasCamera);
            if (bottomPercent is int p) _percent = LiveLayout.ClampPercent(p);
        }
        Rerender();
    }

    void Rerender()
    {
        Interlocked.Increment(ref _frameVersion);
        if (Interlocked.CompareExchange(ref _renderRunning, 1, 0) != 0) return;   // đã có luồng dựng: nó sẽ thấy phiên bản mới
        Task.Run(() =>
        {
            try
            {
                while (true)
                {
                    int v = Volatile.Read(ref _frameVersion);
                    byte[] f = RenderNow();
                    if (v == Volatile.Read(ref _frameVersion)) _frame = f;   // chỉ nhận nếu không có yêu cầu mới hơn
                    Interlocked.Exchange(ref _renderRunning, 0);
                    if (v == Volatile.Read(ref _frameVersion)) break;
                    // có yêu cầu mới đến đúng lúc vừa xong: nhận lại quyền dựng
                    if (Interlocked.CompareExchange(ref _renderRunning, 1, 0) != 0) break;
                }
            }
            catch (Exception ex) { Logger.Error("Dựng khung phủ lỗi", ex); Interlocked.Exchange(ref _renderRunning, 0); }
        });
    }

    /// <summary>Dựng một khung phủ thô cho slide và bố cục hiện tại. Lỗi thì giữ khung cũ (hoặc khung trống nếu chưa có).</summary>
    byte[] RenderNow()
    {
        LiveLayout.Mode mode; int pct; string? slide; LiveStream.Spec spec;
        lock (_gate) { mode = _mode; pct = _percent; slide = _slide; spec = LiveStream.SpecFor(_cfg.Quality); }
        var plan = LiveLayout.Compute(mode, spec.Width, spec.Height, pct);
        bool has = !string.IsNullOrEmpty(slide) && File.Exists(slide);
        var blank = LiveLayout.BlankOverlay(plan, has);
        if (blank != null) return blank;
        string raw = Path.Combine(_work, "ov-" + Guid.NewGuid().ToString("N")[..8] + ".raw");
        try
        {
            var (log, code) = FfmpegInfo.RunArgsWithCode(_exe, LiveLayout.OverlayRawArgs(plan, slide, raw), 15000, lowPriority: true);
            long want = (long)plan.Width * plan.Height * 4;
            if (File.Exists(raw) && new FileInfo(raw).Length == want) return File.ReadAllBytes(raw);
            Logger.Info("Dựng khung phủ không được (mã " + code + "): " + LiveSetup.Tail(LiveStream.Redact(log)));
        }
        catch (Exception ex) { Logger.Error("Dựng khung phủ lỗi", ex); }
        finally { try { if (File.Exists(raw)) File.Delete(raw); } catch { /* bỏ */ } }
        var old = _frame;
        return old.Length == (long)plan.Width * plan.Height * 4 ? old : LiveLayout.BlankOverlay(plan, false)!;
    }

    // ---------------------------------------------------------------- tiến trình FFmpeg

    /// <param name="planned">9.5: bộ phát tự chạy lại (hạ 720p), không phải người dùng bấm Bắt đầu và cũng không phải nối lại sau khi rớt mạng.</param>
    void Launch(string encoder, bool reconnect = false, string? startMsg = null, bool planned = false)
    {
        LiveSetup.Config cfg; LiveStream.Plan plan;
        double t0 = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() / 1000.0;
        lock (_gate) cfg = _cfg;
        string? record = _recordDir.Length > 0 && !_recordBroken ? LiveRecording.NewName(_recordDir, DateTime.Now) : null;
        string recordPath = record == null ? "" : Path.Combine(_recordDir, record);
        plan = LiveStream.BuildArgs(cfg, encoder, t0, _hooks, record);
        Encoder = encoder;
        _load.Reset();
        SetState(State.Starting, startMsg ?? (reconnect ? Loc.TF("Đang nối lại ({0})...", EncoderLabel(encoder)) : Loc.TF("Đang kết nối ({0})...", EncoderLabel(encoder))));
        Logger.Info("Bắt đầu phát: " + LiveStream.Describe(plan));
        var p = StartFfmpeg(plan, record != null ? _recordDir : null);
        _recordFile = recordPath;
        var s = new Session(this, p, plan, DateTime.UtcNow, reconnect, recordPath, planned);
        lock (_gate)
        {
            // người dùng bấm Dừng đúng lúc đang nối lại: đừng để một tiến trình mới chạy mồ côi
            if ((reconnect || planned) && (_stopping || _disposed)) { try { p.Kill(true); p.WaitForExit(3000); } catch { /* đã thoát */ } p.Dispose(); FinishRecord(recordPath); return; }
            _session = s;
        }
        s.Begin();
    }

    Process StartFfmpeg(LiveStream.Plan plan, string? workingDir)
    {
        var psi = new ProcessStartInfo(_exe)
        {
            RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true,
            UseShellExecute = false, CreateNoWindow = true,
            StandardOutputEncoding = System.Text.Encoding.UTF8, StandardErrorEncoding = System.Text.Encoding.UTF8,
        };
        // tên file ghi là tên trần: khỏi phải thoát dấu "\" và ":" của đường dẫn Windows trong cú pháp tee
        if (workingDir != null) psi.WorkingDirectory = workingDir;
        foreach (var a in plan.Args) psi.ArgumentList.Add(a);
        var p = Process.Start(psi) ?? throw new InvalidOperationException(Loc.T("Không chạy được FFmpeg"));
        LiveLoad.LowerPriority(p);   // 9.5: màn chiếu và PowerPoint luôn được chạy trước livestream
        return p;
    }

    /// <summary>9.4b: trong lúc chờ nối lại, ghi riêng ra file (không phát) để bản dự phòng không bị hổng suốt lúc mất mạng.
    /// Trả về sau khi hết giờ chờ, hoặc ngay khi người dùng bấm Dừng; lúc đó FFmpeg ghi đã thoát hẳn, máy quay được trả lại.</summary>
    bool WaitRecording(TimeSpan delay, string encoder)
    {
        if (_recordDir.Length == 0 || _recordBroken) return _wake.Wait(delay);
        var sw = Stopwatch.StartNew();
        string path = "";
        Process? p = null;
        Thread? pump = null;
        using var stopPump = new ManualResetEventSlim(false);
        try
        {
            LiveSetup.Config cfg; lock (_gate) cfg = _cfg;
            string name = LiveRecording.NewName(_recordDir, DateTime.Now);
            var plan = LiveStream.BuildArgs(cfg, encoder, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() / 1000.0, _hooks, name, recordOnly: true);
            var proc = p = StartFfmpeg(plan, _recordDir);
            path = _recordFile = Path.Combine(_recordDir, name);
            proc.OutputDataReceived += (_, _) => { };
            proc.ErrorDataReceived += (_, _) => { };
            proc.BeginOutputReadLine(); proc.BeginErrorReadLine();
            pump = new Thread(() => PumpFrames(proc, stopPump)) { IsBackground = true, Name = "ghi-khung-phu" };
            pump.Start();
        }
        catch (Exception ex) { Logger.Error("Không ghi được trong lúc chờ nối lại", ex); }
        var left = delay - sw.Elapsed;
        bool woken = _wake.Wait(left > TimeSpan.Zero ? left : TimeSpan.Zero);
        stopPump.Set();
        if (p != null)
        {
            try
            {
                if (pump != null && !pump.Join(1500)) p.Kill(true);
                try { p.StandardInput.Close(); } catch { /* ống đã đóng */ }
                if (!p.WaitForExit(5000)) { p.Kill(true); p.WaitForExit(3000); }
            }
            catch (Exception ex) { Logger.Error("Đóng bản ghi lỗi", ex); }
            p.Dispose();
        }
        FinishRecord(path);
        return woken;
    }

    // ---------------------------------------------------------------- 9.5: máy yếu

    /// <summary>Gọi mỗi lần có số liệu mới (từ luồng đọc tiến độ). Chậm kéo dài thì hạ 720p (đang 1080p) hoặc cảnh báo (đã 720p).</summary>
    void CheckLoad(Session s, Stats st)
    {
        int quality; bool stopping;
        lock (_gate) { quality = _cfg.Quality; stopping = _stopping || _disposed || _lowerPending; }
        if (stopping) return;
        var act = _load.Feed(st.Seconds, st.Dropped, Environment.TickCount64, quality);
        if (act == LiveLoad.Action.None) return;
        if (act == LiveLoad.Action.Warn)
        {
            Logger.Info($"Máy chưa theo kịp ở 720p (tốc độ tức thời {_load.WindowSpeed:F2}x)");
            try { LoadWarned?.Invoke(LiveLoad.StillSlowMessage); } catch (Exception ex) { Logger.Error("Xử lý cảnh báo tải lỗi", ex); }
            return;
        }
        lock (_gate) { if (_lowerPending || _lowered || _stopping || _disposed) return; _lowerPending = true; }
        Logger.Info($"Máy không theo kịp ở 1080p (tốc độ tức thời {_load.WindowSpeed:F2}x), hạ xuống 720p");
        s.Kill();   // Watch thấy cờ _lowerPending khi FFmpeg thoát và chạy lại ở 720p
    }

    /// <summary>Đổi sang 720p: chất lượng, rồi dựng lại khung phủ đúng kích thước mới TRƯỚC khi FFmpeg mới chạy (khung sai kích thước làm hình vỡ).</summary>
    void ApplyLower()
    {
        lock (_gate) _cfg.Quality = 720;   // phải đổi TRƯỚC khi tăng phiên bản: khung đang dựng dở ở kích thước cũ sẽ bị bỏ
        Volatile.Write(ref _lowered, true);
        Interlocked.Increment(ref _frameVersion);
        _frame = RenderNow();
        try { LoweredQuality?.Invoke(LiveLoad.LoweredMessage); } catch (Exception ex) { Logger.Error("Xử lý báo hạ chất lượng lỗi", ex); }
    }

    /// <summary>Bơm khung phủ hiện tại vào stdin của FFmpeg cho tới khi được bảo dừng hoặc ống đóng.</summary>
    void PumpFrames(Process p, ManualResetEventSlim stop, Action? sent = null)
    {
        var sw = Stopwatch.StartNew();
        long n = 0;
        double step = 1000.0 / LiveStream.OverlayFps;
        try
        {
            var stream = p.StandardInput.BaseStream;
            while (!stop.IsSet)
            {
                var f = _frame;
                stream.Write(f, 0, f.Length);
                stream.Flush();
                sent?.Invoke();
                n++;
                double due = n * step, now = sw.Elapsed.TotalMilliseconds;
                if (now - due > 1000) { sw.Restart(); n = 0; continue; }   // bị chặn lâu (mạng chậm): đừng bơm bù một lúc
                if (due > now && stop.Wait(TimeSpan.FromMilliseconds(due - now))) break;
            }
        }
        catch (IOException) { /* FFmpeg đã thoát */ }
        catch (ObjectDisposedException) { }
        catch (Exception ex) { Logger.Error("Bơm khung phủ lỗi", ex); }
    }

    public static string EncoderLabel(string e) => e switch
    {
        "h264_nvenc" => Loc.T("card NVIDIA"),
        "h264_qsv" => Loc.T("card Intel"),
        "h264_amf" => Loc.T("card AMD"),
        _ => "CPU",
    };

    void SetState(State st, string msg)
    {
        lock (_gate) { Current = st; Message = msg; }
        try { StateChanged?.Invoke(st, msg); } catch (Exception ex) { Logger.Error("Xử lý sự kiện trạng thái phát lỗi", ex); }
    }

    /// <summary>Một lần chạy FFmpeg: giữ tiến trình, luồng bơm khung phủ, luồng đọc tiến độ và nhật ký lỗi.</summary>
    sealed class Session
    {
        readonly LiveStreamer _o; readonly Process _p; readonly LiveStream.Plan _plan; readonly DateTime _started;
        readonly Thread _pump, _out, _err;
        readonly ManualResetEventSlim _stopPump = new(false), _done = new(false);
        readonly Queue<string> _tail = new();
        volatile bool _live;
        double _maxSeconds;                  // thời gian phát xa nhất đã thấy
        long _advancedAt;                    // Environment.TickCount64 lúc nó tăng gần nhất
        volatile bool _stalled;
        DateTime _liveAt;
        readonly bool _isReconnect;
        readonly bool _planned;              // 9.5: chạy lại do app chủ động (hạ 720p): có hạn chờ kết nối như nối lại, nhưng không tính là nối lại
        readonly string _recordPath;

        public Session(LiveStreamer o, Process p, LiveStream.Plan plan, DateTime started, bool isReconnect = false, string recordPath = "", bool planned = false)
        {
            _o = o; _p = p; _plan = plan; _started = started; _isReconnect = isReconnect; _recordPath = recordPath; _planned = planned;
            _pump = new Thread(Pump) { IsBackground = true, Name = "phat-khung-phu" };
            _out = new Thread(ReadProgress) { IsBackground = true, Name = "phat-tien-do" };
            _err = new Thread(ReadErrors) { IsBackground = true, Name = "phat-loi" };
        }

        public void Begin()
        {
            _out.Start(); _err.Start(); _pump.Start();
            new Thread(Watch) { IsBackground = true, Name = "phat-cho-thoat" }.Start();
            new Thread(CheckStall) { IsBackground = true, Name = "phat-canh-dung" }.Start();
        }

        public void WaitDone(int ms) => _done.Wait(ms);

        /// <summary>9.5: giết tiến trình để bộ phát chạy lại ở chất lượng thấp hơn (không phải lỗi, không tính là nối lại).</summary>
        public void Kill() { try { _p.Kill(true); } catch { /* đã thoát */ } }

        void CheckStall()
        {
            while (!_p.WaitForExit(1000))
            {
                if (_stopPump.IsSet) continue;
                // đang phát: không tiến quá StallAfter. Lần NỐI LẠI hoặc chạy lại ở 720p: quá ConnectTimeout vẫn chưa lên sóng (lần đầu thì người bấm tự quyết).
                bool stuck = _live ? Environment.TickCount64 - Interlocked.Read(ref _advancedAt) >= StallAfter.TotalMilliseconds
                                   : (_isReconnect || _planned) && DateTime.UtcNow - _started >= ConnectTimeout;
                if (!stuck) continue;
                _stalled = true;
                Logger.Info("Luồng phát đứng im, ngắt để nối lại");
                try { _p.Kill(true); } catch { /* đã thoát */ }
                return;
            }
        }

        /// <summary>Dừng êm: ngừng bơm, đóng ống (FFmpeg thấy hết khung phủ thì kết thúc luồng); quá hạn thì giết.</summary>
        public void Stop(int graceMs)
        {
            _stopPump.Set();
            // Luồng bơm còn kẹt sau 1,5 giây nghĩa là FFmpeg không đọc ống nữa (đang kẹt ở bước kết nối máy chủ). Lúc đó đóng ống sẽ phải chờ
            // lệnh ghi đang kẹt xong, có khi hàng chục giây (đã gặp khi thử). FFmpeg chưa phát gì thì không có gì cần ghi nốt: dừng cưỡng bức luôn.
            bool pumpDone = false;
            try { pumpDone = _pump.Join(1500); } catch { /* bỏ */ }
            if (!pumpDone)
            {
                Logger.Info("Ống khung phủ đang bị chặn (FFmpeg chưa đọc), dừng cưỡng bức");
                try { _p.Kill(true); } catch { /* đã thoát */ }
            }
            try { _p.StandardInput.Close(); } catch { /* ống đã đóng */ }
            if (!_p.WaitForExit(graceMs))
            {
                Logger.Info("FFmpeg không thoát êm sau " + graceMs + " ms, dừng cưỡng bức");
                try { _p.Kill(true); } catch { /* đã thoát */ }
                _p.WaitForExit(3000);
            }
        }

        void Pump() => _o.PumpFrames(_p, _stopPump, () => Interlocked.Increment(ref _o._framesSent));

        void ReadProgress()
        {
            var kv = new List<string>();
            try
            {
                string? line;
                while ((line = _p.StandardOutput.ReadLine()) != null)
                {
                    kv.Add(line);
                    if (!line.StartsWith("progress=", StringComparison.Ordinal)) continue;
                    var st = ParseProgress(kv); kv.Clear();
                    if (st == null) continue;
                    _o.Last = st;
                    if (st.Seconds > _maxSeconds) { _maxSeconds = st.Seconds; Interlocked.Exchange(ref _advancedAt, Environment.TickCount64); }
                    if (!_live && st.Seconds > 0)
                    {
                        _live = true; _liveAt = DateTime.UtcNow;
                        lock (_o._gate) _o._everLive = true;
                        if (_isReconnect) { Interlocked.Increment(ref _o._reconnects); Logger.Info($"Đã nối lại luồng phát (lần thứ {_o.Reconnects} trong buổi)"); }
                        _o.SetState(State.Live, Loc.TF("Đang phát · {0} · {1}x{2}", EncoderLabel(_plan.Encoder), _plan.Spec.Width, _plan.Spec.Height));
                    }
                    try { _o.StatsChanged?.Invoke(st); } catch { /* giao diện lỗi không được làm hỏng bộ phát */ }
                    if (_live) _o.CheckLoad(this, st);
                }
            }
            catch (Exception ex) { Logger.Error("Đọc tiến độ phát lỗi", ex); }
        }

        void ReadErrors()
        {
            try
            {
                string? line;
                while ((line = _p.StandardError.ReadLine()) != null)
                {
                    string safe = LiveStream.Redact(line, _plan.Secrets);
                    lock (_tail) { _tail.Enqueue(safe); while (_tail.Count > 60) _tail.Dequeue(); }
                    if (_recordPath.Length > 0 && LiveRecording.IsRecordFailure(line))
                    {
                        _o._recordBroken = true;
                        _o.WarnRecord(Loc.T("Ghi dự phòng bị dừng (ổ đĩa đầy hoặc bị rút). Buổi phát vẫn chạy."));
                    }
                }
            }
            catch (Exception ex) { Logger.Error("Đọc nhật ký FFmpeg lỗi", ex); }
        }

        string TailText() { lock (_tail) return string.Join("\n", _tail); }

        void Watch()
        {
            try
            {
                _p.WaitForExit();
                _out.Join(2000); _err.Join(2000);
                _stopPump.Set();
                int code = _p.ExitCode;
                string log = LiveRecording.CleanLog(TailText());
                // bị bộ canh ngắt: nhật ký FFmpeg không có lỗi gì, ghi rõ để được coi là mất mạng
                if (_stalled) log = "Connection timed out (luồng phát đứng im)";
                _o.FinishRecord(_recordPath);
                bool stopping; bool fallbackTried;
                lock (_o._gate) { stopping = _o._stopping; fallbackTried = _o._fallbackTried; }
                TimeSpan up = DateTime.UtcNow - _started;
                Logger.Info($"FFmpeg thoát mã {code} sau {up.TotalSeconds:F1}s. Cuối nhật ký:\n{LiveSetup.Tail(log, 1500)}");
                if (stopping) { _o.SetState(State.Idle, Loc.T("Đã dừng phát.")); return; }

                // 9.5: chủ động hạ 720p (không phải lỗi): chạy lại ngay, không chờ, không tính là nối lại
                bool lower;
                lock (_o._gate) { lower = _o._lowerPending; _o._lowerPending = false; }
                if (lower)
                {
                    try
                    {
                        _o.ApplyLower();
                        _o.Launch(_plan.Encoder, startMsg: Loc.T("Máy không theo kịp: đang chạy lại ở 720p..."), planned: true);
                        return;
                    }
                    catch (Exception ex) { Logger.Error("Chạy lại ở 720p không được", ex); }
                }

                // bộ mã hoá phần cứng lỗi lúc mới bật: chạy lại bằng CPU (một lần)
                if (!fallbackTried && LiveStream.IsHardware(_plan.Encoder) && up < FallbackWindow && LiveStream.IsEncoderFailure(log))
                {
                    lock (_o._gate) { _o._fallbackTried = true; _o.UsedFallback = true; }
                    Logger.Info("Bộ mã hoá " + _plan.Encoder + " lỗi, chuyển sang CPU (libx264)");
                    try
                    {
                        _o.SetState(State.Starting, Loc.TF("{0} không chạy được bộ mã hoá, chuyển sang CPU...", EncoderLabel(_plan.Encoder)));
                        _o.Launch(FfmpegInfo.Software);
                        return;
                    }
                    catch (Exception ex) { Logger.Error("Chuyển sang CPU không được", ex); }
                }

                // 9.4a: rớt giữa buổi thì tự nối lại
                bool everLive; int attemptsSoFar;
                lock (_o._gate) { everLive = _o._everLive; attemptsSoFar = _o._attempt; }
                TimeSpan liveFor = _live ? DateTime.UtcNow - _liveAt - (_stalled ? StallAfter : TimeSpan.Zero) : TimeSpan.Zero;
                var dec = LiveRecover.Decide(log, everLive, attemptsSoFar, liveFor);
                Logger.Info($"Nối lại? {(dec.Retry ? "có" : "không")} (lần {dec.Attempt}): {dec.Why}");
                if (dec.Retry)
                {
                    lock (_o._gate) _o._attempt = dec.Attempt;
                    _o.SetState(State.Reconnecting, LiveRecover.WaitMessage(dec, _o.Reconnects));
                    if (_o.WaitRecording(TimeSpan.FromSeconds(dec.DelaySeconds), _plan.Encoder) || _o._stopping || _o._disposed) { _o.SetState(State.Idle, Loc.T("Đã dừng phát.")); return; }
                    try { _o.Launch(_plan.Encoder, reconnect: true); return; }
                    catch (Exception ex) { Logger.Error("Nối lại không được", ex); }
                }

                string why = LiveStream.ExplainError(log);
                _o.SetState(State.Failed, code == 0 ? Loc.T("Luồng phát đã kết thúc.") : why);
            }
            catch (Exception ex) { Logger.Error("Theo dõi FFmpeg lỗi", ex); _o.SetState(State.Failed, Loc.T("Bộ phát gặp lỗi. Chi tiết đã ghi vào nhật ký.")); }
            finally { _done.Set(); }
        }
    }

    // ---------------------------------------------------------------- đọc -progress

    /// <summary>Đọc một khối <c>-progress</c> (các dòng khoá=giá trị cho đến dòng <c>progress=</c>). Null nếu không có thời gian phát.</summary>
    public static Stats? ParseProgress(IEnumerable<string> lines)
    {
        double sec = 0, kbps = 0, fps = 0, speed = 0; int drop = 0; bool any = false;
        var ci = CultureInfo.InvariantCulture;
        foreach (var raw in lines)
        {
            int i = raw.IndexOf('=');
            if (i <= 0) continue;
            string k = raw[..i].Trim(), v = raw[(i + 1)..].Trim();
            switch (k)
            {
                case "out_time_us" or "out_time_ms":   // out_time_ms của FFmpeg cũng tính bằng micro giây
                    if (long.TryParse(v, NumberStyles.Integer, ci, out var us) && us > 0) { sec = us / 1_000_000.0; any = true; }
                    break;
                case "bitrate":
                    if (v.EndsWith("kbits/s", StringComparison.Ordinal) && double.TryParse(v[..^7], NumberStyles.Float, ci, out var b)) kbps = b;
                    break;
                case "fps":
                    double.TryParse(v, NumberStyles.Float, ci, out fps);
                    break;
                case "speed":
                    double.TryParse(v.TrimEnd('x', ' '), NumberStyles.Float, ci, out speed);
                    break;
                case "drop_frames":
                    int.TryParse(v, NumberStyles.Integer, ci, out drop);
                    break;
            }
        }
        return any ? new Stats(sec, kbps, fps, speed, drop) : null;
    }
}
