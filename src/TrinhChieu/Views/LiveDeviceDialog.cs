using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using TrinhChieu.Services;

namespace TrinhChieu.Views;

/// <summary>9.1b: chọn máy quay (thiết bị thu HDMI, điện thoại, webcam) và micro cho chế độ tự phát. Chụp thử và đo thử micro ngay trong hộp.
/// Chưa phát gì (phát ở 9.3). Chọn xong bấm Lưu: ghi vào live.json.</summary>
public sealed class LiveDeviceDialog : Window
{
    sealed record Item(string Text, FfmpegInfo.Device? Dev)
    {
        public override string ToString() => Text;
    }

    readonly StackPanel _panel = new() { Margin = new Thickness(20), Spacing = 10 };
    readonly TextBlock _ffmpeg = new() { TextWrapping = TextWrapping.Wrap };
    readonly ComboBox _video = new() { HorizontalAlignment = HorizontalAlignment.Stretch };
    readonly ComboBox _audio = new() { HorizontalAlignment = HorizontalAlignment.Stretch };
    readonly TextBox _url = new() { Watermark = Loc.T("rtsp://192.168.1.20:8554/live hoặc http://192.168.1.20:8080/video"), HorizontalAlignment = HorizontalAlignment.Stretch };
    readonly CheckBox _netAudio = new() { Content = Loc.T("Lấy cả tiếng từ điện thoại (khi không chọn micro ở trên)") };
    readonly TextBlock _hint = new() { TextWrapping = TextWrapping.Wrap, Opacity = 0.8 };
    readonly TextBlock _result = new() { TextWrapping = TextWrapping.Wrap };
    readonly Image _shot = new() { MaxWidth = 400, MaxHeight = 225, IsVisible = false, HorizontalAlignment = HorizontalAlignment.Left };
    readonly Button _scan = new() { Content = Loc.T("Quét lại") };
    readonly Button _snap = new() { Content = Loc.T("Chụp thử máy quay") };
    readonly Button _mic = new() { Content = Loc.T("Thử micro (3 giây, hãy nói)") };
    readonly Button _save = new() { Content = Loc.T("Lưu lựa chọn") };
    // 9.2: bố cục hình khi phát
    readonly RadioButton _lCamera = new() { GroupName = "live-layout", Content = Loc.T("Toàn máy quay") };
    readonly RadioButton _lSlide = new() { GroupName = "live-layout", Content = Loc.T("Toàn slide") };
    readonly RadioButton _lBottom = new() { GroupName = "live-layout", Content = Loc.T("Slide ở đáy") };
    readonly ComboBox _pct = new() { ItemsSource = new[] { "25%", "30%", "35%", "40%", "45%", "50%" }, SelectedIndex = 3, Width = 100 };
    readonly StackPanel _pctRow = new() { Orientation = Orientation.Horizontal, Spacing = 8 };
    readonly TextBlock _layoutNote = new() { TextWrapping = TextWrapping.Wrap, Opacity = 0.8 };
    readonly Image _layoutShot = new() { MaxWidth = 400, MaxHeight = 225, IsVisible = false, HorizontalAlignment = HorizontalAlignment.Left };
    readonly Button _layoutBtn = new() { Content = Loc.T("Xem thử bố cục") };
    bool _loading;
    int _previewSeq;
    string? _exe;
    bool _busy;

