using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Markup.Xaml;
using Avalonia.Platform;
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
    string[] _parts = SampleData.Order;   // 4.3: các phần của lễ đang chiếu
    int _firstExtra = int.MaxValue;        // 4.5: từ vị trí này trở đi là bài chèn đột xuất
    (int Item, int Slide)? _returnTo;      // 4.5: chỗ quay lại sau bài chèn
    bool _waiting, _loadingOrder;          // hình chờ giữa hai bài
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
    readonly Dictionary<int, bool[]> _refrain = new();      // 2.10: slide nào là điệp khúc (bài gắn file thật)
    readonly Dictionary<int, bool[]> _refrainAuto = new();  // kết quả tự nhận (để biết khi nào người dùng sửa tay)
    readonly List<Border> _thumbBadges = new();
    string _liveInfo = "";                                // "Slide 3/6 · tên bài" của slide đang lên màn chiếu (đứng yên khi EDIT)
    string _num = "";                                     // số slide đang gõ (2.7: số + Enter)
    DateTime _numTime;
    readonly HashSet<int> _edited = new();                // bài đã mở trong PowerPoint để sửa: bấm GO thì lưu và nạp lại
    bool _confirmEnd;                                     // 2.8: đang hiện hộp "Kết thúc chiếu?"

    public ShowView()
    {
        InitializeComponent();
        WorkCopy.AutoCommitted += OnAutoCommitted;   // 13.3
        InitInline();
        var sunday = LiturgyCalendar.NextSunday(DateOnly.FromDateTime(DateTime.Today));
        LeTitle.Text = LiturgyCalendar.Describe(sunday).Display;
        BuildOrder();
        LoadItem(_item, 2);
        SetMode(true);
        Clock.IsHitTestVisible = false;   // đồng hồ chỉ để xem: bấm hay rê chuột vào không làm gì (livestream chỉ bật bằng nút "Phát trực tiếp")
        Loc.Changed += OnLangChanged;
        RefreshLang();
        UpdateClock();
        TryDelete(Path.Combine(Path.GetTempPath(), "SMass", "slides"));   // dọn ảnh slide của lần chạy trước
        CheckPowerPoint(false);
        UpdateRefrainLabel();
        RefrainKeys.Changed += UpdateRefrainLabel;
        HookSelfLive();   // 9.3c
        // Phím bắt ở cấp CỬA SỔ, không ở cấp ShowView: bấm chuột ra chỗ không nhận phím (dòng chữ, nền...) làm mất tiêu điểm
        // thì sự kiện phím chỉ tới cửa sổ chứ không xuống tới ShowView, nên Space/→ ngừng chạy giữa chừng.
        AttachedToVisualTree += (_, _) => { _keyTop = TopLevel.GetTopLevel(this); _keyTop?.AddHandler(KeyDownEvent, OnKeys, RoutingStrategies.Tunnel); };
        DetachedFromVisualTree += (_, _) => { _keyTop?.RemoveHandler(KeyDownEvent, OnKeys); _keyTop = null; };
        OutputBtn.AddHandler(PointerReleasedEvent, OnOutputBtnRightClick, RoutingStrategies.Bubble, true);
        var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        t.Tick += (_, _) => UpdateClock();
        t.Start();
    }

    private void InitializeComponent() => AvaloniaXamlLoader.Load(this);

    void UpdateClock()
    {
        var t = _liveTimer.Elapsed;
        string live = t.TotalHours >= 1 ? t.ToString(@"h\:mm\:ss") : t.ToString(@"mm\:ss");
        var now = DateTime.Now;
        string[] thu = Loc.IsEn ? new[] { "Sun", "Mon", "Tue", "Wed", "Thu", "Fri", "Sat" } : new[] { "CN", "T2", "T3", "T4", "T5", "T6", "T7" };
        Clock.Text = $"{thu[(int)now.DayOfWeek]} {now:dd/MM} · {now:HH:mm} · {(_liveTimer.IsRunning ? "● " : "")}Live {live}";
        bool onAir = _liveTimer.IsRunning || SelfLive.IsRunning;   // đang phát: đỏ, không phát: xanh lá
        LiveBtn.Classes.Set("danger", onAir);
        LiveBtn.Classes.Set("golive", !onAir);
        CheckOutputScreen();
        RefreshDay();
    }

    DateOnly _dayShown;

    /// <summary>13.6d: chấm màu áo lễ và tên ngày phụng vụ của hôm nay trên thanh trên; bấm mở màn Lịch phụng vụ. Chỉ tính lại khi sang ngày mới.</summary>
    void RefreshDay()
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        if (today == _dayShown) return;
        _dayShown = today;
        try
        {
            // sang ngày mới: tên lễ và tiêu đề tự đổi theo, không cần mở lại app
            LeTitle.Text = LiturgyCalendar.Describe(LiturgyCalendar.NextSunday(today)).Display;
            MainWindow.Current?.RefreshAutoOrderName();
            RefreshOrderBar();
            var d = LiturgyDay.Get(today);
            DayDot.Background = new SolidColorBrush(CalendarDialog.VestmentColor(d.Color));
            DayText.Text = d.TitleText;
            string tip = Loc.TF("Hôm nay: {0}, áo lễ màu {1}, {2}. Bấm để mở Lịch phụng vụ.", d.TitleText, d.ColorText, d.RankText);
            ToolTip.SetTip(DayChip, tip);
            Avalonia.Automation.AutomationProperties.SetName(DayChip, tip);
        }
        catch (Exception ex) { Logger.Error("Tính ngày phụng vụ hôm nay lỗi", ex); DayChip.IsVisible = false; }
    }

    void OnDayChip(object? s, RoutedEventArgs e)
    {
        try { if (TopLevel.GetTopLevel(this) is Window top) CalendarDialog.Open(top); }
        catch (Exception ex) { Logger.Error("Mở lịch phụng vụ lỗi", ex); MainWindow.Current?.Toast(Loc.T("Không mở được lịch: ") + ex.Message); }
    }

    // 5.9: thời lượng livestream, bấm tay vào đồng hồ (tới Giai đoạn 8 sẽ tự chạy theo OBS). Chỉ hiện trên màn điều khiển.
    readonly System.Diagnostics.Stopwatch _liveTimer = new();

    // 8.3: bảng phát trực tiếp
    void OnLive(object? s, RoutedEventArgs e)
    {
        if (MainWindow.Current is not { } win) return;
        if (_rehearsing) { win.Toast("ĐANG TẬP DƯỢT: không phát trực tiếp"); return; }
        new LiveDialog(on => { if (on) _liveTimer.Restart(); else _liveTimer.Stop(); UpdateClock(); }).Show(win);
    }

    void BuildOrder()
    {
        if (_orderEditing) { BuildOrderEditor(); return; }
        OrderList.Children.Clear();
        for (int i = 0; i < _parts.Length; i++)
        {
            int idx = i;
            var b = new Button
            {
                Content = $"{i + 1}. {Loc.T(_parts[i])}",
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Left,
            };
            b.Classes.Add("chip");
            b.Classes.Set("active", i == _item);
            b.Click += (_, _) => { LoadItem(idx, 0); BuildOrder(); };
            if (FullSlot(i) is { } full) OrderList.Children.Add(FullRow(b, i, full));
            else if (i < _firstExtra)
            {
                var reset = new Button { Content = "↻", FontWeight = FontWeight.Bold, MinWidth = 40, Margin = new Avalonia.Thickness(6, 0, 0, 0) };
                reset.Classes.Add("chip");
                ToolTip.SetTip(reset, Loc.T("Reset phần này: bỏ file hiện có rồi mở Thư viện để chọn bài mới"));
                reset.Click += (_, _) => ResetFromList(idx);
                var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Children = { b, reset } };
                Grid.SetColumn(reset, 1);
                OrderList.Children.Add(row);
            }
            else OrderList.Children.Add(b);
        }
        {
            var all = new Button { Content = Loc.T("↻ Reset tất cả"), HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Center };
            all.Classes.Add("chip");
            ToolTip.SetTip(all, Loc.T("Bỏ hết bài ở mọi phần để nhập mới từ đầu"));
            all.Click += (_, _) => ResetFromList(null);
            OrderList.Children.Add(all);
            OrderList.Children.Add(LocateButton());
        }
    }

    /// <summary>4.3: đưa lễ đã soạn lên màn chiếu, nạp lần lượt từng bài. Xong thì ở EDIT, bấm GO để chiếu.</summary>
    public async Task LoadOrderAsync(ServiceOrder o)
    {
        o = OrderStore.Active(o);   // 12.1: bỏ các phần đang tắt
        if (_loadingOrder) return;
        if (o.Slots.Count == 0) { MainWindow.Current?.Toast("Phần nào cũng đang tắt, chưa có gì để chiếu"); return; }
        _loadingOrder = true;
        try
        {
            SetMode(false);
            _deck.Clear(); _deckName.Clear(); _deckDir.Clear(); _deckPath.Clear(); _deckIds.Clear();
            _deckStamp.Clear(); _refrain.Clear(); _refrainAuto.Clear(); _edited.Clear();
            _parts = o.Slots.Select(x => x.Part).ToArray();
            _order = null; _waiting = false;
            UseCountdown(o);
            _firstExtra = int.MaxValue; _returnTo = null;
            var missing = new List<string>();
            for (int i = 0; i < o.Slots.Count; i++)
            {
                var slot = o.Slots[i];
                if (slot.Empty) continue;
                if (!File.Exists(slot.Path)) { missing.Add(slot.Title); continue; }
                LoadItem(i, 0);
                await LoadDeckAsync(slot.Path, 0);
                if (!_deckPath.ContainsKey(i)) missing.Add(slot.Title);
            }
            LoadItem(0, 0);
            BuildOrder();
            _order = o;
            _loadedSig = SigOf(o);
            LoadItem(0, 0);   // 12.15: dựng dải trang cả lễ
            SaveResume();
            MainWindow.Current?.Toast(missing.Count == 0 ? "Đã nạp lễ. Bấm GO để chiếu"
                : Loc.T("CHƯA NẠP ĐƯỢC: ") + string.Join(", ", missing), 10);
        }
        catch (Exception ex) { Logger.Error("Nạp lễ lên màn chiếu lỗi", ex); MainWindow.Current?.Toast(Loc.T("Không nạp được lễ: ") + ex.Message); }
        finally { _loadingOrder = false; }
    }

    /// <summary>4.5: chèn một bài ngoài thứ tự lễ. Màn chiếu đứng hình tới khi bấm GO; hết bài thì quay lại chỗ cũ.</summary>
    async void OnInsertSong(object? s, RoutedEventArgs e)
    {
        if (_loadingOrder || TopLevel.GetTopLevel(this) is not { } top) return;
        _loadingOrder = true;
        try
        {
            var picked = await top.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = Loc.T("Chọn bài đột xuất"),
                FileTypeFilter = new[] { new FilePickerFileType("PowerPoint") { Patterns = new[] { "*.pptx", "*.ppt", "*.ppsx", "*.pps" } } }
            });
            if (picked.Count == 0) return;
            SetMode(false);
            var spot = (_item, _sel);
            int at = _parts.Length;
            _parts = _parts.Append("Bài chèn").ToArray();
            LoadItem(at, 0);
            await LoadDeckAsync(picked[0].Path.LocalPath, 0);
            if (!_deckPath.ContainsKey(at))
            {
                _parts = _parts.Take(at).ToArray();
                LoadItem(spot._item, spot._sel);
                MainWindow.Current?.Toast("KHÔNG NẠP ĐƯỢC bài chèn, đã về chỗ cũ");
            }
            else
            {
                _firstExtra = Math.Min(_firstExtra, at);
                if (spot._item < _firstExtra) _returnTo = spot;   // chèn nối tiếp thì vẫn nhớ chỗ đầu tiên
                MainWindow.Current?.Toast("Đã chèn. Bấm GO để chiếu, hết bài sẽ quay lại chỗ cũ", 8);
            }
            BuildOrder();
        }
        catch (Exception ex) { Logger.Error("Chèn bài đột xuất lỗi", ex); MainWindow.Current?.Toast(Loc.T("Không chèn được: ") + ex.Message); }
        finally { _loadingOrder = false; }
    }

    string _loadedSig = "";
    static string SigOf(ServiceOrder o) => string.Join("|", OrderStore.Active(o).Slots.Select(x => x.Path ?? ""));

    /// <summary>Lễ đang soạn có khác lễ đang nằm trên màn chiếu không (có bài mới được chọn).</summary>
    public bool NeedsReload(ServiceOrder o) => SigOf(o) != _loadedSig;

    /// <summary>Bỏ bài đã nạp của một phần (hoặc mọi phần) khỏi màn chiếu mà không nạp lại cả lễ.</summary>
    public void ClearLoaded(int? item, ServiceOrder current)
    {
        foreach (int k in (item is { } i ? new List<int> { i } : _deckPath.Keys.Concat(_deck.Keys).Distinct().ToList()))
        {
            _deck.Remove(k); _deckName.Remove(k); _deckDir.Remove(k); _deckPath.Remove(k); _deckIds.Remove(k);
            _deckStamp.Remove(k); _refrain.Remove(k); _refrainAuto.Remove(k); _edited.Remove(k);
        }
        _loadedSig = SigOf(current);
        if (_parts.Length > 0) LoadItem(Math.Min(_item, _parts.Length - 1), 0);
        BuildOrder();
    }

    /// <summary>Phần chưa có bài: trong lễ đã soạn thì để trống (một slide không chữ), không dùng slide mẫu giả.</summary>
    SlideItem[] SlidesOf(int item) =>
        _deck.TryGetValue(item, out var real) ? real
        : _order != null ? new[] { new SlideItem("Chưa có bài", "") }
        : SampleData.Slides(_parts[item]);

    void LoadItem(int item, int slide)
    {
        _item = item;
        _slides = SlidesOf(item);
        _sel = Math.Min(slide, _slides.Length - 1);
        if (_go) _live = _sel;
        BuildThumbs();
        RefreshAll();
    }

    void Select(int i)
    {
        _sel = i;
        if (_go) _live = i;
        RefreshAll();
    }

    /// <summary>13.3: PowerPoint vừa lưu bản làm việc và app đã tự chép về file gốc (hoặc báo lỗi). Gọi từ luồng nền.</summary>
    void OnAutoCommitted(string original, WorkCopy.CommitResult r)
    {
        Dispatcher.UIThread.Post(() =>
        {
            var items = _deckPath.Where(kv => string.Equals(kv.Value, original, StringComparison.OrdinalIgnoreCase)).Select(kv => kv.Key).ToList();
            if (items.Count == 0) return;
            foreach (int i in items) _edited.Add(i);
            MainWindow.Current?.Toast(r.Ok ? "Đã tự lưu vào file gốc (bản cũ được giữ lại). Bấm GO để chiếu bản mới" : r.Message, r.Ok ? 5 : 15);
        });
    }

    void RefreshAll()
    {
        DropGhost();
        RefreshToolbar();
        RefreshStripPath();
        string name = _deckName.TryGetValue(_item, out var fn) ? fn : _parts[_item];
        string head = Loc.T(_go ? "XEM TRƯỚC" : "ĐANG SOẠN");
        PreviewTitle.Text = Loc.TF("{0} · {1} · SLIDE {2}/{3}", head, Loc.T(name).ToUpperInvariant(), _sel + 1, _slides.Length) + (IsRefrain(_item, _sel) ? Loc.T(" · ĐK") : "")
            + (_order != null ? Loc.TF(" · {0} · TRANG {1}/{2}", Loc.T(_parts[_item]).ToUpperInvariant(), _pageBefore + _sel + 1, _pageTotal) : "");
        for (int i = 0; i < _thumbBadges.Count; i++) _thumbBadges[i].IsVisible = IsRefrain(_item, i);
        Preview.Text = Loc.T(_slides[_sel].Text);
        // đang chờ xuất lại ảnh sau khi sửa chữ: không chồng ảnh cũ lên chữ mới
        if (_ghost != null && _spot != (_item, _sel)) { _overlay.Children.Remove(_ghost); _ghost = null; }
        if (_ghost == null) Preview.ImagePath = _inline != null && _inlineBg != null && _spot == (_item, _sel) ? _inlineBg : _slides[_sel].Image;
        // GO: màn chiếu theo slide đang chọn. EDIT: giữ nguyên slide cuối cùng đã chiếu, dù đổi slide, đổi bài hay nạp lại file.
        if (_go || _liveSlide == null)
        {
            _liveSlide = _slides[_sel];
            _liveInfo = Loc.TF("Slide {0}/{1} · {2}", _sel + 1, _slides.Length, Loc.T(name)) + (IsRefrain(_item, _sel) ? Loc.T(" · ĐK") : "");
        }
        LiveInfo.Text = _liveInfo;
        Live.Text = Loc.T(_liveSlide.Text);
        Live.ImagePath = _liveSlide.Image;
        LiveBadge.Classes.Set("go", _go);
        LiveBadge.Classes.Set("edit", !_go);
        string cover = ApplyCover();
        LiveBadgeText.Text = (_rehearsing ? Loc.T("★ TẬP DƯỢT · ") : "") + Loc.T(_go ? "●  ĐANG CHIẾU" : "ĐỨNG HÌNH · khán giả vẫn thấy slide này") + cover;
        for (int i = 0; i < _thumbs.Count; i++) _thumbs[i].Classes.Set("active", i == _sel);
        UpdateOutput();
        SaveResume();
        ScheduleAutoInline();   // EDIT: mở trang nào thì con trỏ nhấp nháy sẵn trong chữ trang đó

        // 2.9: slide kế tiếp và số slide; cuối bài thì hiện bài sau (ảnh slide đầu nếu bài sau đã gắn file)
        if (_sel + 1 < _slides.Length)
        {
            NextPreview.Text = Loc.T(_slides[_sel + 1].Label);
            NextPreview.ImagePath = _slides[_sel + 1].Image;
            NextInfo.Text = Loc.TF("Kế tiếp · slide {0}/{1}", _sel + 2, _slides.Length);
        }
        else if (_item + 1 < _parts.Length)
        {
            int ni = _item + 1;
            string nn = _deckName.TryGetValue(ni, out var dn) ? dn : _parts[ni];
            if (_deck.TryGetValue(ni, out var nd) && nd.Length > 0)
            {
                NextPreview.Text = Loc.T(nd[0].Label);
                NextPreview.ImagePath = nd[0].Image;
                NextInfo.Text = Loc.TF("Hết bài · Bài sau: {0} ({1} slide)", Loc.T(nn), nd.Length);
            }
            else
            {
                NextPreview.ImagePath = null;
                NextPreview.Text = Loc.T(nn);
                NextInfo.Text = Loc.TF("Hết bài · Bài sau: {0}", Loc.T(nn));
            }
        }
        else
        {
            NextPreview.ImagePath = null;
            NextPreview.Text = Loc.T("Hết lễ");
            NextInfo.Text = Loc.T("Hết bài · Hết lễ");
        }
    }

    void SetMode(bool go)
    {
        _go = go;
        if (go) EditCache.CancelWarm();   // đang chiếu: dừng việc chuẩn bị sẵn ô sửa để PowerPoint rảnh cho thao tác của người dùng
        if (go && _inline != null) CloseInline();   // vào GO: lưu và đóng ô sửa đang mở để phím chiếu không bị ô chữ nuốt
        if (_inline == null) _autoSpot = (-1, -1);   // đổi chế độ thì trang đang xem tự mở lại ô sửa (GO cũng có con trỏ chờ sẵn)
        if (go) _live = _sel;
        GoBtn.Classes.Set("goon", go);      // đang chiếu: đỏ
        GoBtn.Classes.Set("gooff", !go);    // đang EDIT: xanh lá
        EditBtn.Classes.Set("editon", !go);
        GoLabel.Text = Loc.T(go ? "GO · đang chiếu" : "GO · đưa bản mới lên");
        RefreshAll();
    }

    /// <summary>2.1: kiểm tra PowerPoint đã cài chưa; chưa thì hiện khung báo kèm cách xử lý.</summary>
    void CheckPowerPoint(bool announce)
    {
        var st = PowerPointService.Instance.Check();
        PptBanner.IsVisible = st.State != PptState.Installed;
        PptMsg.Text = st.Help;
        if (announce)
            MainWindow.Current?.Toast(st.State == PptState.Installed ? Loc.T("Đã thấy ") + st.Summary.Replace("PowerPoint: ", "") : Loc.T("Vẫn chưa thấy Microsoft PowerPoint"));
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
            Title = Loc.T("Chọn file PowerPoint"),
            AllowMultiple = false,
            FileTypeFilter = new[] { new FilePickerFileType("PowerPoint") { Patterns = new[] { "*.pptx", "*.ppt", "*.pptm", "*.ppsx" } } },
        });
        if (picked.Count == 0) return;
        string? path = picked[0].TryGetLocalPath();
        if (path == null) { MainWindow.Current?.Toast("Không lấy được đường dẫn file"); return; }

        SetMode(false);   // thêm file mới vào một phần lễ: mặc định EDIT bật, GO tắt (màn chiếu đứng hình tới khi bấm GO)
        if (await HandledAsFullMassAsync(path)) return;
        await LoadDeckAsync(path, 0);
    }

    /// <summary>File .ppt/.pps/.ppsx không sửa chữ được: chuyển một lần sang .pptx cạnh file gốc (xem DeckConvert).</summary>
    static Task<string> EnsurePptxAsync(string path) => DeckConvert.EnsurePptxAsync(path, (m, sec) => MainWindow.Current?.Toast(m, sec));

    /// <summary>Đọc lại file pptx (xuất ảnh từng slide) và thay vào bài đang chọn, giữ nguyên vị trí slide nếu còn.</summary>
    async Task LoadDeckAsync(string path, int slide)
    {
        var ppt = PowerPointService.Instance;
        OpenBtn.IsEnabled = false;
        MainWindow.Current?.Toast("Đang đọc file, vài giây...");
        try
        {
            path = await EnsurePptxAsync(path);   // .ppt/.pps cũ: chuyển thành .pptx cạnh file gốc để sửa chữ được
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
            _ = EditCache.WarmAsync(path, _deckIds[_item]);
            _deckStamp[_item] = stamp;
            SetRefrain(_item, path, r);
            _deckName[_item] = Path.GetFileNameWithoutExtension(path);
            _deckPath[_item] = path;
            _deck[_item] = r.Images.Select((img, i) => new SlideItem($"Slide {i + 1}", "", img)).ToArray();
            LoadItem(_item, slide);
            MainWindow.Current?.Toast(Loc.TF("Đã nạp {0} slide từ {1}", r.Images.Length, Path.GetFileName(path)));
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
                MainWindow.Current?.Toast(Loc.T("Không sao lưu được nên chưa lưu: ") + ex.Message);
                return;
            }
            // 13.3: đang sửa trên bản làm việc thì bảo PowerPoint lưu bản đó rồi chép đè file gốc
            string? work = WorkCopy.WorkPathFor(path);
            if (work != null)
            {
                var sv = await PowerPointService.Instance.SaveIfOpenAsync(work);
                if (!sv.Ok) { MainWindow.Current?.Toast(sv.Message); return; }
                var cm = await Task.Run(() => WorkCopy.Commit(path));
                if (!cm.Ok) { MainWindow.Current?.Toast(cm.Message, 15); return; }
                _edited.Add(_item);
                MainWindow.Current?.Toast(cm.Changed ? "Đã lưu đè file gốc, bản cũ được giữ lại (tối đa 3 bản)" : "Chưa có thay đổi nào để lưu");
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
            var item = new MenuItem { Header = Loc.T("Khôi phục: ") + BackupService.Describe(file) };
            item.Click += async (_, _) => await RestoreAsync(path, file);
            fly.Items.Add(item);
        }
        if (s is Control c) fly.ShowAt(c);
    }

    async Task RestoreAsync(string path, string backupFile)
    {
        try
        {
            WorkCopy.Discard(path);   // 13.3: khôi phục đè file gốc thì bỏ phiên sửa đang mở (PowerPoint nếu còn mở bản làm việc thì bản đó không còn chép về nữa)
            await Task.Run(() => BackupService.Restore(path, backupFile));
        }
        catch (IOException ex)
        {
            Logger.Error("Khôi phục lỗi (file đang bị khoá?)", ex);
            MainWindow.Current?.Toast(Loc.T("Không ghi đè được.") + FileLockInfo.Describe(path) + " " + Loc.T("Hãy đóng file trong chương trình đó rồi thử lại"), 12);
            return;
        }
        catch (Exception ex)
        {
            Logger.Error("Khôi phục lỗi", ex);
            MainWindow.Current?.Toast(Loc.T("Không khôi phục được: ") + ex.Message);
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
                MainWindow.Current?.Toast(Loc.T("Không sao lưu được nên chưa mở để sửa: ") + ex.Message);
                return;   // không sao lưu được thì không cho sửa đè
            }
            // 13.3: mở BẢN LÀM VIỆC, PowerPoint không giữ file gốc nên lưu đè không bị vướng
            string target;
            try { target = await Task.Run(() => WorkCopy.Prepare(path)); }
            catch (Exception ex)
            {
                Logger.Error("Tạo bản làm việc lỗi", ex);
                MainWindow.Current?.Toast(Loc.T("Không tạo được bản làm việc để sửa: ") + ex.Message + FileLockInfo.Describe(path), 12);
                return;
            }
            var r = await ppt.OpenForEditAsync(target);
            if (!r.Ok) { MainWindow.Current?.Toast(r.Message); return; }
            _edited.Add(_item);
            SetMode(false);
            MainWindow.Current?.Toast("Đã sao lưu và mở PowerPoint. Sửa xong bấm Ctrl+S trong PowerPoint, rồi bấm Lưu hoặc GO trong SMass để lưu đè file gốc", 10);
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
    /// <summary>12.11c: phím bấm trên cửa sổ màn chiếu, xử lý như bấm ở màn điều khiển.</summary>
    void HandleForwardedKey(KeyEventArgs e) => OnKeys(this, e);

    TopLevel? _keyTop;

    void OnKeys(object? s, KeyEventArgs e)
    {
        if (!IsEffectivelyVisible) return;   // đang ở màn Thư viện/Cài đặt: phím không thuộc màn chiếu
        if (_inline != null)
        {
            // GO + ô sửa mới chỉ chờ (chưa gõ gì): phím chiếu vẫn điều khiển slide. Gõ chữ khác hoặc bấm chuột vào chữ thì thành sửa.
            if (_go && _inlineArmed && !_confirmEnd && IsGoShortcut(e)) { OnGoKeys(e); e.Handled = true; }
            return;   // còn lại: phím thuộc về ô chữ
        }
        if (e.Key == Key.F1 && !_confirmEnd && MainWindow.Current is { } owner) { e.Handled = true; new KeysDialog().ShowDialog(owner); return; }
        if (e.Key == Key.F5 && !_go && !_confirmEnd) { e.Handled = true; OnGo(this, new RoutedEventArgs()); return; }
        if (_confirmEnd)
        {
            // Hộp xác nhận đang mở: Esc = chiếu tiếp (tránh bấm đúp Esc lỡ tay là tắt); Enter/Space/Tab/←/→ để nút trong hộp tự xử lý; phím khác chặn
            if (e.Key == Key.Escape) { e.Handled = true; HideEndConfirm(); }
            else if (e.Key is not (Key.Enter or Key.Space or Key.Tab or Key.Left or Key.Right)) e.Handled = true;
            return;
        }
        var focusMgr = TopLevel.GetTopLevel(this)?.FocusManager;
        // Đang GO mà tiêu điểm còn nằm ở ô "Tên lễ" (hay là ô đầu tiên của app) thì bỏ tiêu điểm đi để phím vẫn chạy slide
        if (_go && focusMgr?.GetFocusedElement() is TextBox nb && ReferenceEquals(nb, OrderNameBox)) focusMgr.ClearFocus();
        if (focusMgr?.GetFocusedElement() is TextBox) return;   // đang gõ chữ chạy thì để yên
        if (_go) { OnGoKeys(e); return; }
        if (e.KeyModifiers != KeyModifiers.None) return;
        int? target = e.Key switch
        {
            Key.Right or Key.Down or Key.PageDown or Key.Space => _sel + 1,
            Key.Left or Key.Up or Key.PageUp => _sel - 1,
            Key.Home => 0,
            Key.End => _slides.Length - 1,
            _ => null,
        };
        if (target == null) return;
        e.Handled = true;
        if (target >= _slides.Length && e.Key != Key.End) { CrossPart(1); return; }
        if (target < 0) { CrossPart(-1); return; }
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
            GuideDialog.Mark(GuideDialog.StepStart);
            MainWindow.Current?.Toast(res.Note);
            AutoOpenOutput();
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
                warn += Loc.TF(" (Không thấy file {0}, vẫn chiếu bản đã nạp)", Path.GetFileName(path));
                continue;
            }

            // 1. Sao lưu rồi lưu trong PowerPoint. Lỗi thì dừng, không đưa lên màn chiếu.
            try { await Task.Run(() => BackupService.Backup(path)); }
            catch (Exception ex)
            {
                Logger.Error("Sao lưu trước khi GO lỗi", ex);
                MainWindow.Current?.Toast(Loc.T("Không sao lưu được nên chưa GO: ") + ex.Message);
                return (false, "");
            }
            var sv = await ppt.SaveIfOpenAsync(WorkCopy.WorkPathFor(path) ?? path);
            if (!sv.Ok) { MainWindow.Current?.Toast(sv.Message); return (false, ""); }
            var cm = await Task.Run(() => WorkCopy.Commit(path));   // 13.3: chép bản làm việc đè file gốc (nếu có phiên sửa)
            if (!cm.Ok) { MainWindow.Current?.Toast(cm.Message, 15); return (false, ""); }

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
                MainWindow.Current?.Toast(Loc.T("Không đọc được bản mới: ") + ex.Message);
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
            SetRefrain(it, path, r);
            _deck[it] = r.Images.Select((img, i) => new SlideItem($"Slide {i + 1}", "", img)).ToArray();
            reloaded = true;
        }

        if (!reloaded) return (true, Loc.T("GO: không có thay đổi mới, đang chiếu") + warn);

        if (spot != null)
        {
            LoadItem(_item, spot.Index);   // vẫn ở EDIT nên màn chiếu chưa đổi; OnGo sẽ SetMode(true)
            if (spot.Index < _thumbs.Count) _thumbs[spot.Index].BringIntoView();
            string where = $"slide {spot.Index + 1}/{_slides.Length}";
            return (true, (spot.Exact
                ? Loc.TF("GO: đã lưu, nạp bản mới, đang chiếu {0}", where)
                : Loc.TF("GO: slide {0} đã bị xóa, chuyển sang {1} (gần nhất)", oldSel + 1, where)) + warn);
        }
        return (true, Loc.T("GO: đã lưu và nạp bản mới") + warn);
    }

    /// <summary>Màn đen/trắng/hình giáo xứ theo 3 nút bên phải. Trả về chữ thêm vào nhãn ĐANG CHIẾU.</summary>
    OutputWindow? _out;
    readonly List<OutputWindow> _extra = new();   // các màn chiếu thêm khi Cài đặt bật từ 2 màn trở lên

    IEnumerable<OutputWindow> AllOutputs()
    {
        if (_out != null) yield return _out;
        foreach (var x in _extra.ToList()) yield return x;
    }

    /// <summary>Cài đặt đổi Bật/Tắt màn: đang chiếu thì đóng và mở lại theo danh sách mới.</summary>
    public void ReapplyOutputs()
    {
        if (_out == null || _out.OverControl || _rehearsing) return;
        _outputClosedByUser = false;
        _out.Close();
        DispatcherTimer.RunOnce(() => _ = OpenOutputAsync(false), TimeSpan.FromMilliseconds(300));
    }

    void UpdateOutput()
    {
        foreach (var o in AllOutputs())
            o.Update(_liveSlide?.Image, LiveCover.IsVisible ? LiveCover.Background : null, LiveCoverText.Text,
                _counting && BlackBtn.IsChecked != true && WhiteBtn.IsChecked != true && ParishBtn.IsChecked != true);
        if (!_rehearsing) ObsSlides.Show(LiveCover.IsVisible ? null : _liveSlide?.Image);   // tập dượt thì không đưa lên livestream
        if (!_rehearsing) SelfLive.Show(LiveCover.IsVisible ? null : _liveSlide?.Image);    // 9.3c: bộ phát tự động của app, cũng không phát lúc tập dượt
    }

    /// <summary>13.1: nút màn chiếu sáng lên (kiểu "active") khi đang bật, chú thích đổi theo trạng thái.</summary>
    void SetOutputBtn(bool on)
    {
        ServiceState.OutputOn = on;   // 10.2: màn chiếu bật = đang trong giờ lễ, không báo bản mới
        OutputBtn.Classes.Set("active", on);
        ToolTip.SetTip(OutputBtn, on ? Loc.T("Màn chiếu đang BẬT. Bấm để tắt màn chiếu trên màn hình thứ hai")
                                     : Loc.T("Màn chiếu đang TẮT. Bấm để bật màn chiếu trên màn hình thứ hai"));
    }

    /// <summary>Màn chiếu tự về màn hình: 1 màn thì mở cửa sổ ngay trên màn đó; từ 2 màn trở lên thì hỏi một lần (nhớ lựa chọn
    /// tới khi tắt app hoặc đổi cách cắm màn hình) rồi lần sau tự chiếu lên màn đã chọn. Bấm CHUỘT PHẢI vào nút màn chiếu để chọn lại.</summary>
    Avalonia.PixelRect? _pickedBounds;
    bool _outputClosedByUser;

    /// <summary>5.1: mở hoặc đóng màn chiếu.</summary>
    void OnToggleOutput(object? s, RoutedEventArgs e)
    {
        Logger.Info("Bấm nút Màn chiếu (bản MC3: 1 màn phủ kín, 2-3 màn hỏi và nhớ) · đang " + (_out != null ? "BẬT" : "TẮT"));
        if (_out != null) { _outputClosedByUser = true; _out.Close(); return; }
        _outputClosedByUser = false;
        _ = OpenOutputAsync(false);
    }

    /// <summary>Chuột phải vào nút màn chiếu: chọn lại màn hình.</summary>
    void OnOutputBtnRightClick(object? s, PointerReleasedEventArgs e)
    {
        if (e.InitialPressMouseButton != MouseButton.Right) return;
        _pickedBounds = null;
        if (_out != null) { _out.Close(); }
        _outputClosedByUser = false;
        _ = OpenOutputAsync(true);
    }

    /// <summary>Bấm GO mà màn chiếu chưa mở (và không phải do người dùng tự tắt) thì tự mở.</summary>
    void AutoOpenOutput()
    {
        if (_out == null && !_outputClosedByUser && !_rehearsing) _ = OpenOutputAsync(false);
    }

    async Task OpenOutputAsync(bool forcePick)
    {
        try { await OpenOutputCoreAsync(forcePick); }
        catch (Exception ex)
        {
            Logger.Error("Bật màn chiếu lỗi", ex);
            MainWindow.Current?.Toast(Loc.T("Không bật được màn chiếu: ") + ex.Message, 12);
        }
    }

    async Task OpenOutputCoreAsync(bool forcePick)
    {
        if (_rehearsing) { MainWindow.Current?.Toast("ĐANG TẬP DƯỢT: bấm Tập dượt lần nữa rồi mới bật màn chiếu"); return; }
        if (MainWindow.Current is not { } win) return;
        var here = win.Screens.ScreenFromPoint(win.Position) ?? win.Screens.Primary;
        var others = win.Screens.All.Where(x => here == null || x.Bounds != here.Bounds).ToList();
        Screen? other = null;
        string how;
        bool overControl = false;
        var more = new List<Screen>();   // màn thêm khi Cài đặt bật nhiều màn
        if (others.Count > 0 && !forcePick && ThemeService.Settings.OutputOn is { } cfg)
        {
            // đã chỉnh ở Cài đặt > Màn xuất: chiếu đúng các màn được Bật, không hỏi
            var chosen = others.Where(x => cfg.Contains(ScreenIdentify.Key(x))).ToList();
            if (chosen.Count == 0)
            {
                _outputClosedByUser = true;
                win.Toast(Loc.T("Chưa có màn nào được Bật. Vào Cài đặt > Màn xuất & Livestream để bật màn chiếu"), 10);
                return;
            }
            other = chosen[0];
            more = chosen.Skip(1).ToList();
            how = chosen.Count > 1 ? "theo Cài đặt: " + chosen.Count + " màn" : "theo Cài đặt";
            if (_out != null) return;
        }
        else if (others.Count == 0)
        {
            // 1 màn hình: phủ kín luôn màn này
            other = here ?? win.Screens.Primary;
            overControl = true;
            how = "1 màn hình: phủ kín màn này";
            if (other == null) { win.Toast("Không đọc được màn hình của máy, xem nhật ký lỗi", 10); Logger.Error("Màn chiếu: Screens rỗng"); return; }
        }
        else
        {
            // màn đã chọn trước đó mà còn cắm thì tự dùng
            if (!forcePick && _pickedBounds is { } pb) other = others.FirstOrDefault(x => x.Bounds == pb);
            if (other != null) how = "tự dùng màn đã chọn";
            else
            {
                _pickedBounds = null;
                try { other = await ScreenPickDialog.AskAsync(win, here ?? others[0], others); }
                catch (Exception ex) { Logger.Error("Hộp chọn màn hình lỗi", ex); other = null; }
                if (other == null) { _outputClosedByUser = true; return; }   // huỷ: GO sẽ không tự hỏi lại
                _pickedBounds = other.Bounds;
                how = "vừa chọn";
            }
            if (_out != null) return;   // trong lúc hộp mở có ai bật rồi (vd. từ điện thoại)
        }
        Logger.Info("Bật màn chiếu: " + string.Join(" | ", win.Screens.All.Select(x => $"{x.Bounds} x{x.Scaling}{(x.IsPrimary ? " chính" : "")}")) + " -> " + how + " " + other.Bounds);
        var w = new OutputWindow(other, overControl) { KeyForward = HandleForwardedKey, FocusBack = () => MainWindow.Current?.Activate() };   // 12.11c
        EventHandler closeWithApp = (_, _) => w.Close();
        win.Closed += closeWithApp;
        w.Closed += (_, _) => { win.Closed -= closeWithApp; _out = null; KeepAwake.Set(false); SetOutputBtn(false); };
        _out = w;
        foreach (var sc in more)
        {
            var x = new OutputWindow(sc, false) { KeyForward = HandleForwardedKey, FocusBack = () => MainWindow.Current?.Activate() };
            _extra.Add(x);
            w.Closed += (_, _) => { try { x.Close(); } catch { /* đã đóng */ } };
            x.Closed += (_, _) => _extra.Remove(x);
            x.Show();
        }
        w.Show();
        SetOutputBtn(true);
        KeepAwake.Set(true);
        if (!overControl) win.Toast("Đã bật màn chiếu. Nhớ bật \"Không làm phiền\" và tạm hoãn Windows Update trước giờ lễ. Chuột phải vào nút màn chiếu để chọn lại màn hình", 8);
        UpdateOutput();
        if (!overControl) win.Activate();
    }

    /// <summary>5.4: rút dây thì đóng màn chiếu, không để nó đè lên màn điều khiển.</summary>
    void CheckOutputScreen()
    {
        if (_out != null && !_out.OverControl && MainWindow.Current is { } win && win.Screens.ScreenCount < 2)
        {
            _out.Close();
            win.Toast("MẤT MÀN HÌNH THỨ HAI: đã đóng màn chiếu. Cắm lại rồi bấm Bật màn chiếu", 10);
        }
    }

    async void OnTicker(object? s, RoutedEventArgs e)
    {
        if (MainWindow.Current is not { } win) return;
        await TickerDialog.ShowAsync(win);
        foreach (var o in AllOutputs()) o.ApplyTicker();
    }

    bool _rehearsing;

    /// <summary>5.10: tập dượt trên máy điều khiển, không xuất ra tivi.</summary>
    void OnRehearse(object? s, RoutedEventArgs e)
    {
        _rehearsing = !_rehearsing;
        if (_rehearsing) _out?.Close();
        RefreshAll();
        MainWindow.Current?.Toast(_rehearsing ? "BẮT ĐẦU TẬP DƯỢT: tivi đã tắt" : "Đã thoát tập dượt. Nhớ bật lại màn chiếu", 6);
    }

    // 5.6: nhớ lễ và slide đang chiếu để mở lại khi app tắt đột ngột
    sealed record Resume(ServiceOrder Order, int Item, int Slide);
    ServiceOrder? _order;
    string _lastResume = "";
    static string ResumeFile => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "TrinhChieu", "resume.json");

    void SaveResume()
    {
        if (_order == null || _loadingOrder || _rehearsing || !_go || _item >= _order.Slots.Count) return;
        var json = System.Text.Json.JsonSerializer.Serialize(new Resume(_order, _item, _sel));
        if (json == _lastResume) return;
        try
        {
            File.WriteAllText(ResumeFile + ".tmp", json);
            File.Move(ResumeFile + ".tmp", ResumeFile, true);
            _lastResume = json;
        }
        catch (Exception ex) { Logger.Error("Không ghi được chỗ đang chiếu", ex); }
    }

    async void OnResume(object? s, RoutedEventArgs e)
    {
        try
        {
            if (!File.Exists(ResumeFile)) { MainWindow.Current?.Toast("Chưa có lễ nào chiếu dở"); return; }
            var r = System.Text.Json.JsonSerializer.Deserialize<Resume>(File.ReadAllText(ResumeFile));
            if (r == null) return;
            await LoadOrderAsync(r.Order);
            if (r.Item < _parts.Length) { LoadItem(r.Item, r.Slide); BuildOrder(); }
            MainWindow.Current?.Toast("Đã về đúng slide. Bấm GO để chiếu", 8);
        }
        catch (Exception ex) { Logger.Error("Mở lại lễ lỗi", ex); MainWindow.Current?.Toast(Loc.T("Không mở lại được: ") + ex.Message); }
    }

    async void OnPreCheck(object? s, RoutedEventArgs e)
    {
        try { if (MainWindow.Current is { } win) await PreCheckDialog.ShowAsync(win); }
        catch (Exception ex) { Logger.Error("Kiểm tra trước lễ lỗi", ex); }
    }

    string ApplyCover()
    {
        bool black = BlackBtn.IsChecked == true, white = WhiteBtn.IsChecked == true, parish = ParishBtn.IsChecked == true;
        bool counting = _counting && !(black || white || parish);
        LiveCover.IsVisible = black || white || parish || counting;
        IBrush fill = Brushes.Black;
        if (white) fill = Brushes.White;
        else if (parish) fill = ParishImage.Brush ?? new SolidColorBrush(Color.Parse("#1B1B2B"));
        LiveCover.Background = fill;
        LiveCoverText.Text = parish && ParishImage.Brush == null ? Loc.T("Hình giáo xứ") : "";
        if (counting)
        {
            LiveCover.Background = new SolidColorBrush(Color.Parse("#0B1020"));
            LiveCoverText.Text = _countNote + "\n" + CountText;
            return Loc.T(" · ĐẾM NGƯỢC");
        }
        return Loc.T(black ? " · MÀN ĐEN" : white ? " · MÀN TRẮNG" : parish ? " · HÌNH GIÁO XỨ" : "");
    }

    bool Covered => _counting || BlackBtn.IsChecked == true || WhiteBtn.IsChecked == true || ParishBtn.IsChecked == true;

    void ClearCover()
    {
        StopCountdown();
        BlackBtn.IsChecked = WhiteBtn.IsChecked = ParishBtn.IsChecked = false;
        RefreshAll();
    }

    /// <summary>Bấm lần nữa thì bật lại slide (như B, W của PowerPoint).</summary>
    void ToggleCover(ToggleButton tb)
    {
        bool on = tb.IsChecked != true;
        StopCountdown();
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
    void JumpSong(int step) => JumpToItem(_item + step);

    /// <summary>13.4: nhảy thẳng tới một bài trong thứ tự lễ (điện thoại chọn từ danh sách).</summary>
    void JumpToItem(int to)
    {
        if (to < 0 || to >= _parts.Length) return;
        if (_waiting) { _waiting = false; ClearCover(); }
        LoadItem(to, 0); BuildOrder();
    }

    void OnGoKeys(KeyEventArgs e)
    {
        var mod = e.KeyModifiers;
        // 12.11: Ctrl hoặc Shift + ←/→ nhảy cả bài
        if (mod is KeyModifiers.Control or KeyModifiers.Shift && e.Key is Key.Left or Key.Right)
        {
            e.Handled = true;
            JumpSong(e.Key == Key.Right ? 1 : -1);
            return;
        }
        if (mod == KeyModifiers.Control)
        {
            string? pen = e.Key switch { Key.P => Loc.T("Bút (Ctrl+P)"), Key.A => Loc.T("Mũi tên (Ctrl+A)"), Key.L => Loc.T("Con trỏ laser (Ctrl+L)"), _ => null };
            if (pen != null) { e.Handled = true; MainWindow.Current?.Toast(Loc.TF("{0}: cần nối vào slideshow PowerPoint, làm sau Giai đoạn 0.7", pen)); }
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
            MainWindow.Current?.Toast(Loc.TF("Đến slide {0}: bấm Enter", _num));
            return;
        }
        bool hasNum = _num.Length > 0 && DateTime.Now - _numTime <= TimeSpan.FromSeconds(3);
        if (e.Key != Key.Enter) _num = "";
        if (e.Key == Key.Enter && hasNum)
        {
            e.Handled = true;
            int n = int.Parse(_num);
            _num = "";
            if (n < 1 || n > _slides.Length) { MainWindow.Current?.Toast(Loc.TF("Không có slide {0} (bài này có {1} slide)", n, _slides.Length)); return; }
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
            if (Covered) { _waiting = false; ClearCover(); return; }   // đang màn đen/trắng: phím đầu tiên chỉ bật lại slide
            int t = _sel + (next ? 1 : -1);
            if (t >= _slides.Length)
            {
                // hết phần: sang thẳng phần kế, như một file PowerPoint dài liền mạch
                if (_item >= _firstExtra && _returnTo is { } spot) { _returnTo = null; LoadItem(spot.Item, spot.Slide); BuildOrder(); }
                else if (!CrossPart(1)) MainWindow.Current?.Toast("Đã hết lễ");
                return;
            }
            if (t < 0) { if (!CrossPart(-1)) MainWindow.Current?.Toast("Đang ở slide đầu của lễ"); return; }
            GoTo(t);
            GuideDialog.Mark(GuideDialog.StepTurn);
            return;
        }

        if (e.Key == RefrainKeys.Refrain) { e.Handled = true; BackToRefrain(); return; }

        switch (e.Key)
        {
            case Key.Home: e.Handled = true; if (Covered) ClearCover(); GoTo(0); break;
            case Key.End: e.Handled = true; if (Covered) ClearCover(); GoTo(_slides.Length - 1); break;
            case Key.B or Key.OemPeriod: e.Handled = true; ToggleCover(BlackBtn); break;
            case Key.W or Key.OemComma: e.Handled = true; ToggleCover(WhiteBtn); break;
            case Key.E: e.Handled = true; MainWindow.Current?.Toast("Xóa nét vẽ (E): cần nối vào slideshow PowerPoint, làm sau Giai đoạn 0.7"); break;
            case Key.Escape: e.Handled = true; ShowEndConfirm(); break;
        }
    }

    /// <summary>2.8: Esc khi GO không tắt ngay mà hỏi xác nhận. Nút "Chiếu tiếp" được chọn sẵn nên Enter/Space lỡ tay cũng không tắt.</summary>
    void ShowEndConfirm()
    {
        _num = "";
        _confirmEnd = true;
        EndConfirm.IsVisible = true;
        KeepBtn.Focus();
    }

    void HideEndConfirm()
    {
        _confirmEnd = false;
        EndConfirm.IsVisible = false;
        Focus();
    }

    void OnKeepShow(object? s, RoutedEventArgs e) => HideEndConfirm();

    /// <summary>Kết thúc chiếu: màn chiếu về hình giáo xứ, giữ nguyên vị trí slide. Phím Tới/Lui đầu tiên (hoặc bấm slide) chiếu lại.
    /// Màn xuất thật (tivi, livestream) làm ở Giai đoạn 5; hiện chỉ đổi ô "đang chiếu" trong app.</summary>
    void OnEndShow(object? s, RoutedEventArgs e)
    {
        HideEndConfirm();
        StopCountdown();
        GuideDialog.Mark(GuideDialog.StepStop);
        BlackBtn.IsChecked = WhiteBtn.IsChecked = false;
        ParishBtn.IsChecked = true;
        RefreshAll();
        MainWindow.Current?.Toast("Đã kết thúc chiếu: màn chiếu về hình giáo xứ. Bấm phím Tới để chiếu lại");
    }

    /// <summary>Slide thứ idx của bài item có phải điệp khúc không (bài mẫu dựa vào nhãn "Điệp khúc").</summary>
    bool IsRefrain(int item, int idx)
    {
        if (_refrain.TryGetValue(item, out var marks)) return idx >= 0 && idx < marks.Length && marks[idx];
        var sl = SlidesOf(item);
        return idx >= 0 && idx < sl.Length && sl[idx].Label == "Điệp khúc";
    }

    /// <summary>Tính lại cờ ĐK của bài sau khi nạp file: tự nhận từ chữ trong slide, rồi áp phần người dùng đã sửa tay (theo SlideID).</summary>
    void SetRefrain(int item, string path, DeckResult r)
    {
        var ids = r.SlideIds ?? Array.Empty<int>();
        var ov = RefrainStore.Overrides(path);
        var auto = new bool[r.Images.Length];
        var marks = new bool[r.Images.Length];
        for (int i = 0; i < marks.Length; i++)
        {
            auto[i] = r.Texts != null && i < r.Texts.Length && RefrainStore.LooksLikeRefrain(r.Texts[i]);
            marks[i] = i < ids.Length && ov.TryGetValue(ids[i], out var v) ? v : auto[i];
        }
        _refrain[item] = marks;
        _refrainAuto[item] = auto;
    }

    /// <summary>2.10: người dùng đánh dấu hoặc bỏ đánh dấu ĐK cho slide đang chọn; nhớ theo file và SlideID.</summary>
    void OnMarkRefrain(object? s, RoutedEventArgs e)
    {
        if (!_deckPath.TryGetValue(_item, out var path) || !_refrain.TryGetValue(_item, out var marks)
            || !_deckIds.TryGetValue(_item, out var ids) || _sel >= ids.Length)
        {
            MainWindow.Current?.Toast("Bài này chưa có file thật nên chưa đánh dấu ĐK được");
            return;
        }
        bool now = !marks[_sel];
        marks[_sel] = now;
        bool auto = _refrainAuto.TryGetValue(_item, out var a) && _sel < a.Length && a[_sel];
        RefrainStore.Set(path, ids[_sel], now, auto);
        RefreshAll();
        MainWindow.Current?.Toast(Loc.TF(now ? "Slide {0} là điệp khúc (ĐK)" : "Slide {0} không còn là điệp khúc", _sel + 1));
    }

    /// <summary>Về slide điệp khúc gần nhất đứng trước slide đang chọn (nút "Về điệp khúc" và phím D).</summary>
    void OnRefrain(object? s, RoutedEventArgs e) => BackToRefrain();

    void UpdateRefrainLabel() => RefrainLabel.Text = Loc.TF("Về điệp khúc ({0})", RefrainKeys.Refrain);

    void BackToRefrain()
    {
        if (IsRefrain(_item, _sel)) { MainWindow.Current?.Toast("Đang ở slide điệp khúc"); return; }
        for (int j = _sel - 1; j >= 0; j--)
            if (IsRefrain(_item, j)) { if (Covered) ClearCover(); GoTo(j); return; }
        MainWindow.Current?.Toast("Chưa có slide điệp khúc phía trước. Bấm \"Đánh dấu / bỏ ĐK\" để chọn");
    }

    void OnSettings(object? s, RoutedEventArgs e) => MainWindow.Current?.Navigate("set");
    void OnLibrary(object? s, RoutedEventArgs e) => MainWindow.Current?.Navigate("lib");

    void OnStub(object? s, RoutedEventArgs e)
    {
        if (s is not Button b) return;
        string name = (b.Content as Panel)?.Children.OfType<TextBlock>().FirstOrDefault()?.Text ?? b.Content?.ToString() ?? Loc.T("Nút");
        MainWindow.Current?.Toast(Loc.TF("{0}: sẽ làm ở {1}", name, b.Tag));
    }

    void OnToggle(object? s, RoutedEventArgs e)
    {
        if (s is ToggleButton tb && tb.Tag is string name)
            tb.Content = Loc.TF("{0}: {1}", Loc.T(name), Loc.T(tb.IsChecked == true ? "Bật" : "Tắt"));
    }

    void OnExclusive(object? s, RoutedEventArgs e)
    {
        if (s is not ToggleButton tb || tb.Parent is not Panel p) return;
        if (tb.IsChecked == true)
            foreach (var other in p.Children.OfType<ToggleButton>()) if (other != tb) other.IsChecked = false;
        StopCountdown();
        RefreshAll();   // 2.7: cập nhật màn đen/trắng trên màn chiếu
    }

    void OnRadio(object? s, RoutedEventArgs e)
    {
        if (s is not ToggleButton tb || tb.Parent is not Panel p) return;
        tb.IsChecked = true;
        foreach (var other in p.Children.OfType<ToggleButton>()) if (other != tb) other.IsChecked = false;
    }
}
