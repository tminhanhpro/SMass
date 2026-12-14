using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Markup.Xaml;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using TrinhChieu.Services;

namespace TrinhChieu.Views;

public partial class SettingsView : UserControl
{
    static readonly string[] TabNames = { "Giao diện", "Màn xuất", "Livestream", "Thư viện chung", "Giới thiệu" };
    static readonly int[] TabPage = { 0, 1, 1, 2, 3 };   // Màn xuất và Livestream dùng chung một trang (ảnh 05)
    int _tab;

    public SettingsView()
    {
        InitializeComponent();
        var v = typeof(App).Assembly.GetName().Version;
        VersionText.Text = $"SMass · Trình chiếu nhà thờ · phiên bản {v?.Major}.{v?.Minor}.{v?.Build}";
        PptText.Text = PowerPointService.Instance.Check().Summary;
        DbText.Text = LibraryDb.Describe();
        UpdAuto.IsChecked = SettingsStore.Load().AutoCheckUpdate;   // 10.2
        DonateNote.Text = SettingsStore.Load().DonateNote;          // 10.3
        VideoNextChk.IsChecked = SettingsStore.Load().VideoPlayOnNext;   // 12.7d
        RefreshDonate();
        ObsUrl.Text = ObsClient.Load().Url;
        RefreshFontState();
        Refresh();
    }

    UpdateCheck.Release? _updRelease;

    /// <summary>10.2: hỏi GitHub bản mới nhất. Chạy được bất cứ lúc nào (người dùng tự bấm), nhưng nếu đang chiếu thì nhắc để sau lễ hãy cài.</summary>
    async void OnCheckUpdate(object? s, RoutedEventArgs e)
    {
        UpdBtn.IsEnabled = false; UpdOpenBtn.IsVisible = false; UpdSkipBtn.IsVisible = false;
        UpdText.Text = "Đang hỏi GitHub...";
        try
        {
            var r = await UpdateCheck.CheckAsync();
            if (r.Kind != UpdateCheck.Kind.Error) { var st = SettingsStore.Load(); st.LastUpdateCheck = DateTime.UtcNow.ToString("o"); SettingsStore.Save(st); }
            _updRelease = r.Release;
            string msg = r.Message;
            if (r.Kind == UpdateCheck.Kind.Newer && r.Release != null)
            {
                msg += r.Release.SetupUrl.Length > 0 ? " Trang tải có bộ cài SMass-Setup.exe (khuyên dùng)." : " Trang tải có file SMass.exe.";
                msg += " App không tự cài: tải về và cài khi rảnh, không cài trong giờ lễ. Cài lên bản cũ không làm mất thư viện và lễ đã soạn.";
                if (ServiceState.Active) msg += " ĐANG CHIẾU hoặc LIVESTREAM: để xong lễ hãy cài.";
                UpdOpenBtn.IsVisible = true; UpdSkipBtn.IsVisible = true;
            }
            UpdText.Text = msg;
        }
        catch (Exception ex) { Logger.Error("Kiểm tra bản mới lỗi", ex); UpdText.Text = "Không kiểm tra được: " + ex.Message; }
        finally { UpdBtn.IsEnabled = true; }
    }

    // ---- 10.3: mã QR đóng góp (chỉ ở màn này) ----

    void RefreshDonate()
    {
        var old = DonateImg.Source as IDisposable;
        var bmp = DonateQr.Load();
        DonateImg.Source = bmp;
        old?.Dispose();
        DonateImg.IsVisible = bmp != null;
        DonateEmpty.IsVisible = bmp == null;
        DonateClearBtn.IsEnabled = DonateQr.HasCustom;
    }

