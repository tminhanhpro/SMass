using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Markup.Xaml;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using TrinhChieu.Controls;
using TrinhChieu.Models;
using TrinhChieu.Services;

namespace TrinhChieu.Views;

public partial class ShowView : UserControl
{
    int _item = 2;       // đang chọn bài thứ mấy trong thứ tự lễ (mẫu: Đáp ca)
    int _sel = 2;        // slide đang xem trước
    int _live = 2;       // slide đang chiếu thật (đứng yên khi EDIT)
    bool _go = true;
    SlideItem[] _slides = Array.Empty<SlideItem>();
    SlideItem? _liveSlide;   // ảnh chụp slide đang lên màn chiếu; EDIT thì giữ nguyên (đứng hình)
    readonly List<Button> _thumbs = new();
    // Bài nào đã gắn file pptx thật (bước 2.2): thay slide mẫu bằng ảnh slide xuất từ PowerPoint
    readonly Dictionary<int, SlideItem[]> _deck = new();
    readonly Dictionary<int, string> _deckName = new();
    readonly Dictionary<int, string> _deckDir = new();
    readonly Dictionary<int, string> _deckPath = new();   // đường dẫn file pptx gốc của bài
    readonly Dictionary<int, int[]> _deckIds = new();     // SlideID từng slide của bài (2.6: tìm lại đúng slide sau khi sửa)
    readonly Dictionary<int, (long Len, DateTime Time)> _deckStamp = new();   // dung lượng + giờ sửa của file lúc nạp gần nhất
    string _liveInfo = "";                                // "Slide 3/6 · tên bài" của slide đang lên màn chiếu (đứng yên khi EDIT)
    string _num = "";                                     // số slide đang gõ (2.7: số + Enter)
    DateTime _numTime;
    readonly HashSet<int> _edited = new();                // bài đã mở trong PowerPoint để sửa: bấm GO thì lưu và nạp lại

    public ShowView()
    {
        InitializeComponent();
        var sunday = LiturgyCalendar.NextSunday(DateOnly.FromDateTime(DateTime.Today));
        LeTitle.Text = LiturgyCalendar.Describe(sunday).Label;
        BuildOrder();
        LoadItem(_item, 2);
        SetMode(true);
        UpdateClock();
        TryDelete(Path.Combine(Path.GetTempPath(), "SMass", "slides"));   // dọn ảnh slide của lần chạy trước
        CheckPowerPoint(false);
        AddHandler(KeyDownEvent, OnKeys, RoutingStrategies.Tunnel);
        var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        t.Tick += (_, _) => UpdateClock();
        t.Start();
    }

    private void InitializeComponent() => AvaloniaXamlLoader.Load(this);

    void UpdateClock() => Clock.Text = $"{DateTime.Now:HH:mm} · Live 00:00";

    void BuildOrder()
    {
        OrderList.Children.Clear();
        for (int i = 0; i < SampleData.Order.Length; i++)
        {
            int idx = i;
            var b = new Button
            {
                Content = $"{i + 1}. {SampleData.Order[i]}",
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Left,
            };
            b.Classes.Add("chip");
            b.Classes.Set("active", i == _item);
            b.Click += (_, _) => { LoadItem(idx, 0); BuildOrder(); };
            OrderList.Children.Add(b);
        }
    }

    void LoadItem(int item, int slide)
    {
        _item = item;
        _slides = _deck.TryGetValue(item, out var real) ? real : SampleData.Slides(SampleData.Order[item]);
        _sel = Math.Min(slide, _slides.Length - 1);
        if (_go) _live = _sel;
        BuildThumbs();
        RefreshAll();
    }

    void BuildThumbs()
    {
        ThumbList.Children.Clear();
        _thumbs.Clear();
        for (int i = 0; i < _slides.Length; i++)
        {
            int idx = i;
            var b = new Button { Width = 132, Height = 80 };
            b.Classes.Add("thumb");
            b.Content = new SlidePreview { Text = _slides[i].Label, ImagePath = _slides[i].Image, TextSize = 110, IsHitTestVisible = false };
            b.Click += (_, _) => Select(idx);
            _thumbs.Add(b);
            ThumbList.Children.Add(b);
        }
    }