    public LiveDeviceDialog()
    {
        Title = Loc.T("Máy quay và micro (tự phát)");
        Width = 520;
        MaxHeight = 700;
        SizeToContent = SizeToContent.Height;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Content = new ScrollViewer { Content = _panel, VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto };

        _panel.Children.Add(new TextBlock { Text = Loc.T("Phát trực tiếp bằng app (không cần OBS)"), FontWeight = FontWeight.SemiBold, FontSize = 16 });
        _panel.Children.Add(_ffmpeg);
        _panel.Children.Add(new TextBlock { Text = Loc.T("Máy quay (thiết bị thu HDMI, điện thoại, webcam)"), FontWeight = FontWeight.SemiBold });
        _panel.Children.Add(_video);
        _panel.Children.Add(new TextBlock { Text = Loc.T("Hoặc: điện thoại làm máy quay qua Wi-Fi (địa chỉ mạng)"), FontWeight = FontWeight.SemiBold });
        _panel.Children.Add(new TextBlock
        {
            Text = Loc.T("Trên điện thoại mở app phát camera qua mạng (ví dụ IP Webcam, Larix Broadcaster hoặc RTSP Camera Server), chép địa chỉ app hiện ra vào ô dưới. Điện thoại và máy tính phải cùng Wi-Fi. Có địa chỉ ở đây thì dùng nó thay cho máy quay ở ô trên. Mật khẩu trong địa chỉ được mã hoá khi lưu. Không có Wi-Fi tốt thì dùng thiết bị thu HDMI hoặc DroidCam, Iriun, Camo (chúng hiện ở danh sách trên như một webcam)."),
            TextWrapping = TextWrapping.Wrap, Opacity = 0.8
        });
        _panel.Children.Add(_url);
        _panel.Children.Add(_netAudio);
        _panel.Children.Add(new TextBlock { Text = Loc.T("Micro hoặc tiếng từ mixer"), FontWeight = FontWeight.SemiBold });
        _panel.Children.Add(_audio);
        _panel.Children.Add(_hint);
        _panel.Children.Add(new TextBlock { Text = Loc.T("Bố cục hình khi phát"), FontWeight = FontWeight.SemiBold });
        var layoutRow = new WrapPanel { Orientation = Orientation.Horizontal };
        foreach (var r in new[] { _lBottom, _lSlide, _lCamera }) { r.Margin = new Thickness(0, 0, 12, 0); layoutRow.Children.Add(r); }
        _panel.Children.Add(layoutRow);
        _pctRow.Children.Add(new TextBlock { Text = Loc.T("Chiều cao dải slide ở đáy:"), VerticalAlignment = VerticalAlignment.Center });
        _pctRow.Children.Add(_pct);
        _panel.Children.Add(_pctRow);
        _panel.Children.Add(_layoutNote);
        _panel.Children.Add(_layoutBtn);
        _panel.Children.Add(_layoutShot);
        var row = new WrapPanel { Orientation = Orientation.Horizontal };
        foreach (var b in new[] { _scan, _snap, _mic }) { b.Margin = new Thickness(0, 0, 8, 8); row.Children.Add(b); }
        _panel.Children.Add(row);
        _panel.Children.Add(_shot);
        _panel.Children.Add(_result);
        var bottom = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        var close = new Button { Content = Loc.T("Đóng") };
        close.Click += (_, _) => Close();
        _save.Click += (_, _) => Save();
        bottom.Children.Add(_save);
        bottom.Children.Add(close);
        _panel.Children.Add(bottom);

        _scan.Click += async (_, _) => await ScanAsync();
        _snap.Click += async (_, _) => await SnapAsync();
        _mic.Click += async (_, _) => await MicAsync();
        _video.SelectionChanged += (_, _) => ShowHint();
        _audio.SelectionChanged += (_, _) => ShowHint();
        _url.TextChanged += (_, _) => UpdateLayoutNote();
        foreach (var r in new[] { _lCamera, _lSlide, _lBottom }) r.IsCheckedChanged += async (_, _) => { if (!_loading && r.IsChecked == true) await LayoutChangedAsync(); };
        _pct.SelectionChanged += async (_, _) => { if (!_loading) await LayoutChangedAsync(); };
        _layoutBtn.Click += async (_, _) => await PreviewAsync();
        Opened += async (_, _) => await ScanAsync();
    }

    void SetBusy(bool on)
    {
        _busy = on;
        foreach (var b in new[] { _scan, _snap, _mic, _save }) b.IsEnabled = !on;
    }

