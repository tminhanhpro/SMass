using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using TrinhChieu.Services;

namespace TrinhChieu.Views;

/// <summary>9.3c: phát trực tiếp bằng app (không cần OBS). Chọn nơi phát (YouTube, Facebook hoặc địa chỉ riêng), dán khoá luồng, chọn chất lượng,
/// bắt đầu và dừng (phải bấm hai lần để khỏi lỡ tay trong giờ lễ), đổi bố cục ngay lúc đang phát. Đóng hộp không dừng buổi phát.
/// Máy quay và micro chọn ở hộp 9.1b (nút bên dưới).</summary>
public sealed class SelfLiveDialog : Window
{
    readonly StackPanel _panel = new() { Margin = new Thickness(20), Spacing = 10 };
    readonly TextBox _url = new() { Watermark = "rtmps://a.rtmps.youtube.com:443/live2", HorizontalAlignment = HorizontalAlignment.Stretch };
    readonly TextBox _key = new() { PasswordChar = '●', Watermark = Loc.T("Khoá luồng (Stream key)"), HorizontalAlignment = HorizontalAlignment.Stretch };
    readonly CheckBox _showKey = new() { Content = Loc.T("Hiện khoá luồng") };
    readonly TextBlock _note = new() { TextWrapping = TextWrapping.Wrap, Opacity = 0.8 };
    readonly ComboBox _quality = new() { ItemsSource = new[] { Loc.T("1080p (khi máy có card mã hoá)"), Loc.T("720p (máy yếu hoặc mạng yếu)") }, SelectedIndex = 0, HorizontalAlignment = HorizontalAlignment.Stretch };
    readonly CheckBox _tls = new() { Content = Loc.T("Kiểm tra chứng chỉ máy chủ (chỉ tắt khi báo lỗi chứng chỉ mà chắc địa chỉ đúng)"), IsChecked = true };
    readonly RadioButton _lCamera = new() { GroupName = "selflive-layout", Content = Loc.T("Toàn máy quay") };
    readonly RadioButton _lSlide = new() { GroupName = "selflive-layout", Content = Loc.T("Toàn slide") };
    readonly RadioButton _lBottom = new() { GroupName = "selflive-layout", Content = Loc.T("Slide ở đáy") };
    readonly ComboBox _pct = new() { ItemsSource = new[] { "25%", "30%", "35%", "40%", "45%", "50%" }, SelectedIndex = 3, Width = 100 };
    readonly StackPanel _pctRow = new() { Orientation = Orientation.Horizontal, Spacing = 8 };
    readonly TextBlock _device = new() { TextWrapping = TextWrapping.Wrap, Opacity = 0.8 };
    readonly TextBlock _status = new() { TextWrapping = TextWrapping.Wrap, FontWeight = FontWeight.SemiBold };
    readonly TextBlock _stats = new() { TextWrapping = TextWrapping.Wrap, Opacity = 0.85 };
    readonly TextBlock _result = new() { TextWrapping = TextWrapping.Wrap };
    readonly Button _go = new() { Content = Loc.T("Bắt đầu phát"), HorizontalAlignment = HorizontalAlignment.Stretch, Padding = new Thickness(16, 12), FontWeight = FontWeight.Bold };
    readonly Button _devices = new() { Content = Loc.T("Máy quay và micro...") };
    readonly Button _save = new() { Content = Loc.T("Lưu") };
    // 9.4c: lệch tiếng/hình
    readonly NumericUpDown _delay = new() { Minimum = -LiveSync.MaxDelayMs, Maximum = LiveSync.MaxDelayMs, Increment = 20, FormatString = "0", Width = 150, Value = 0 };
    readonly Button _measure = new() { Content = Loc.T("Đo bằng tiếng vỗ tay...") };
    // 9.4b: ghi dự phòng
    readonly CheckBox _record = new() { Content = Loc.T("Ghi file dự phòng trên máy trong lúc phát") };
    readonly TextBlock _recordDir = new() { TextWrapping = TextWrapping.Wrap, Opacity = 0.8 };
    readonly TextBlock _recordState = new() { TextWrapping = TextWrapping.Wrap };
    readonly Button _pickDir = new() { Content = Loc.T("Chọn thư mục ghi...") };
    readonly Button _openDir = new() { Content = Loc.T("Mở thư mục ghi") };
    readonly List<Control> _targetControls = new();
    bool _loading, _armed, _busy;