    void Select(int i)
    {
        _sel = i;
        if (_go) _live = i;
        RefreshAll();
    }

    void RefreshAll()
    {
        string name = _deckName.TryGetValue(_item, out var fn) ? fn : SampleData.Order[_item];
        string head = _go ? "XEM TRƯỚC" : "ĐANG SOẠN";
        PreviewTitle.Text = $"{head} · {name.ToUpperInvariant()} · SLIDE {_sel + 1}/{_slides.Length}";
        Preview.Text = _slides[_sel].Text;
        Preview.ImagePath = _slides[_sel].Image;
        // GO: màn chiếu theo slide đang chọn. EDIT: giữ nguyên slide cuối cùng đã chiếu, dù đổi slide, đổi bài hay nạp lại file.
        if (_go || _liveSlide == null)
        {
            _liveSlide = _slides[_sel];
            _liveInfo = $"Slide {_sel + 1}/{_slides.Length} · {name}";
        }
        LiveInfo.Text = _liveInfo;
        Live.Text = _liveSlide.Text;
        Live.ImagePath = _liveSlide.Image;
        LiveBadge.Classes.Set("go", _go);
        LiveBadge.Classes.Set("edit", !_go);
        string cover = ApplyCover();
        LiveBadgeText.Text = (_go ? "●  ĐANG CHIẾU" : "ĐỨNG HÌNH · khán giả vẫn thấy slide này") + cover;
        for (int i = 0; i < _thumbs.Count; i++) _thumbs[i].Classes.Set("active", i == _sel);

        // 2.9: slide kế tiếp và số slide; cuối bài thì hiện bài sau (ảnh slide đầu nếu bài sau đã gắn file)
        if (_sel + 1 < _slides.Length)
        {
            NextPreview.Text = _slides[_sel + 1].Label;
            NextPreview.ImagePath = _slides[_sel + 1].Image;
            NextInfo.Text = $"Kế tiếp · slide {_sel + 2}/{_slides.Length}";
        }
        else if (_item + 1 < SampleData.Order.Length)
        {
            int ni = _item + 1;
            string nn = _deckName.TryGetValue(ni, out var dn) ? dn : SampleData.Order[ni];
            if (_deck.TryGetValue(ni, out var nd) && nd.Length > 0)
            {
                NextPreview.Text = nd[0].Label;
                NextPreview.ImagePath = nd[0].Image;
                NextInfo.Text = $"Hết bài · Bài sau: {nn} ({nd.Length} slide)";
            }
            else
            {
                NextPreview.ImagePath = null;
                NextPreview.Text = nn;
                NextInfo.Text = $"Hết bài · Bài sau: {nn}";
            }
        }
        else
        {
            NextPreview.ImagePath = null;
            NextPreview.Text = "Hết lễ";
            NextInfo.Text = "Hết bài · Hết lễ";
        }
    }

    void SetMode(bool go)
    {
        _go = go;
        if (go) _live = _sel;
        GoBtn.Classes.Set("goon", go);
        EditBtn.Classes.Set("editon", !go);
        GoLabel.Text = go ? "GO · đang chiếu" : "GO · đưa bản mới lên";
        RefreshAll();
    }

    /// <summary>2.1: kiểm tra PowerPoint đã cài chưa; chưa thì hiện khung báo kèm cách xử lý.</summary>
    void CheckPowerPoint(bool announce)
    {
        var st = PowerPointService.Instance.Check();
        PptBanner.IsVisible = st.State != PptState.Installed;
        PptMsg.Text = st.Help;
        if (announce)
            MainWindow.Current?.Toast(st.State == PptState.Installed ? "Đã thấy " + st.Summary.Replace("PowerPoint: ", "") : "Vẫn chưa thấy Microsoft PowerPoint");
    }