    async Task ScanAsync()
    {
        if (_busy) return;
        SetBusy(true);
        _result.Text = "";
        _ffmpeg.Text = Loc.T("Đang dò FFmpeg và danh sách thiết bị… (vài giây)");
        var keep = LiveSetup.Load();
        _url.Text = keep.NetUrl;
        _netAudio.IsChecked = keep.NetAudio;
        SetLayoutControls(keep);
        try
        {
            var (probe, devices) = await Task.Run(() =>
            {
                var p = FfmpegInfo.Check();
                var d = p.Path == null || p.Version.Length == 0 ? new List<FfmpegInfo.Device>() : FfmpegInfo.Devices(p.Path);
                return (p, d);
            });
            _exe = probe.Path != null && probe.Version.Length > 0 ? probe.Path : null;
            if (_exe == null) _ffmpeg.Text = probe.Note;
            else
            {
                string hw = probe.Encoder == FfmpegInfo.Software ? Loc.T("mã hoá bằng CPU (máy không có card hỗ trợ mã hoá, sẽ tốn CPU hơn)") : Loc.T("mã hoá bằng card (") + probe.Encoder + ")";
                _ffmpeg.Text = $"FFmpeg {probe.Version}: {hw}." + (probe.Note.Length > 0 ? " " + probe.Note : "");
            }
            Fill(_video, devices, "video", keep.VideoName, keep.VideoAlt, Loc.T("Không dùng máy quay (chỉ phát slide)"));
            Fill(_audio, devices, "audio", keep.AudioName, keep.AudioAlt, Loc.T("Không dùng micro"));
            if (_exe != null && devices.Count == 0 && OperatingSystem.IsWindows())
                _result.Text = Loc.T("FFmpeg không thấy thiết bị nào. Cắm máy quay hoặc thiết bị thu HDMI, đợi Windows nhận xong rồi bấm \"Quét lại\".");
            _snap.IsEnabled = _exe != null;
            _mic.IsEnabled = _exe != null;
        }
        catch (Exception ex)
        {
            Logger.Error("Dò thiết bị phát lỗi", ex);
            _ffmpeg.Text = Loc.T("Không dò được: ") + ex.Message;
        }
        finally
        {
            bool ok = _exe != null;
            SetBusy(false);
            _snap.IsEnabled = ok; _mic.IsEnabled = ok;
            ShowHint();
        }
    }

    void Fill(ComboBox box, List<FfmpegInfo.Device> all, string kind, string name, string alt, string none)
    {
        var items = new List<Item> { new(none, null) };
        foreach (var d in all.Where(d => d.Kind == kind))
        {
            string lab = LiveSetup.Label(LiveSetup.Classify(d));
            items.Add(new Item(lab.Length > 0 ? $"{d.Name}  ·  {lab}" : d.Name, d));
        }
        var saved = LiveSetup.Find(all, kind, name, alt);
        bool missing = saved == null && (name.Length > 0 || alt.Length > 0);
        if (missing)   // đã chọn từ lần trước nhưng giờ không thấy: giữ lại để người dùng biết, không âm thầm bỏ
            items.Add(new Item($"{(name.Length > 0 ? name : alt)}  ·  " + Loc.T("KHÔNG THẤY (đã rút?)"), new FfmpegInfo.Device(name, kind, alt)));
        box.ItemsSource = items;
        box.SelectedItem = saved == null ? (missing ? items[^1] : items[0]) : items.First(i => i.Dev != null && i.Dev.AltName == saved.AltName && i.Dev.Name == saved.Name);
    }

    static FfmpegInfo.Device? Picked(ComboBox box) => (box.SelectedItem as Item)?.Dev;

    void ShowHint()
    {
        var v = Picked(_video);
        var a = Picked(_audio);
        var lines = new List<string>();
        if (v != null)
        {
            switch (LiveSetup.Classify(v))
            {
                case LiveSetup.DeviceKind.HdmiCapture:
                    lines.Add(Loc.T("Thiết bị thu HDMI: nên chọn thêm tiếng của chính thiết bị này (thường tên có chữ HDMI) hoặc micro từ mixer.")); break;
                case LiveSetup.DeviceKind.PhoneCamera:
                    lines.Add(Loc.T("Điện thoại làm máy quay: cần cài app của điện thoại (DroidCam, Iriun, Camo...) và phần mềm tương ứng trên máy tính; app đó phải đang mở thì mới thấy ở đây.")); break;
                case LiveSetup.DeviceKind.VirtualCamera:
                    lines.Add(Loc.T("Camera ảo thường là của OBS hoặc phần mềm khác. Nếu chọn camera ảo của OBS thì OBS phải đang chạy.")); break;
            }
        }
        if (a != null && LiveSetup.Classify(a) == LiveSetup.DeviceKind.HdmiAudio)
            lines.Add(Loc.T("Tiếng từ HDMI: đây là tiếng mà máy quay hoặc mixer đưa vào thiết bị thu."));
        if (v == null && a == null && string.IsNullOrWhiteSpace(_url.Text)) lines.Add(Loc.T("Không chọn gì thì chỉ phát được slide, không có hình người và không có tiếng."));
        _hint.Text = string.Join(" ", lines);
        UpdateLayoutNote();
    }