    public SelfLiveDialog()
    {
        Title = Loc.T("Phát trực tiếp bằng app (không cần OBS)");
        Width = 540;
        MaxHeight = 760;
        SizeToContent = SizeToContent.Height;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Content = new ScrollViewer { Content = _panel, VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto };

        _panel.Children.Add(new TextBlock { Text = Loc.T("Phát trực tiếp bằng app"), FontWeight = FontWeight.SemiBold, FontSize = 16 });
        _panel.Children.Add(_status);
        _panel.Children.Add(_stats);

        _panel.Children.Add(new TextBlock { Text = Loc.T("Phát tới đâu"), FontWeight = FontWeight.SemiBold });
        var presets = new WrapPanel { Orientation = Orientation.Horizontal };
        foreach (var p in LiveStream.Presets)
        {
            var preset = p;
            var b = new Button { Content = preset.Name, Margin = new Thickness(0, 0, 8, 8) };
            b.Click += (_, _) => { _url.Text = preset.Url; _note.Text = Loc.T(preset.Note); };
            presets.Children.Add(b);
            _targetControls.Add(b);
        }
        _panel.Children.Add(presets);
        _panel.Children.Add(_url);
        _panel.Children.Add(_key);
        _panel.Children.Add(_showKey);
        _panel.Children.Add(_note);
        _targetControls.AddRange(new Control[] { _url, _key, _quality, _tls });
        _panel.Children.Add(new TextBlock { Text = Loc.T("Chất lượng hình"), FontWeight = FontWeight.SemiBold });
        _panel.Children.Add(_quality);
        _panel.Children.Add(_tls);

        _panel.Children.Add(new TextBlock { Text = Loc.T("Bố cục hình (đổi được ngay lúc đang phát, luồng không ngắt)"), FontWeight = FontWeight.SemiBold });
        var layoutRow = new WrapPanel { Orientation = Orientation.Horizontal };
        foreach (var r in new[] { _lBottom, _lSlide, _lCamera }) { r.Margin = new Thickness(0, 0, 12, 0); layoutRow.Children.Add(r); }
        _panel.Children.Add(layoutRow);
        _pctRow.Children.Add(new TextBlock { Text = Loc.T("Chiều cao dải slide ở đáy:"), VerticalAlignment = VerticalAlignment.Center });
        _pctRow.Children.Add(_pct);
        _panel.Children.Add(_pctRow);
        _panel.Children.Add(_device);

        _panel.Children.Add(new TextBlock { Text = Loc.T("Lệch tiếng và hình"), FontWeight = FontWeight.SemiBold });
        var syncRow = new WrapPanel { Orientation = Orientation.Horizontal };
        syncRow.Children.Add(new TextBlock { Text = Loc.T("Làm trễ tiếng (ms):"), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) });
        _delay.Margin = new Thickness(0, 0, 8, 0);
        syncRow.Children.Add(_delay);
        syncRow.Children.Add(_measure);
        _panel.Children.Add(syncRow);
        _panel.Children.Add(new TextBlock { Text = Loc.T("Số dương: tiếng ra muộn hơn. Số âm: tiếng ra sớm hơn. Đổi khi chưa phát."), TextWrapping = TextWrapping.Wrap, Opacity = 0.8 });

        _panel.Children.Add(new TextBlock { Text = Loc.T("Ghi dự phòng"), FontWeight = FontWeight.SemiBold });
        _panel.Children.Add(_record);
        _panel.Children.Add(_recordDir);
        var recordRow = new WrapPanel { Orientation = Orientation.Horizontal };
        foreach (var b in new[] { _pickDir, _openDir }) { b.Margin = new Thickness(0, 0, 8, 8); recordRow.Children.Add(b); }
        _panel.Children.Add(recordRow);
        _panel.Children.Add(_recordState);

        _panel.Children.Add(_go);
        _panel.Children.Add(_result);
        var bottom = new WrapPanel { Orientation = Orientation.Horizontal };
        var close = new Button { Content = Loc.T("Đóng (buổi phát vẫn chạy)") };
        foreach (var b in new[] { _save, _devices, close }) { b.Margin = new Thickness(0, 0, 8, 8); bottom.Children.Add(b); }
        _panel.Children.Add(bottom);