    async void OnDonatePick(object? s, RoutedEventArgs e)
    {
        try
        {
            if (MainWindow.Current is { } w && !await PinDialog.AllowAsync(w, "đổi mã QR đóng góp")) return;
            if (TopLevel.GetTopLevel(this) is not { } top) return;
            var picked = await top.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = "Chọn ảnh mã QR đóng góp (ảnh chụp mã từ ứng dụng ngân hàng, nên cắt vuông sát mã)",
                FileTypeFilter = new[] { new FilePickerFileType("Hình ảnh") { Patterns = new[] { "*.png", "*.jpg", "*.jpeg", "*.bmp" } } }
            });
            if (picked.Count == 0) return;
            string hint = DonateQr.Set(picked[0].Path.LocalPath);
            RefreshDonate();
            MainWindow.Current?.Toast("Đã đổi mã QR đóng góp. Hãy quét thử bằng điện thoại cho chắc." + (hint.Length > 0 ? " " + hint : ""), hint.Length > 0 ? 12 : 8);
        }
        catch (Exception ex) { Logger.Error("Chọn ảnh QR đóng góp lỗi", ex); MainWindow.Current?.Toast("Không dùng được ảnh này: " + ex.Message, 10); }
    }

    async void OnDonateClear(object? s, RoutedEventArgs e)
    {
        try
        {
            if (MainWindow.Current is { } w && !await PinDialog.AllowAsync(w, "bỏ mã QR đóng góp")) return;
            DonateQr.Remove();
            RefreshDonate();
            MainWindow.Current?.Toast("Đã bỏ ảnh QR đóng góp.");
        }
        catch (Exception ex) { Logger.Error("Bỏ ảnh QR đóng góp lỗi", ex); MainWindow.Current?.Toast("Không bỏ được ảnh QR: " + ex.Message, 10); }
    }

    void OnDonateNoteLost(object? s, RoutedEventArgs e)
    {
        try
        {
            string t = (DonateNote.Text ?? "").Trim();
            var st = SettingsStore.Load();
            if (st.DonateNote == t) return;
            st.DonateNote = t;
            SettingsStore.Save(st);
        }
        catch (Exception ex) { Logger.Error("Lưu dòng chữ QR đóng góp lỗi", ex); }
    }

    void OnVideoNextChanged(object? s, RoutedEventArgs e)
    {
        try { var st = SettingsStore.Load(); st.VideoPlayOnNext = VideoNextChk.IsChecked == true; SettingsStore.Save(st); }
        catch (Exception ex) { Logger.Error("Lưu cài đặt video lỗi", ex); }
    }

    void OnOpenProject(object? s, RoutedEventArgs e)
    {
        string url = $"https://github.com/{UpdateCheck.Repo}";
        if (!UpdateCheck.OpenPage(url)) MainWindow.Current?.Toast("Không mở được trình duyệt. Trang dự án: " + url, 14);
    }

    void OnOpenUpdate(object? s, RoutedEventArgs e)
    {
        if (_updRelease == null) return;
        if (!UpdateCheck.OpenPage(_updRelease.PageUrl))
            MainWindow.Current?.Toast("Không mở được trình duyệt. Trang tải: " + _updRelease.PageUrl, 14);
    }

    void OnSkipUpdate(object? s, RoutedEventArgs e)
    {
        if (_updRelease == null) return;
        var st = SettingsStore.Load(); st.SkippedVersion = _updRelease.Tag; SettingsStore.Save(st);
        UpdSkipBtn.IsVisible = false;
        MainWindow.Current?.Toast($"Sẽ không nhắc bản {_updRelease.Tag} nữa. Bản mới hơn vẫn được nhắc.", 8);
    }

    void OnUpdAutoChanged(object? s, RoutedEventArgs e)
    {
        var st = SettingsStore.Load(); st.AutoCheckUpdate = UpdAuto.IsChecked == true; SettingsStore.Save(st);
        MainWindow.Current?.Toast(st.AutoCheckUpdate ? "Sẽ tự kiểm tra bản mới khi mở app (mỗi ngày một lần)" : "Đã tắt tự kiểm tra bản mới", 4);
    }

    /// <summary>10.4b: mở hướng dẫn một trang cho người chiếu bằng trình duyệt.</summary>
    void OnOnePageGuide(object? s, RoutedEventArgs e)
    {
        var (_, msg) = OnePageGuide.Open();
        MainWindow.Current?.Toast(msg, 10);
    }

    /// <summary>10.6: gom nhật ký và thông tin máy thành một file zip để gửi người hỗ trợ (không kèm mật khẩu, khoá luồng, PIN).</summary>
    async void OnBugReport(object? s, RoutedEventArgs e)
    {
        BugBtn.IsEnabled = false;
        try
        {
            if (TopLevel.GetTopLevel(this) is not { } top) return;
            var file = await top.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                Title = "Lưu file báo lỗi",
                SuggestedFileName = BugReport.SuggestedName(),
                DefaultExtension = "zip",
                FileTypeChoices = new[] { new FilePickerFileType("File zip") { Patterns = new[] { "*.zip" } } },
            });
            if (file == null) return;
            var (zip, logs) = await Task.Run(BugReport.Build);
            await using (var st = await file.OpenWriteAsync()) await st.WriteAsync(zip);
            MainWindow.Current?.Toast($"Đã lưu file báo lỗi ({logs} ngày nhật ký). Gửi file này cho người hỗ trợ; trong file không có mật khẩu hay khoá luồng", 12);
        }
        catch (Exception ex) { Logger.Error("Tạo file báo lỗi lỗi", ex); MainWindow.Current?.Toast("Không tạo được file báo lỗi: " + ex.Message); }
        finally { BugBtn.IsEnabled = true; }
    }

    /// <summary>13.5b: hiện đã cài hay chưa, bật/tắt hai nút cho đúng.</summary>
    void RefreshFontState()
    {
        bool can = FontInstaller.Supported;
        bool on = can && FontInstaller.IsInstalled();
        FontInstallState.Text = !can ? "Máy này không cài được font riêng cho người dùng (cần Windows 10 bản 1809 trở lên)."
            : on ? "✔  Đã cài bộ font Be Vietnam Pro." : "Chưa cài. Bài PowerPoint dùng font Be Vietnam Pro sẽ bị PowerPoint đổi sang font khác.";
        FontInstallBtn.IsEnabled = can && !on;
        FontRemoveBtn.IsEnabled = can && on;
    }

    async void OnFontInstall(object? s, RoutedEventArgs e)
    {
        FontInstallBtn.IsEnabled = false;
        var (ok, msg) = await Task.Run(FontInstaller.Install);
        MainWindow.Current?.Toast(msg);
        RefreshFontState();
    }

    async void OnFontRemove(object? s, RoutedEventArgs e)
    {
        FontRemoveBtn.IsEnabled = false;
        var (ok, msg) = await Task.Run(FontInstaller.Uninstall);
        MainWindow.Current?.Toast(msg);
        RefreshFontState();
    }

    /// <summary>3.1: chạy thử cơ sở dữ liệu trên file tạm (không đụng thư viện thật) và hiện từng dòng Đạt/LỖI.</summary>
    async void OnDbTest(object? s, RoutedEventArgs e)
    {
        DbTestBtn.IsEnabled = false;
        DbTestResult.IsVisible = true;
        DbTestResult.Text = "Đang kiểm tra...";
        try { DbTestResult.Text = await Task.Run(LibraryDb.SelfTest); }
        finally { DbTestBtn.IsEnabled = true; }
    }

    /// <summary>5.3: chọn hình chờ giáo xứ.</summary>
    async void OnPickParish(object? s, RoutedEventArgs e)
    {
        try
        {
            if (TopLevel.GetTopLevel(this) is not { } top) return;
            var picked = await top.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = "Chọn hình chờ giáo xứ (nên 16:9)",
                FileTypeFilter = new[] { new FilePickerFileType("Hình ảnh") { Patterns = new[] { "*.png", "*.jpg", "*.jpeg", "*.bmp" } } }
            });
            if (picked.Count == 0) return;
            ParishImage.Set(picked[0].Path.LocalPath);
            MainWindow.Current?.Toast("Đã đổi hình giáo xứ. Lần hiện kế tiếp sẽ dùng hình mới");
        }
        catch (Exception ex) { Logger.Error("Chọn hình giáo xứ lỗi", ex); MainWindow.Current?.Toast("Không dùng được hình này: " + ex.Message); }
    }

    async void OnObsSave(object? s, RoutedEventArgs e)
    {
        ObsStatus.Text = "Đang thử...";
        try
        {
            ObsClient.Save(ObsUrl.Text ?? "", ObsPass.Text ?? "");
            var v = await ObsClient.Request("GetVersion");
            ObsStatus.Text = "Đã kết nối OBS " + v.GetProperty("obsVersion").GetString();
        }
        catch (Exception ex) { Logger.Error("Kết nối OBS lỗi", ex); ObsStatus.Text = "Không kết nối được: mở OBS, vào Tools > WebSocket Server Settings, bật server. " + ex.Message; }
    }

    private void InitializeComponent() => AvaloniaXamlLoader.Load(this);

    public void Refresh()
    {
        Chips(Tabs, TabNames, TabNames[_tab], v => { _tab = Array.IndexOf(TabNames, v); ShowPage(); Refresh(); });
        var modes = new[] { ("Toi", "Tối"), ("Sang", "Sáng"), ("Windows", "Theo Windows") };
        Chips(ModeChips, modes.Select(m => m.Item2).ToArray(),
            modes.First(m => m.Item1 == ThemeService.Settings.Mode).Item2,
            v => ThemeService.SetMode(modes.First(m => m.Item2 == v).Item1));
        var sizes = new[] { ("Vua", "Vừa"), ("Lon", "Lớn"), ("RatLon", "Rất lớn") };
        Chips(FontChips, sizes.Select(m => m.Item2).ToArray(),
            sizes.First(m => m.Item1 == ThemeService.Settings.FontSize).Item2,
            v => ThemeService.SetFontSize(sizes.First(m => m.Item2 == v).Item1));
        BuildThemeTiles();
        Chips(RefrainKeyChips, RefrainKeys.Choices.Select(k => k.ToString()).ToArray(), RefrainKeys.Refrain.ToString(),
            v => { if (Enum.TryParse<Key>(v, out var k) && !RefrainKeys.SetRefrain(k)) MainWindow.Current?.Toast("Phím này đã có tác dụng khác"); });
        ShowPage();
    }

    void ShowPage()
    {
        int p = TabPage[_tab];
        P0.IsVisible = p == 0; P1.IsVisible = p == 1; P2.IsVisible = p == 2; P3.IsVisible = p == 3;
    }

    void Chips(WrapPanel panel, string[] items, string current, Action<string> onPick)
    {
        panel.Children.Clear();
        foreach (var it in items)
        {
            var b = new Button { Content = it };
            b.Classes.Add("chip");
            b.Classes.Set("active", it == current);
            b.Click += (_, _) => { onPick(it); Refresh(); };
            panel.Children.Add(b);
        }
    }

    void BuildThemeTiles()
    {
        ThemeGrid.Children.Clear();
        ThemeGrid.Children.Add(Tile("Auto", Color.Parse("#4A5568"), "Tự đổi theo lịch phụng vụ", $"Hiện tại: {ThemeService.Current.Name}"));
        foreach (var t in ThemeService.All)
            ThemeGrid.Children.Add(Tile(t.Key, t.Tile, $"{t.Name} · {t.Seasons}", null));
    }

    Border Tile(string key, Color color, string label, string? sub)
    {
        bool selected = ThemeService.Settings.Theme == key;
        var text = new StackPanel { VerticalAlignment = VerticalAlignment.Bottom, Spacing = 2 };
        text.Children.Add(new TextBlock { Text = label, Foreground = Brushes.White, FontWeight = FontWeight.SemiBold, TextWrapping = TextWrapping.Wrap });
        if (sub != null) text.Children.Add(new TextBlock { Text = sub, Foreground = Brushes.White, Opacity = 0.8 });
        var tile = new Border
        {
            Height = 130,
            Margin = new Thickness(0, 0, 10, 10),
            Padding = new Thickness(14),
            CornerRadius = new CornerRadius(10),
            Background = new SolidColorBrush(color),
            BorderBrush = selected ? new SolidColorBrush(Color.Parse("#FFC845")) : new SolidColorBrush(Color.FromArgb(90, 255, 255, 255)),
            BorderThickness = new Thickness(selected ? 4 : 1),
            Cursor = new Cursor(StandardCursorType.Hand),
            Child = text,
        };
        tile.PointerPressed += (_, _) => { ThemeService.SetTheme(key); Refresh(); };
        return tile;
    }

    async void OnPin(object? s, RoutedEventArgs e)
    {
        if (MainWindow.Current is not { } w) return;
        try { await PinDialog.ManageAsync(w); }
        catch (Exception ex) { Logger.Error("Hộp đặt PIN lỗi", ex); }
    }

    void OnBack(object? s, RoutedEventArgs e) => MainWindow.Current?.Navigate("show");

    void OnStub(object? s, RoutedEventArgs e)
    {
        if (s is Button b) MainWindow.Current?.Toast($"{b.Content}: sẽ làm ở {b.Tag}");
    }

    void OnOnOff(object? s, RoutedEventArgs e)
    {
        if (s is ToggleButton tb) tb.Content = tb.IsChecked == true ? "Bật" : "Tắt";
    }

    void OnRadio(object? s, RoutedEventArgs e)
    {
        if (s is not ToggleButton tb || tb.Parent is not Panel p) return;
        tb.IsChecked = true;
        foreach (var o in p.Children.OfType<ToggleButton>()) if (o != tb) o.IsChecked = false;
    }
}