    /// <summary>2.2 (phần 1): chọn một file PowerPoint, gắn vào bài đang chọn, hiện ảnh slide thật ở xem trước và dải slide.</summary>
    async void OnOpenPptx(object? s, RoutedEventArgs e)
    {
        var ppt = PowerPointService.Instance;
        if (ppt.Check().State != PptState.Installed)
        {
            CheckPowerPoint(false);
            MainWindow.Current?.Toast("Cần có Microsoft PowerPoint để mở file");
            return;
        }
        var top = TopLevel.GetTopLevel(this);
        if (top == null) return;
        var picked = await top.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Chọn file PowerPoint",
            AllowMultiple = false,
            FileTypeFilter = new[] { new FilePickerFileType("PowerPoint") { Patterns = new[] { "*.pptx", "*.ppt", "*.pptm", "*.ppsx" } } },
        });
        if (picked.Count == 0) return;
        string? path = picked[0].TryGetLocalPath();
        if (path == null) { MainWindow.Current?.Toast("Không lấy được đường dẫn file"); return; }

        await LoadDeckAsync(path, 0);
    }

    /// <summary>Đọc lại file pptx (xuất ảnh từng slide) và thay vào bài đang chọn, giữ nguyên vị trí slide nếu còn.</summary>
    async Task LoadDeckAsync(string path, int slide)
    {
        var ppt = PowerPointService.Instance;
        OpenBtn.IsEnabled = false;
        MainWindow.Current?.Toast("Đang đọc file, vài giây...");
        try
        {
            string dir = Path.Combine(Path.GetTempPath(), "SMass", "slides", Guid.NewGuid().ToString("N"));
            var stamp = StampOf(path);
            var r = await ppt.ExportSlidesAsync(path, dir);
            if (!r.Ok || r.Images.Length == 0)
            {
                MainWindow.Current?.Toast(r.Ok ? "File không có slide nào" : r.Message);
                return;
            }
            if (_deckDir.TryGetValue(_item, out var old)) TryDelete(old);
            _deckDir[_item] = dir;
            _deckIds[_item] = r.SlideIds ?? Array.Empty<int>();
            _deckStamp[_item] = stamp;
            _deckName[_item] = Path.GetFileNameWithoutExtension(path);
            _deckPath[_item] = path;
            _deck[_item] = r.Images.Select((img, i) => new SlideItem($"Slide {i + 1}", "", img)).ToArray();
            LoadItem(_item, slide);
            MainWindow.Current?.Toast($"Đã nạp {r.Images.Length} slide từ {Path.GetFileName(path)}");
        }
        catch (Exception ex)
        {
            Logger.Error("Mở file pptx lỗi", ex);
            MainWindow.Current?.Toast("Không mở được file");
        }
        finally { OpenBtn.IsEnabled = true; }
    }

    /// <summary>2.4: Lưu = sao lưu bản đang có trên đĩa rồi bấm Lưu trong PowerPoint; chỉ giữ 3 bản cũ gần nhất.</summary>
    async void OnSavePpt(object? s, RoutedEventArgs e)
    {
        if (!_deckPath.TryGetValue(_item, out var path))
        {
            MainWindow.Current?.Toast("Bài này chưa có file. Bấm \"Mở file .pptx\" để gắn file trước");
            return;
        }
        if (s is Button btn) btn.IsEnabled = false;
        try
        {
            try { await Task.Run(() => BackupService.Backup(path)); }
            catch (Exception ex)
            {
                Logger.Error("Sao lưu trước khi lưu lỗi", ex);
                MainWindow.Current?.Toast("Không sao lưu được nên chưa lưu: " + ex.Message);
                return;
            }
            var r = await PowerPointService.Instance.SaveAsync(path);
            if (r.Ok) _edited.Add(_item);
            MainWindow.Current?.Toast(r.Ok ? "Đã lưu, bản cũ được giữ lại (tối đa 3 bản)" : r.Message);
        }
        finally { if (s is Button b2) b2.IsEnabled = true; }
    }

    /// <summary>2.4: danh sách bản sao lưu; chọn một bản để khôi phục đè lên file gốc.</summary>
    void OnRestoreMenu(object? s, RoutedEventArgs e)
    {
        if (!_deckPath.TryGetValue(_item, out var path))
        {
            MainWindow.Current?.Toast("Bài này chưa có file nên chưa có bản sao lưu");
            return;
        }
        var backups = BackupService.List(path);
        if (backups.Count == 0)
        {
            MainWindow.Current?.Toast("Chưa có bản sao lưu nào của file này");
            return;
        }
        var fly = new MenuFlyout();
        foreach (var f in backups)
        {
            string file = f;
            var item = new MenuItem { Header = "Khôi phục: " + BackupService.Describe(file) };
            item.Click += async (_, _) => await RestoreAsync(path, file);
            fly.Items.Add(item);
        }
        if (s is Control c) fly.ShowAt(c);
    }

    async Task RestoreAsync(string path, string backupFile)
    {
        try
        {
            await Task.Run(() => BackupService.Restore(path, backupFile));
        }
        catch (IOException ex)
        {
            Logger.Error("Khôi phục lỗi (file đang bị khoá?)", ex);
            MainWindow.Current?.Toast("Không ghi đè được. Hãy đóng file trong PowerPoint rồi thử lại");
            return;
        }
        catch (Exception ex)
        {
            Logger.Error("Khôi phục lỗi", ex);
            MainWindow.Current?.Toast("Không khôi phục được: " + ex.Message);
            return;
        }
        await LoadDeckAsync(path, _sel);
        MainWindow.Current?.Toast("Đã khôi phục. Bản trước đó cũng được sao lưu, khôi phục nhầm vẫn quay lại được");
    }

    /// <summary>2.3 + sao lưu của 2.4: sao lưu file gốc, mở trong PowerPoint để sửa, chuyển sang EDIT (màn chiếu đứng hình).</summary>
    async void OnEditPpt(object? s, RoutedEventArgs e)
    {
        if (!_deckPath.TryGetValue(_item, out var path))
        {
            MainWindow.Current?.Toast("Bài này chưa có file. Bấm \"Mở file .pptx\" để gắn file trước");
            return;
        }
        var ppt = PowerPointService.Instance;
        if (ppt.Check().State != PptState.Installed)
        {
            CheckPowerPoint(false);
            MainWindow.Current?.Toast("Cần có Microsoft PowerPoint để sửa");
            return;
        }
        if (s is Button btn) btn.IsEnabled = false;
        try
        {
            try { await Task.Run(() => BackupService.Backup(path)); }
            catch (Exception ex)
            {
                Logger.Error("Sao lưu trước khi sửa lỗi", ex);
                MainWindow.Current?.Toast("Không sao lưu được nên chưa mở để sửa: " + ex.Message);
                return;   // không sao lưu được thì không cho sửa đè
            }
            var r = await ppt.OpenForEditAsync(path);
            if (!r.Ok) { MainWindow.Current?.Toast(r.Message); return; }
            _edited.Add(_item);
            SetMode(false);
            MainWindow.Current?.Toast("Đã sao lưu và mở PowerPoint. Sửa xong bấm Ctrl+S để lưu");
        }
        finally { if (s is Button b2) b2.IsEnabled = true; }
    }

    static void TryDelete(string dir)
    {
        try { if (Directory.Exists(dir)) Directory.Delete(dir, true); } catch { /* dọn bộ nhớ đệm, lỗi cũng không sao */ }
    }

    void OnPptRecheck(object? s, RoutedEventArgs e) => CheckPowerPoint(true);

    void OnEdit(object? s, RoutedEventArgs e)
    {
        SetMode(false);
        MainWindow.Current?.Toast("EDIT: màn chiếu đứng hình. Phím mũi tên chỉ di chuyển trong khung soạn");
    }

    /// <summary>2.5: ở EDIT, phím chỉ tác động khung soạn (xem trước), không đụng màn chiếu. Phím khi GO làm ở 2.7.</summary>
    void OnKeys(object? s, KeyEventArgs e)
    {
        if (TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement() is TextBox) return;   // đang gõ chữ chạy thì để yên
        if (_go) { OnGoKeys(e); return; }
        if (e.KeyModifiers != KeyModifiers.None) return;
        int? target = e.Key switch
        {
            Key.Right or Key.Down or Key.PageDown => _sel + 1,
            Key.Left or Key.Up or Key.PageUp => _sel - 1,
            Key.Home => 0,
            Key.End => _slides.Length - 1,
            _ => null,
        };
        if (target == null) return;
        e.Handled = true;
        int t = Math.Clamp(target.Value, 0, _slides.Length - 1);
        if (t == _sel) return;
        _sel = t;
        RefreshAll();
        if (t < _thumbs.Count) _thumbs[t].BringIntoView();
    }
    /// <summary>2.6: GO = sao lưu, bấm Lưu trong PowerPoint, nạp ảnh slide mới, về đúng slide rồi mới đưa lên màn chiếu. Lỗi thì giữ EDIT, màn chiếu vẫn đứng hình.</summary>
    async void OnGo(object? s, RoutedEventArgs e)
    {
        if (_go) return;
        GoBtn.IsEnabled = false;
        try
        {
            var res = await SyncEditedAsync();
            if (!res.Ok) return;
            SetMode(true);
            MainWindow.Current?.Toast(res.Note);
        }
        finally { GoBtn.IsEnabled = true; }
    }

    static (long Len, DateTime Time) StampOf(string path)
    {
        try { var f = new FileInfo(path); return (f.Length, f.LastWriteTimeUtc); }
        catch { return (-1, default); }
    }

    /// <summary>Với mỗi bài đã mở để sửa: sao lưu, lưu trong PowerPoint, nếu file đổi thì nạp lại ảnh (đọc từ bản sao tạm nên không đụng cửa sổ PowerPoint đang sửa).
    /// Chưa đổi gì thì bỏ qua cho nhanh. Trả Ok=false (đã báo lỗi) thì GO không được chuyển.</summary>
    async Task<(bool Ok, string Note)> SyncEditedAsync()
    {
        var items = _edited.Where(i => _deckPath.ContainsKey(i)).OrderBy(i => i == _item ? 0 : 1).ToList();
        if (items.Count == 0) return (true, "GO: đang chiếu slide đang soạn");

        var ppt = PowerPointService.Instance;
        int oldSel = _sel;
        bool reloaded = false;
        SlideSpot? spot = null;
        string warn = "";
        MainWindow.Current?.Toast("Đang lưu và nạp bản mới, vài giây...");

        foreach (int it in items)
        {
            string path = _deckPath[it];
            if (!File.Exists(path))
            {
                warn += $" (Không thấy file {Path.GetFileName(path)}, vẫn chiếu bản đã nạp)";
                continue;
            }

            // 1. Sao lưu rồi lưu trong PowerPoint. Lỗi thì dừng, không đưa lên màn chiếu.
            try { await Task.Run(() => BackupService.Backup(path)); }
            catch (Exception ex)
            {
                Logger.Error("Sao lưu trước khi GO lỗi", ex);
                MainWindow.Current?.Toast("Không sao lưu được nên chưa GO: " + ex.Message);
                return (false, "");
            }
            var sv = await ppt.SaveIfOpenAsync(path);
            if (!sv.Ok) { MainWindow.Current?.Toast(sv.Message); return (false, ""); }

            // 2. File không đổi từ lần nạp trước thì khỏi nạp lại
            var now = StampOf(path);
            if (_deckStamp.TryGetValue(it, out var st) && st == now) continue;

            // 3. Nạp bản mới qua bản sao tạm
            string tmpDir = Path.Combine(Path.GetTempPath(), "SMass", "copies", Guid.NewGuid().ToString("N"));
            string tmp = Path.Combine(tmpDir, Path.GetFileName(path));
            string dir = Path.Combine(Path.GetTempPath(), "SMass", "slides", Guid.NewGuid().ToString("N"));
            DeckResult r;
            try
            {
                Directory.CreateDirectory(tmpDir);
                await Task.Run(() => BackupService.CopyShared(path, tmp));
                r = await ppt.ExportSlidesAsync(tmp, dir);
            }
            catch (Exception ex)
            {
                Logger.Error("Nạp bản mới khi GO lỗi: " + path, ex);
                MainWindow.Current?.Toast("Không đọc được bản mới: " + ex.Message);
                return (false, "");
            }
            finally { TryDelete(tmpDir); }
            if (!r.Ok || r.Images.Length == 0)
            {
                MainWindow.Current?.Toast(r.Ok ? "File không có slide nào nên chưa đưa lên màn chiếu" : r.Message);
                return (false, "");
            }

            // 4. Tìm lại đúng slide (bài đang chọn). Xoá mất thì về slide gần nhất.
            var ids = r.SlideIds ?? Array.Empty<int>();
            if (it == _item)
            {
                var oldIds = _deckIds.TryGetValue(it, out var oi) ? oi : Array.Empty<int>();
                spot = SlideLocator.Find(oldIds, oldSel, ids, r.Images.Length);
            }
            if (_deckDir.TryGetValue(it, out var oldDir)) TryDelete(oldDir);
            _deckDir[it] = dir;
            _deckIds[it] = ids;
            _deckStamp[it] = now;
            _deck[it] = r.Images.Select((img, i) => new SlideItem($"Slide {i + 1}", "", img)).ToArray();
            reloaded = true;
        }

        if (!reloaded) return (true, "GO: không có thay đổi mới, đang chiếu" + warn);

        if (spot != null)
        {
            LoadItem(_item, spot.Index);   // vẫn ở EDIT nên màn chiếu chưa đổi; OnGo sẽ SetMode(true)
            if (spot.Index < _thumbs.Count) _thumbs[spot.Index].BringIntoView();
            string where = $"slide {spot.Index + 1}/{_slides.Length}";
            return (true, (spot.Exact
                ? $"GO: đã lưu, nạp bản mới, đang chiếu {where}"
                : $"GO: slide {oldSel + 1} đã bị xóa, chuyển sang {where} (gần nhất)") + warn);
        }
        return (true, "GO: đã lưu và nạp bản mới" + warn);
    }

    /// <summary>Màn đen/trắng/hình giáo xứ theo 3 nút bên phải. Trả về chữ thêm vào nhãn ĐANG CHIẾU.</summary>
    string ApplyCover()
    {
        bool black = BlackBtn.IsChecked == true, white = WhiteBtn.IsChecked == true, parish = ParishBtn.IsChecked == true;
        LiveCover.IsVisible = black || white || parish;
        IBrush fill = Brushes.Black;
        if (white) fill = Brushes.White;
        else if (parish) fill = new SolidColorBrush(Color.Parse("#1B1B2B"));
        LiveCover.Background = fill;
        LiveCoverText.Text = parish ? "Hình giáo xứ" : "";
        return black ? " · MÀN ĐEN" : white ? " · MÀN TRẮNG" : parish ? " · HÌNH GIÁO XỨ" : "";
    }

    bool Covered => BlackBtn.IsChecked == true || WhiteBtn.IsChecked == true || ParishBtn.IsChecked == true;

    void ClearCover()
    {
        BlackBtn.IsChecked = WhiteBtn.IsChecked = ParishBtn.IsChecked = false;
        RefreshAll();
    }

    /// <summary>Bấm lần nữa thì bật lại slide (như B, W của PowerPoint).</summary>
    void ToggleCover(ToggleButton tb)
    {
        bool on = tb.IsChecked != true;
        BlackBtn.IsChecked = WhiteBtn.IsChecked = ParishBtn.IsChecked = false;
        tb.IsChecked = on;
        RefreshAll();
    }

    void GoTo(int i)
    {
        i = Math.Clamp(i, 0, _slides.Length - 1);
        Select(i);
        if (i < _thumbs.Count) _thumbs[i].BringIntoView();
    }

    /// <summary>2.7: phím tắt khi GO, theo bảng trong kế hoạch. Phím đã xử lý thì đánh dấu Handled để nút đang chọn không bị bấm nhầm bởi Space/Enter.</summary>
    void OnGoKeys(KeyEventArgs e)
    {
        var mod = e.KeyModifiers;
        if (mod == KeyModifiers.Control)
        {
            string? pen = e.Key switch { Key.P => "Bút (Ctrl+P)", Key.A => "Mũi tên (Ctrl+A)", Key.L => "Con trỏ laser (Ctrl+L)", _ => null };
            if (pen != null) { e.Handled = true; MainWindow.Current?.Toast($"{pen}: cần nối vào slideshow PowerPoint, làm sau Giai đoạn 0.7"); }
            return;
        }
        if (mod != KeyModifiers.None) return;

        // Số + Enter: đến slide
        int d = e.Key >= Key.D0 && e.Key <= Key.D9 ? e.Key - Key.D0 : e.Key >= Key.NumPad0 && e.Key <= Key.NumPad9 ? e.Key - Key.NumPad0 : -1;
        if (d >= 0)
        {
            e.Handled = true;
            if (DateTime.Now - _numTime > TimeSpan.FromSeconds(3)) _num = "";
            if (_num.Length < 4) _num += d;
            _numTime = DateTime.Now;
            MainWindow.Current?.Toast($"Đến slide {_num}: bấm Enter");
            return;
        }
        bool hasNum = _num.Length > 0 && DateTime.Now - _numTime <= TimeSpan.FromSeconds(3);
        if (e.Key != Key.Enter) _num = "";
        if (e.Key == Key.Enter && hasNum)
        {
            e.Handled = true;
            int n = int.Parse(_num);
            _num = "";
            if (n < 1 || n > _slides.Length) { MainWindow.Current?.Toast($"Không có slide {n} (bài này có {_slides.Length} slide)"); return; }
            if (Covered) ClearCover();
            GoTo(n - 1);
            return;
        }
        _num = "";

        bool next = e.Key is Key.Right or Key.Down or Key.Space or Key.Enter or Key.N or Key.PageDown;
        bool prev = e.Key is Key.Left or Key.Up or Key.Back or Key.P or Key.PageUp;
        if (next || prev)
        {
            e.Handled = true;
            if (Covered) { ClearCover(); return; }   // đang màn đen/trắng: phím đầu tiên chỉ bật lại slide (cần đối chiếu ở 2.8)
            int t = _sel + (next ? 1 : -1);
            if (t >= _slides.Length) { MainWindow.Current?.Toast("Đã ở slide cuối của bài"); return; }
            if (t < 0) { MainWindow.Current?.Toast("Đang ở slide đầu của bài"); return; }
            GoTo(t);
            return;
        }

        switch (e.Key)
        {
            case Key.Home: e.Handled = true; if (Covered) ClearCover(); GoTo(0); break;
            case Key.End: e.Handled = true; if (Covered) ClearCover(); GoTo(_slides.Length - 1); break;
            case Key.B or Key.OemPeriod: e.Handled = true; ToggleCover(BlackBtn); break;
            case Key.W or Key.OemComma: e.Handled = true; ToggleCover(WhiteBtn); break;
            case Key.E: e.Handled = true; MainWindow.Current?.Toast("Xóa nét vẽ (E): cần nối vào slideshow PowerPoint, làm sau Giai đoạn 0.7"); break;
            case Key.Escape: e.Handled = true; MainWindow.Current?.Toast("Esc (kết thúc chiếu): sẽ làm ở bước 2.8, có hỏi xác nhận trước"); break;
        }
    }

    void OnRefrain(object? s, RoutedEventArgs e)
    {
        for (int j = _sel; j >= 0; j--)
            if (_slides[j].Label == "Điệp khúc") { Select(j); return; }
        MainWindow.Current?.Toast("Bài này chưa có slide điệp khúc");
    }

    void OnSettings(object? s, RoutedEventArgs e) => MainWindow.Current?.Navigate("set");
    void OnLibrary(object? s, RoutedEventArgs e) => MainWindow.Current?.Navigate("lib");

    void OnStub(object? s, RoutedEventArgs e)
    {
        if (s is not Button b) return;
        string name = (b.Content as Panel)?.Children.OfType<TextBlock>().FirstOrDefault()?.Text ?? b.Content?.ToString() ?? "Nút";
        MainWindow.Current?.Toast($"{name}: sẽ làm ở {b.Tag}");
    }

    void OnToggle(object? s, RoutedEventArgs e)
    {
        if (s is ToggleButton tb && tb.Tag is string name)
            tb.Content = $"{name}: {(tb.IsChecked == true ? "Bật" : "Tắt")}";
    }

    void OnExclusive(object? s, RoutedEventArgs e)
    {
        if (s is not ToggleButton tb || tb.Parent is not Panel p) return;
        if (tb.IsChecked == true)
            foreach (var other in p.Children.OfType<ToggleButton>()) if (other != tb) other.IsChecked = false;
        RefreshAll();   // 2.7: cập nhật màn đen/trắng trên màn chiếu
    }

    void OnRadio(object? s, RoutedEventArgs e)
    {
        if (s is not ToggleButton tb || tb.Parent is not Panel p) return;
        tb.IsChecked = true;
        foreach (var other in p.Children.OfType<ToggleButton>()) if (other != tb) other.IsChecked = false;
    }
}