    // ---- 9.2: bố cục hình ----

    LiveLayout.Mode WantedMode() => _lCamera.IsChecked == true ? LiveLayout.Mode.Camera : _lSlide.IsChecked == true ? LiveLayout.Mode.Slide : LiveLayout.Mode.Bottom;

    int WantedPercent() => _pct.SelectedItem is string t && int.TryParse(t.TrimEnd('%'), out int v) ? LiveLayout.ClampPercent(v) : LiveLayout.DefaultPercent;

    void SetLayoutControls(LiveSetup.Config c)
    {
        _loading = true;
        try
        {
            var m = LiveLayout.Parse(c.Layout);
            _lCamera.IsChecked = m == LiveLayout.Mode.Camera;
            _lSlide.IsChecked = m == LiveLayout.Mode.Slide;
            _lBottom.IsChecked = m == LiveLayout.Mode.Bottom;
            int pct = LiveLayout.ClampPercent(c.BottomPercent);
            int idx = Array.IndexOf(new[] { 25, 30, 35, 40, 45, 50 }, pct / 5 * 5);
            _pct.SelectedIndex = idx < 0 ? 3 : idx;
        }
        finally { _loading = false; }
        UpdateLayoutNote();
    }

    /// <summary>Lời mô tả bố cục đang chọn; nhắc khi chưa chọn máy quay (khi đó chỉ phát được toàn slide).</summary>
    void UpdateLayoutNote()
    {
        _pctRow.IsVisible = WantedMode() == LiveLayout.Mode.Bottom;
        var cfg = Current();
        var wanted = WantedMode();
        var eff = LiveLayout.ModeOf(cfg);
        string t = LiveLayout.Describe(wanted);
        if (eff != wanted) t += Loc.T(" Chưa chọn máy quay (hoặc địa chỉ điện thoại) nên khi phát sẽ chỉ có toàn slide.");
        t += Loc.T(" Đổi bố cục ngay lúc đang phát ở hộp \"Phát bằng app\" (bảng Phát trực tiếp).");
        _layoutNote.Text = t;
    }

    async Task LayoutChangedAsync()
    {
        UpdateLayoutNote();
        if (_exe != null) await PreviewAsync();
    }

    /// <summary>Dựng ảnh xem thử bằng FFmpeg: ảnh chụp thử máy quay gần nhất (hoặc hình thử nếu chưa chụp) cộng một slide mẫu.</summary>
    async Task PreviewAsync()
    {
        if (_exe == null) { _layoutNote.Text = Loc.T("Chưa có FFmpeg nên chưa xem thử được. ") + LiveLayout.Describe(WantedMode()); return; }
        int seq = ++_previewSeq;
        var cfg = Current();
        var mode = LiveLayout.ModeOf(cfg);   // bố cục thực sự sẽ dùng (không máy quay thì toàn slide)
        string exe = _exe;
        string cam = Path.Combine(Path.GetTempPath(), "smass-chup-thu.jpg");
        string outFile = Path.Combine(Path.GetTempPath(), "smass-xem-thu-bo-cuc.jpg");
        try
        {
            string err = await Task.Run(() => LiveLayout.RenderPreview(exe, mode, cfg.BottomPercent, cam, outFile));
            if (seq != _previewSeq) return;   // đã đổi lựa chọn trong lúc dựng: bỏ kết quả cũ
            if (err.Length > 0) { _layoutShot.IsVisible = false; _layoutNote.Text = err; return; }
            using var fs = File.OpenRead(outFile);
            _layoutShot.Source = new Bitmap(fs);
            _layoutShot.IsVisible = true;
        }
        catch (Exception ex) { Logger.Error("Xem thử bố cục lỗi", ex); _layoutNote.Text = Loc.T("Không xem thử được: ") + ex.Message; }
    }

