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
    static readonly string[] TabNames = { "Giao diện", "Màn xuất & Livestream", "Thư viện chung", "Giới thiệu" };
    static readonly int[] TabPage = { 0, 1, 2, 3 };
    int _tab;

    public SettingsView()
    {
        InitializeComponent();
        var v = typeof(App).Assembly.GetName().Version;
        _ver = v;
        ShowVersion();
        PptText.Text = PowerPointService.Instance.Check().Summary;
        DbText.Text = LibraryDb.Describe();
        UpdAuto.IsChecked = SettingsStore.Load().AutoCheckUpdate;   // 10.2
        VideoNextChk.IsChecked = SettingsStore.Load().VideoPlayOnNext;   // 12.7d
        ObsUrl.Text = ObsClient.Load().Url;
        RefreshFontState();
        Refresh();
        Loc.Changed += OnLangChanged;
    }

    Version? _ver;

    void ShowVersion() => VersionText.Text = Loc.TF("SMass · Trình chiếu nhà thờ · phiên bản {0}.{1}.{2}", _ver?.Major, _ver?.Minor, _ver?.Build);

    /// <summary>14.4: đổi ngôn ngữ thì vẽ lại các nút, ô màu theme và dòng chữ do code gán.</summary>
    void OnLangChanged()
    {
        try
        {
            ShowVersion();
            RefreshFontState();
            Refresh();
        }
        catch (Exception ex) { Logger.Error("Dịch màn Cài đặt lỗi", ex); }
    }

    UpdateCheck.Release? _updRelease;

    /// <summary>10.2: hỏi GitHub bản mới nhất. Chạy được bất cứ lúc nào (người dùng tự bấm), nhưng nếu đang chiếu thì nhắc để sau lễ hãy cài.</summary>
    async void OnCheckUpdate(object? s, RoutedEventArgs e)
    {
        UpdBtn.IsEnabled = false; UpdOpenBtn.IsVisible = false; UpdSkipBtn.IsVisible = false;
        UpdText.Text = Loc.T("Đang hỏi GitHub...");
        try
        {
            var r = await UpdateCheck.CheckAsync();
            if (r.Kind != UpdateCheck.Kind.Error) { var st = SettingsStore.Load(); st.LastUpdateCheck = DateTime.UtcNow.ToString("o"); SettingsStore.Save(st); }
            _updRelease = r.Release;
            string msg = r.Message;
            if (r.Kind == UpdateCheck.Kind.Newer && r.Release != null)
            {
                msg += Loc.T(r.Release.SetupUrl.Length > 0 ? " Trang tải có bộ cài SMass-Setup.exe (khuyên dùng)." : " Trang tải có file SMass.exe.");
                msg += Loc.T(" App không tự cài: tải về và cài khi rảnh, không cài trong giờ lễ. Cài lên bản cũ không làm mất thư viện và lễ đã soạn.");
                if (ServiceState.Active) msg += Loc.T(" ĐANG CHIẾU hoặc LIVESTREAM: để xong lễ hãy cài.");
                UpdOpenBtn.IsVisible = true; UpdSkipBtn.IsVisible = true;
            }
            UpdText.Text = msg;
        }
        catch (Exception ex) { Logger.Error("Kiểm tra bản mới lỗi", ex); UpdText.Text = Loc.T("Không kiểm tra được: ") + ex.Message; }
        finally { UpdBtn.IsEnabled = true; }
    }

    // mã QR đóng góp: mặc định ẩn, bấm nút mới hiện; rời màn Cài đặt thì ẩn lại
    void OnDonateToggle(object? s, RoutedEventArgs e) => ShowDonate(!DonateImg.IsVisible);

    void ShowDonate(bool show)
    {
        DonateImg.IsVisible = show;
        DonateBtn.Content = Loc.T(show ? "Ẩn mã QR" : "Hiện mã QR");
    }

    protected override void OnDetachedFromVisualTree(Avalonia.VisualTreeAttachmentEventArgs e)
    {
        ShowDonate(false);
        base.OnDetachedFromVisualTree(e);
    }

    void OnVideoNextChanged(object? s, RoutedEventArgs e)
    {
        try { var st = SettingsStore.Load(); st.VideoPlayOnNext = VideoNextChk.IsChecked == true; SettingsStore.Save(st); }
        catch (Exception ex) { Logger.Error("Lưu cài đặt video lỗi", ex); }
    }

    void OnOpenUpdate(object? s, RoutedEventArgs e)
    {
        if (_updRelease == null) return;
        if (!UpdateCheck.OpenPage(_updRelease.PageUrl))
            MainWindow.Current?.Toast(Loc.T("Không mở được trình duyệt. Trang tải: ") + _updRelease.PageUrl, 14);
    }

    void OnSkipUpdate(object? s, RoutedEventArgs e)
    {
        if (_updRelease == null) return;
        var st = SettingsStore.Load(); st.SkippedVersion = _updRelease.Tag; SettingsStore.Save(st);
        UpdSkipBtn.IsVisible = false;
        MainWindow.Current?.Toast(Loc.TF("Sẽ không nhắc bản {0} nữa. Bản mới hơn vẫn được nhắc.", _updRelease.Tag), 8);
    }

    void OnUpdAutoChanged(object? s, RoutedEventArgs e)
    {
        var st = SettingsStore.Load(); st.AutoCheckUpdate = UpdAuto.IsChecked == true; SettingsStore.Save(st);
        MainWindow.Current?.Toast(Loc.T(st.AutoCheckUpdate ? "Sẽ tự kiểm tra bản mới khi mở app (mỗi ngày một lần)" : "Đã tắt tự kiểm tra bản mới"), 4);
    }

    /// <summary>10.4b: mở hướng dẫn một trang cho người chiếu bằng trình duyệt.</summary>
    void OnOnePageGuide(object? s, RoutedEventArgs e)
    {
        var (_, msg) = OnePageGuide.Open();
        MainWindow.Current?.Toast(msg, 10);
    }

    /// <summary>10.6: mở cửa sổ báo lỗi: nêu các trường hợp cần lưu file lỗi, nút lưu file (zip nhật ký + thông tin máy, không có mật khẩu/khoá luồng/PIN) và nút mở nhóm Zalo kèm lời nhắc nhắn rõ lỗi và gửi hình.</summary>
    async void OnBugReport(object? s, RoutedEventArgs e)
    {
        BugBtn.IsEnabled = false;
        try
        {
            if (TopLevel.GetTopLevel(this) is not Window top) return;
            await BugReportDialog.ShowAsync(top);
        }
        catch (Exception ex) { Logger.Error("Mở cửa sổ báo lỗi lỗi", ex); MainWindow.Current?.Toast(Loc.T("Không mở được cửa sổ báo lỗi: ") + ex.Message); }
        finally { BugBtn.IsEnabled = true; }
    }

    /// <summary>13.5b: hiện đã cài hay chưa, bật/tắt hai nút cho đúng.</summary>
    void RefreshFontState()
    {
        bool can = FontInstaller.Supported;
        bool on = can && FontInstaller.IsInstalled();
        FontInstallState.Text = Loc.T(!can ? "Máy này không cài được font riêng cho người dùng (cần Windows 10 bản 1809 trở lên)."
            : on ? "✔  Đã cài bộ font Be Vietnam Pro." : "Chưa cài. Bài PowerPoint dùng font Be Vietnam Pro sẽ bị PowerPoint đổi sang font khác.");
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
        DbTestResult.Text = Loc.T("Đang kiểm tra...");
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
                Title = Loc.T("Chọn hình chờ giáo xứ (nên 16:9)"),
                FileTypeFilter = new[] { new FilePickerFileType(Loc.T("Hình ảnh")) { Patterns = new[] { "*.png", "*.jpg", "*.jpeg", "*.bmp" } } }
            });
            if (picked.Count == 0) return;
            ParishImage.Set(picked[0].Path.LocalPath);
            MainWindow.Current?.Toast(Loc.T("Đã đổi hình giáo xứ. Lần hiện kế tiếp sẽ dùng hình mới"));
        }
        catch (Exception ex) { Logger.Error("Chọn hình giáo xứ lỗi", ex); MainWindow.Current?.Toast(Loc.T("Không dùng được hình này: ") + ex.Message); }
    }

    async void OnObsSave(object? s, RoutedEventArgs e)
    {
        ObsStatus.Text = Loc.T("Đang thử...");
        try
        {
            ObsClient.Save(ObsUrl.Text ?? "", ObsPass.Text ?? "");
            var v = await ObsClient.Request("GetVersion");
            ObsStatus.Text = Loc.T("Đã kết nối OBS ") + v.GetProperty("obsVersion").GetString();
        }
        catch (Exception ex) { Logger.Error("Kết nối OBS lỗi", ex); ObsStatus.Text = Loc.T("Không kết nối được: mở OBS, vào Tools > WebSocket Server Settings, bật server. ") + ex.Message; }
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
            v => { if (Enum.TryParse<Key>(v, out var k) && !RefrainKeys.SetRefrain(k)) MainWindow.Current?.Toast(Loc.T("Phím này đã có tác dụng khác")); });
        ShowPage();
    }

    void ShowPage()
    {
        int p = TabPage[_tab];
        if (p == 1) BuildScreens();
        if (p != 3) ShowDonate(false); P0.IsVisible = p == 0; P1.IsVisible = p == 1; P2.IsVisible = p == 2; P3.IsVisible = p == 3;
    }

    void Chips(WrapPanel panel, string[] items, string current, Action<string> onPick)
    {
        panel.Children.Clear();
        foreach (var it in items)
        {
            var b = new Button { Content = Loc.T(it) };   // it là chữ gốc tiếng Việt (dùng để so sánh), chỉ chữ hiện lên được dịch
            b.Classes.Add("chip");
            b.Classes.Set("active", it == current);
            b.Click += (_, _) => { onPick(it); Refresh(); };
            panel.Children.Add(b);
        }
    }

    void BuildThemeTiles()
    {
        ThemeGrid.Children.Clear();
        ThemeGrid.Children.Add(Tile("Auto", Color.Parse("#4A5568"), Loc.T("Tự đổi theo lịch phụng vụ"), Loc.TF("Hiện tại: {0}", Loc.T(ThemeService.Current.Name))));
        foreach (var t in ThemeService.All)
            ThemeGrid.Children.Add(Tile(t.Key, t.Tile, $"{Loc.T(t.Name)} · {Loc.T(t.Seasons)}", null));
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

    // ---------- Màn xuất: dò màn hình thật, Nhận diện, Bật/Tắt ----------

    Avalonia.Platform.Screen? ControlScreen(Window win) => win.Screens.ScreenFromPoint(win.Position) ?? win.Screens.Primary;

    /// <summary>Liệt kê các màn hình đang cắm vào máy: mỗi màn một dòng gồm số, cỡ, nút Bật/Tắt và nút Nhận diện.</summary>
    void BuildScreens()
    {
        ScreenRows.Children.Clear();
        if (MainWindow.Current is not { } win) return;
        var all = win.Screens.All.ToList();
        var here = ControlScreen(win);
        var on = ThemeService.Settings.OutputOn;
        for (int i = 0; i < all.Count; i++)
        {
            var sc = all[i];
            int number = i + 1;
            bool isControl = here != null && sc.Bounds == here.Bounds;
            string key = ScreenIdentify.Key(sc);
            var label = new TextBlock
            {
                Text = Loc.TF("Màn {0} · {1}×{2}", number, sc.Bounds.Width, sc.Bounds.Height) + (isControl ? "\n" + Loc.T("màn điều khiển") : ""),
                VerticalAlignment = VerticalAlignment.Center, Width = 190, TextWrapping = TextWrapping.Wrap
            };
            var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
            row.Children.Add(label);
            var toggle = new ToggleButton { MinWidth = 72, HorizontalContentAlignment = HorizontalAlignment.Center };
            toggle.Classes.Add("chip"); toggle.Classes.Add("pill");
            if (isControl && all.Count > 1)
            {
                toggle.Content = Loc.T("Tắt"); toggle.IsChecked = false; toggle.IsEnabled = false;
                ToolTip.SetTip(toggle, Loc.T("Đây là màn hình đang điều khiển app, không dùng làm màn chiếu khi có từ 2 màn hình"));
            }
            else if (all.Count == 1)
            {
                toggle.Content = Loc.T("Bật"); toggle.IsChecked = true; toggle.IsEnabled = false;
                ToolTip.SetTip(toggle, Loc.T("Máy chỉ có 1 màn hình: khi bật màn chiếu, app phủ kín màn này (F11 để tắt)"));
            }
            else
            {
                toggle.IsChecked = on == null || on.Contains(key);
                toggle.Content = Loc.T(toggle.IsChecked == true ? "Bật" : "Tắt");
                toggle.Click += (_, _) => SetScreenOn(key, toggle.IsChecked == true, toggle);
            }
            row.Children.Add(toggle);
            var id = new Button { Content = Loc.T("Nhận diện") };
            id.Classes.Add("chip"); id.Classes.Add("pill");
            id.Click += (_, _) => ScreenIdentify.ShowFor(sc, number, Loc.TF("Màn {0} · {1}×{2}", number, sc.Bounds.Width, sc.Bounds.Height) + (isControl ? "\n" + Loc.T("màn điều khiển") : ""));
            row.Children.Add(id);
            ScreenRows.Children.Add(row);
        }
        int usable = all.Count(sc => here == null || sc.Bounds != here.Bounds);
        ScreenNote.Text = all.Count <= 1
            ? Loc.T("Máy chỉ có 1 màn hình: khi bật màn chiếu, app phủ kín màn này. Cắm thêm tivi hoặc máy chiếu rồi bấm \"Dò lại màn hình\".")
            : Loc.TF("Máy có {0} màn hình, {1} màn dùng được làm màn chiếu. Màn nào Bật sẽ chiếu cùng lúc khi bấm nút Màn chiếu. Máy yếu hoặc chỉ có 1 cổng: chỉ bật 1 màn.", all.Count, usable);
    }

    void SetScreenOn(string key, bool on, ToggleButton tb)
    {
        try
        {
            tb.Content = Loc.T(on ? "Bật" : "Tắt");
            var st = ThemeService.Settings;
            if (st.OutputOn == null && MainWindow.Current is { } win)
            {
                // lần đầu chỉnh: bắt đầu từ trạng thái hiện thấy (mọi màn không phải màn điều khiển đang Bật)
                var here = ControlScreen(win);
                st.OutputOn = win.Screens.All.Where(sc => here == null || sc.Bounds != here.Bounds).Select(ScreenIdentify.Key).ToList();
            }
            st.OutputOn ??= new List<string>();
            if (on) { if (!st.OutputOn.Contains(key)) st.OutputOn.Add(key); } else st.OutputOn.Remove(key);
            SettingsStore.Save(st);
            MainWindow.Current?.ShowPage.ReapplyOutputs();   // đang chiếu thì áp ngay
            MainWindow.Current?.Toast(Loc.T(on ? "Đã bật màn này làm màn chiếu" : "Đã tắt màn này, sẽ không chiếu lên đây"), 5);
        }
        catch (Exception ex) { Logger.Error("Đổi Bật/Tắt màn chiếu lỗi", ex); MainWindow.Current?.Toast(Loc.T("Không lưu được: ") + ex.Message); }
    }

    void OnIdentifyAll(object? s, RoutedEventArgs e)
    {
        if (MainWindow.Current is not { } win) return;
        var here = ControlScreen(win);
        int n = 0;
        foreach (var sc in win.Screens.All.ToList())
        {
            n++;
            bool isControl = here != null && sc.Bounds == here.Bounds;
            ScreenIdentify.ShowFor(sc, n, Loc.TF("Màn {0} · {1}×{2}", n, sc.Bounds.Width, sc.Bounds.Height) + (isControl ? "\n" + Loc.T("màn điều khiển") : ""));
        }
    }

    void OnScanScreens(object? s, RoutedEventArgs e)
    {
        BuildScreens();
        MainWindow.Current?.Toast(Loc.TF("Đã dò lại: máy có {0} màn hình", MainWindow.Current.Screens.ScreenCount), 4);
    }

    void OnStub(object? s, RoutedEventArgs e)
    {
        if (s is Button b) MainWindow.Current?.Toast(Loc.TF("{0}: sẽ làm ở {1}", b.Content, Loc.T(b.Tag?.ToString() ?? "")));
    }

    void OnOnOff(object? s, RoutedEventArgs e)
    {
        if (s is ToggleButton tb) tb.Content = Loc.T(tb.IsChecked == true ? "Bật" : "Tắt");
    }

    void OnRadio(object? s, RoutedEventArgs e)
    {
        if (s is not ToggleButton tb || tb.Parent is not Panel p) return;
        tb.IsChecked = true;
        foreach (var o in p.Children.OfType<ToggleButton>()) if (o != tb) o.IsChecked = false;
    }
}