        _showKey.IsCheckedChanged += (_, _) => _key.PasswordChar = _showKey.IsChecked == true ? '\0' : '●';
        _save.Click += (_, _) => { if (SaveConfig(out _)) _result.Text = Loc.T("Đã lưu. Khoá luồng được mã hoá trong file cấu hình."); };
        _devices.Click += (_, _) => new LiveDeviceDialog().ShowDialog(this);
        close.Click += (_, _) => Close();
        _go.Click += async (_, _) => await OnGoAsync();
        foreach (var r in new[] { _lCamera, _lSlide, _lBottom }) r.IsCheckedChanged += (_, _) => { if (!_loading && r.IsChecked == true) LayoutChanged(); };
        _pct.SelectionChanged += (_, _) => { if (!_loading) LayoutChanged(); };

        _delay.ValueChanged += (_, _) => { if (!_loading) SaveDelay(); };
        _measure.Click += async (_, _) =>
        {
            if (SelfLive.IsRunning) { _result.Text = Loc.T("Đang phát, máy quay đang bận. Đo trước khi phát."); return; }
            var ms = await new AvSyncDialog().ShowDialog<int?>(this);
            if (ms is int v) _delay.Value = v;
        };
        _record.IsCheckedChanged += (_, _) => { if (!_loading) SaveRecordChoice(null); };
        _pickDir.Click += async (_, _) => await PickRecordDirAsync();
        _openDir.Click += (_, _) => OpenRecordDir();