    LiveSetup.Config Current()
    {
        var v = Picked(_video); var a = Picked(_audio);
        // Bắt đầu từ cấu hình đã lưu để KHÔNG làm mất những trường hộp này không sửa (9.3: địa chỉ máy chủ, khoá luồng, chất lượng...).
        var c = LiveSetup.Load();
        c.VideoName = v?.Name ?? ""; c.VideoAlt = v?.AltName ?? ""; c.AudioName = a?.Name ?? ""; c.AudioAlt = a?.AltName ?? "";
        c.NetAudio = _netAudio.IsChecked == true; c.Layout = LiveLayout.Key(WantedMode()); c.BottomPercent = WantedPercent();
        c.NetUrl = _url.Text ?? "";
        return c;
    }

    async Task SnapAsync()
    {
        if (_busy || _exe == null) return;
        var cfg = Current();
        if (!LiveSetup.HasVideo(cfg)) { _result.Text = Loc.T("Chọn máy quay (hoặc nhập địa chỉ điện thoại) trước rồi mới chụp thử."); return; }
        SetBusy(true);
        _result.Text = cfg.NetUrl.Length > 0 ? Loc.T("Đang nối tới điện thoại… (tối đa vài giây)") : Loc.T("Đang chụp thử…");
        try
        {
            string file = Path.Combine(Path.GetTempPath(), "smass-chup-thu.jpg");
            string exe = _exe;
            string err = await Task.Run(() => LiveSetup.Snapshot(exe, cfg, file));
            if (err.Length > 0) { _shot.IsVisible = false; _result.Text = err; return; }
            using var fs = File.OpenRead(file);
            _shot.Source = new Bitmap(fs);   // Bitmap đọc hết dữ liệu ngay nên đóng file được
            _shot.IsVisible = true;
            _result.Text = Loc.T("Chụp được. Hình trên là hình sẽ lên livestream.");
            _ = PreviewAsync();   // 9.2: ảnh xem thử bố cục dùng ảnh chụp thật
        }
        catch (Exception ex) { Logger.Error("Chụp thử máy quay lỗi", ex); _result.Text = Loc.T("Không chụp được: ") + ex.Message; }
        finally { SetBusy(false); ShowHint(); _snap.IsEnabled = _exe != null; _mic.IsEnabled = _exe != null; }
    }

    async Task MicAsync()
    {
        if (_busy || _exe == null) return;
        if (Picked(_audio) == null) { _result.Text = Loc.T("Chọn micro trước rồi mới thử."); return; }
        SetBusy(true);
        _result.Text = Loc.T("Đang nghe 3 giây… hãy nói hoặc hát vài câu.");
        try
        {
            var cfg = Current();
            string exe = _exe;
            var (text, _) = await Task.Run(() => LiveSetup.TestMic(exe, cfg, 3));
            _result.Text = text;
        }
        catch (Exception ex) { Logger.Error("Thử micro lỗi", ex); _result.Text = Loc.T("Không thử được: ") + ex.Message; }
        finally { SetBusy(false); ShowHint(); _snap.IsEnabled = _exe != null; _mic.IsEnabled = _exe != null; }
    }

    void Save()
    {
        try
        {
            var c = Current();
            string bad = LiveSetup.ValidateNetUrl(c.NetUrl);
            if (bad.Length > 0) { _result.Text = bad; return; }
            LiveSetup.Save(c);
            string v = LiveSetup.HasVideo(c) ? LiveSetup.VideoLabel(c) : Loc.T("không dùng máy quay");
            string a = c.AudioName.Length > 0 ? c.AudioName : Loc.T("không dùng micro");
            _result.Text = Loc.TF("Đã lưu: {0}; {1}; bố cục: {2}.", v, a, LiveLayout.Name(LiveLayout.ModeOf(c)));
        }
        catch (Exception ex) { Logger.Error("Lưu thiết bị phát lỗi", ex); _result.Text = Loc.T("Không lưu được: ") + ex.Message; }
    }
}