        SelfLive.RecordWarned += OnRecordWarned;
        SelfLive.StateChanged += OnState;
        SelfLive.StatsChanged += OnStats;
        SelfLive.QualityLowered += OnLowered;
        SelfLive.LoadWarned += OnLoadWarned;
        Closed += (_, _) =>
        {
            SelfLive.StateChanged -= OnState; SelfLive.StatsChanged -= OnStats; SelfLive.RecordWarned -= OnRecordWarned;
            SelfLive.QualityLowered -= OnLowered; SelfLive.LoadWarned -= OnLoadWarned;
        };
        Opened += (_, _) => { LoadConfig(); Refresh(); };
    }

    // ---- cấu hình ----

    void LoadConfig()
    {
        _loading = true;
        try
        {
            var c = LiveSetup.Load();
            _url.Text = c.StreamUrl;
            _key.Text = c.StreamKey;
            _quality.SelectedIndex = LiveStream.NormalizeQuality(c.Quality) == 720 ? 1 : 0;
            _tls.IsChecked = c.TlsVerify;
            _record.IsChecked = c.Record;
            _delay.Value = LiveSync.Clamp(c.AudioDelayMs);
            ShowRecordDir(c);
            var m = LiveLayout.Parse(c.Layout);
            _lCamera.IsChecked = m == LiveLayout.Mode.Camera;
            _lSlide.IsChecked = m == LiveLayout.Mode.Slide;
            _lBottom.IsChecked = m == LiveLayout.Mode.Bottom;
            int idx = Array.IndexOf(new[] { 25, 30, 35, 40, 45, 50 }, LiveLayout.ClampPercent(c.BottomPercent) / 5 * 5);
            _pct.SelectedIndex = idx < 0 ? 3 : idx;
            string v = LiveSetup.HasVideo(c) ? LiveSetup.VideoLabel(c) : Loc.T("không dùng máy quay (chỉ phát slide)");
            string a = c.AudioName.Length > 0 ? c.AudioName : (c.NetAudio && c.NetUrl.Length > 0 ? Loc.T("tiếng từ điện thoại") : Loc.T("không dùng micro (phát đường tiếng im lặng)"));
            _device.Text = Loc.TF("Máy quay: {0}. Micro: {1}. Đổi ở nút \"Máy quay và micro...\".", v, a);
        }
        finally { _loading = false; }
        UpdatePctRow();
    }

    LiveLayout.Mode WantedMode() => _lCamera.IsChecked == true ? LiveLayout.Mode.Camera : _lSlide.IsChecked == true ? LiveLayout.Mode.Slide : LiveLayout.Mode.Bottom;
    int WantedPercent() => _pct.SelectedItem is string t && int.TryParse(t.TrimEnd('%'), out int v) ? LiveLayout.ClampPercent(v) : LiveLayout.DefaultPercent;
    void UpdatePctRow() => _pctRow.IsVisible = WantedMode() == LiveLayout.Mode.Bottom;

    /// <summary>Ghi vào live.json, bắt đầu từ bản đã lưu để không làm mất máy quay/micro chọn ở hộp 9.1b. Trả về false (kèm lý do trong <paramref name="cfg"/> không dùng) nếu địa chỉ hoặc khoá chưa đúng.</summary>
    bool SaveConfig(out LiveSetup.Config cfg)
    {
        cfg = LiveSetup.Load();
        string url = (_url.Text ?? "").Trim(), key = (_key.Text ?? "").Trim();
        // dán cả "địa chỉ/khoá" vào ô địa chỉ (kiểu YouTube, Facebook): tách ra
        if (key.Length == 0 && LiveStream.TrySplit(url, out var u, out var k)) { url = u; key = k; _url.Text = u; _key.Text = k; }
        string bad = LiveStream.ValidateTarget(url, key);
        if (bad.Length > 0) { _result.Text = bad; return false; }
        cfg.StreamUrl = url;
        cfg.StreamKey = key;
        cfg.Quality = _quality.SelectedIndex == 1 ? 720 : 1080;
        cfg.TlsVerify = _tls.IsChecked == true;
        cfg.Layout = LiveLayout.Key(WantedMode());
        cfg.BottomPercent = WantedPercent();
        cfg.Record = _record.IsChecked == true;
        cfg.AudioDelayMs = WantedDelay();
        try { LiveSetup.Save(cfg); }
        catch (Exception ex) { Logger.Error("Lưu cấu hình phát lỗi", ex); _result.Text = Loc.T("Không lưu được: ") + ex.Message; return false; }
        string warn = LiveStream.Warn(url);
        if (warn.Length > 0) _note.Text = warn;
        return true;
    }

    /// <summary>Đổi bố cục: nhớ vào live.json (chỉ phần bố cục) và đẩy ngay lên luồng nếu đang phát.</summary>
    void LayoutChanged()
    {
        UpdatePctRow();
        var mode = WantedMode(); int pct = WantedPercent();
        try
        {
            var c = LiveSetup.Load();
            c.Layout = LiveLayout.Key(mode); c.BottomPercent = pct;
            LiveSetup.Save(c);
            bool hasCam = LiveSetup.HasVideo(c);
            if (SelfLive.IsRunning)
            {
                SelfLive.SetLayout(mode, pct);
                var eff = LiveLayout.Effective(mode, hasCam);
                _result.Text = eff == mode ? Loc.TF("Đã đổi sang \"{0}\", luồng vẫn chạy.", LiveLayout.Name(mode)) : Loc.T("Chưa chọn máy quay nên chỉ phát được toàn slide.");
            }
        }
        catch (Exception ex) { Logger.Error("Đổi bố cục phát lỗi", ex); _result.Text = Loc.T("Không đổi được bố cục: ") + ex.Message; }
    }

    int WantedDelay() => LiveSync.Clamp((int)(_delay.Value ?? 0));

    void SaveDelay()
    {
        try { var c = LiveSetup.Load(); c.AudioDelayMs = WantedDelay(); LiveSetup.Save(c); }
        catch (Exception ex) { Logger.Error("Lưu độ trễ tiếng lỗi", ex); _result.Text = Loc.T("Không lưu được: ") + ex.Message; }
    }

    // ---- ghi dự phòng (9.4b) ----

    void ShowRecordDir(LiveSetup.Config c)
    {
        string dir = LiveRecording.DirFor(c);
        long free = LiveRecording.FreeBytes(dir);
        _recordDir.Text = Loc.TF("Thư mục: {0}", dir) + (free >= 0 ? Loc.TF(" · còn trống {0}", LiveRecording.SizeText(free)) : "")
            + Loc.T("\n1080p tốn khoảng 2 GB mỗi giờ, 720p khoảng 1,2 GB. App không tự xoá bản ghi cũ.");
    }

    /// <summary>Nhớ riêng phần ghi vào live.json (không đòi phải điền xong nơi phát và khoá).</summary>
    void SaveRecordChoice(string? newDir)
    {
        try
        {
            var c = LiveSetup.Load();
            c.Record = _record.IsChecked == true;
            if (newDir != null) c.RecordDir = newDir;
            LiveSetup.Save(c);
            ShowRecordDir(c);
        }
        catch (Exception ex) { Logger.Error("Lưu lựa chọn ghi lỗi", ex); _result.Text = Loc.T("Không lưu được: ") + ex.Message; }
    }

    async Task PickRecordDirAsync()
    {
        try
        {
            var picked = await StorageProvider.OpenFolderPickerAsync(new Avalonia.Platform.Storage.FolderPickerOpenOptions { Title = Loc.T("Chọn thư mục ghi dự phòng") });
            if (picked.Count == 0) return;
            string? dir = picked[0].Path.IsAbsoluteUri && picked[0].Path.IsFile ? picked[0].Path.LocalPath : null;
            if (dir == null) { _result.Text = Loc.T("Chỉ chọn được thư mục trên máy hoặc ổ USB."); return; }
            string no = LiveRecording.Check(dir);
            if (no.Length > 0) { _result.Text = no; return; }
            SaveRecordChoice(dir);
        }
        catch (Exception ex) { Logger.Error("Chọn thư mục ghi lỗi", ex); _result.Text = Loc.T("Không chọn được thư mục: ") + ex.Message; }
    }

    void OpenRecordDir()
    {
        try
        {
            string dir = LiveRecording.DirFor(LiveSetup.Load());
            Directory.CreateDirectory(dir);
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(dir) { UseShellExecute = true });
        }
        catch (Exception ex) { Logger.Error("Mở thư mục ghi lỗi", ex); _result.Text = Loc.T("Không mở được thư mục: ") + ex.Message; }
    }

    void OnRecordWarned(string msg) => Dispatcher.UIThread.Post(ShowRecordState);

    // ---- 9.5: máy yếu ----

    /// <summary>App vừa tự hạ xuống 720p giữa buổi phát: cập nhật ô chọn (đã được nhớ vào live.json) và hiện lời báo.</summary>
    void OnLowered(string msg) => Dispatcher.UIThread.Post(() =>
    {
        _loading = true;
        try { _quality.SelectedIndex = 1; } finally { _loading = false; }
        _note.Text = msg;
    });

    void OnLoadWarned(string msg) => Dispatcher.UIThread.Post(() => _note.Text = msg);

    /// <summary>Trước khi phát: máy yếu thì tự chọn 720p (một lần cho mỗi máy và bộ mã hoá) hoặc chỉ nhắc. Chọn lại 1080p rồi bấm Bắt đầu thì app tôn trọng,
    /// chỉ nhắc, và nếu chạy không nổi thì bộ đo tải sẽ tự hạ 720p lúc đang phát.</summary>
    void ApplyWeakAdvice(LiveSetup.Config cfg, string encoder)
    {
        var adv = LiveLoad.Before(cfg.Quality, encoder, Environment.ProcessorCount);
        if (adv.Verdict == LiveLoad.Verdict.Fine) return;
        if (adv.Verdict == LiveLoad.Verdict.Lower && cfg.WeakNoticeSig != adv.Sig)
        {
            cfg.Quality = 720;
            cfg.WeakNoticeSig = adv.Sig;
            try { LiveSetup.Save(cfg); }
            catch (Exception ex) { Logger.Error("Lưu 720p cho máy yếu lỗi", ex); }
            _loading = true;
            try { _quality.SelectedIndex = 1; } finally { _loading = false; }
            _note.Text = adv.Message;
            return;
        }
        _note.Text = adv.Verdict == LiveLoad.Verdict.Lower ? adv.KeepMessage : adv.Message;
    }

    void ShowRecordState()
    {
        string file = SelfLive.IsRunning ? SelfLive.RecordFile : "";
        string warn = SelfLive.RecordWarning;
        string text = file.Length > 0 ? Loc.TF("● Đang ghi: {0} · {1}", Path.GetFileName(file), LiveRecording.SizeText(LiveRecording.Size(file))) : "";
        if (warn.Length > 0) text = text.Length > 0 ? text + "\n" + warn : warn;
        _recordState.Text = text;
        _recordState.Foreground = warn.Length > 0 ? Brushes.OrangeRed : null;
    }

    // ---- bắt đầu / dừng ----

    async Task OnGoAsync()
    {
        if (_busy) return;
        bool running = SelfLive.IsRunning;
        // Bắt đầu phải bấm hai lần; dừng phải xác nhận ở hộp cảnh báo, để tránh lỡ tay trong giờ lễ
        if (running) { if (!await ConfirmOffDialog.AskLiveAsync(this)) return; }
        else if (!_armed)
        {
            if (!SaveConfig(out _)) return;
            _armed = true;
            _go.Content = Loc.T("Bấm lần nữa để BẮT ĐẦU PHÁT (khán giả sẽ thấy)");
            _ = DisarmLater();
            return;
        }
        _armed = false;
        _busy = true;
        _go.IsEnabled = false;
        try
        {
            if (running)
            {
                _result.Text = Loc.T("Đang dừng...");
                await SelfLive.StopAsync();
                _result.Text = Loc.T("Đã dừng phát.");
            }
            else
            {
                if (!SaveConfig(out var cfg)) return;
                _result.Text = Loc.T("Đang kiểm tra FFmpeg...");
                var probe = await Task.Run(FfmpegInfo.Check);
                if (probe.Path == null || probe.Version.Length == 0) { _result.Text = probe.Note; return; }
                string enc = probe.Encoder.Length > 0 ? probe.Encoder : FfmpegInfo.Software;
                ApplyWeakAdvice(cfg, enc);   // 9.5: có thể đổi cfg.Quality sang 720
                _result.Text = Loc.T("Đang kết nối...");
                string err = await Task.Run(() => SelfLive.Start(probe.Path, enc, cfg));
                _result.Text = err;
            }
        }
        catch (Exception ex) { Logger.Error("Bắt đầu/dừng phát lỗi", ex); _result.Text = Loc.T("Lỗi: ") + ex.Message; }
        finally { _busy = false; _go.IsEnabled = true; Refresh(); }
    }

    async Task DisarmLater()
    {
        await Task.Delay(5000);
        if (!_armed) return;
        _armed = false;
        Dispatcher.UIThread.Post(Refresh);
    }

    // ---- hiển thị trạng thái ----

    void OnState(LiveStreamer.State st, string msg) => Dispatcher.UIThread.Post(Refresh);

    void OnStats(LiveStreamer.Stats s) => Dispatcher.UIThread.Post(() => ShowStats(s));

    void Refresh()
    {
        var st = SelfLive.State;
        bool active = SelfLive.IsRunning;
        _status.Text = st switch
        {
            LiveStreamer.State.Live => Loc.T("● ĐANG PHÁT · ") + SelfLive.Message.Replace(Loc.T("Đang phát · "), ""),
            LiveStreamer.State.Starting => SelfLive.Message,
            LiveStreamer.State.Reconnecting => Loc.T("● MẤT KẾT NỐI · ") + SelfLive.Message,
            LiveStreamer.State.Stopping => SelfLive.Message,
            LiveStreamer.State.Failed => Loc.T("Phát không được. ") + SelfLive.Message,
            _ => Loc.T("Chưa phát. Điền nơi phát và khoá luồng rồi bấm Bắt đầu."),
        };
        _status.Foreground = st is LiveStreamer.State.Failed or LiveStreamer.State.Reconnecting ? Brushes.OrangeRed : null;
        if (!_armed) _go.Content = active ? Loc.T("Dừng phát") : Loc.T("Bắt đầu phát");
        _go.IsEnabled = !_busy && st != LiveStreamer.State.Stopping;
        foreach (var c in _targetControls) c.IsEnabled = !active;   // đang phát thì không đổi nơi phát/chất lượng
        _save.IsEnabled = !active;
        _delay.IsEnabled = _measure.IsEnabled = !active;
        _record.IsEnabled = _pickDir.IsEnabled = !active;   // đang phát thì không bật/tắt ghi
        ShowRecordState();
        if (!active) _stats.Text = "";
    }

    void ShowStats(LiveStreamer.Stats s)
    {
        var t = TimeSpan.FromSeconds(s.Seconds);
        string time = t.TotalHours >= 1 ? t.ToString(@"h\:mm\:ss") : t.ToString(@"mm\:ss");
        string text = Loc.TF("Đã phát {0} ·", time) + (s.Kbps > 0 ? Loc.TF(" {0:F0} kbps ·", s.Kbps) : "") + Loc.TF(" {0:F0} khung/giây · tốc độ {1:F2}x", s.Fps, s.Speed) + (s.Dropped > 0 ? Loc.TF(" · rơi {0} khung", s.Dropped) : "");
        if (SelfLive.Reconnects > 0) text += Loc.TF(" · đã tự nối lại {0} lần", SelfLive.Reconnects);
        if (s.Seconds > 10 && s.Speed > 0 && s.Speed < 0.9)
            text += SelfLive.Lowered || LiveStream.NormalizeQuality(LiveSetup.Load().Quality) == 720
                ? Loc.T("\nMáy chưa theo kịp thời gian thực ở 720p: hình phát có thể giật. Đóng bớt phần mềm khác, hoặc dùng card có bộ mã hoá (NVIDIA, Intel, AMD).")
                : Loc.T("\nMáy chưa theo kịp thời gian thực: nếu kéo dài, app sẽ tự hạ xuống 720p.");
        _stats.Text = text;
        ShowRecordState();
    }
}
