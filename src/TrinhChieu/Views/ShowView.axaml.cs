using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Markup.Xaml;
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
    readonly List<Button> _thumbs = new();
    // Bài nào đã gắn file pptx thật (bước 2.2): thay slide mẫu bằng ảnh slide xuất từ PowerPoint
    readonly Dictionary<int, SlideItem[]> _deck = new();
    readonly Dictionary<int, string> _deckName = new();
    readonly Dictionary<int, string> _deckDir = new();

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
        _live = _sel;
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
        PreviewTitle.Text = $"XEM TRƯỚC · {name.ToUpperInvariant()} · SLIDE {_sel + 1}/{_slides.Length}";
        Preview.Text = _slides[_sel].Text;
        Preview.ImagePath = _slides[_sel].Image;
        Live.Text = _slides[_live].Text;
        Live.ImagePath = _slides[_live].Image;
        for (int i = 0; i < _thumbs.Count; i++) _thumbs[i].Classes.Set("active", i == _sel);

        if (_live + 1 < _slides.Length)
        {
            NextPreview.Text = _slides[_live + 1].Label;
            NextPreview.ImagePath = _slides[_live + 1].Image;
            NextInfo.Text = $"Kế tiếp · slide {_live + 2}/{_slides.Length}";
        }
        else if (_item + 1 < SampleData.Order.Length)
        {
            NextPreview.ImagePath = null;
            NextPreview.Text = SampleData.Order[_item + 1];
            NextInfo.Text = $"Bài sau · {SampleData.Order[_item + 1]}";
        }
        else
        {
            NextPreview.ImagePath = null;
            NextPreview.Text = "Hết lễ";
            NextInfo.Text = "Hết lễ";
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

        OpenBtn.IsEnabled = false;
        MainWindow.Current?.Toast("Đang đọc file, vài giây...");
        try
        {
            string dir = Path.Combine(Path.GetTempPath(), "SMass", "slides", Guid.NewGuid().ToString("N"));
            var r = await ppt.ExportSlidesAsync(path, dir);
            if (!r.Ok || r.Images.Length == 0)
            {
                MainWindow.Current?.Toast(r.Ok ? "File không có slide nào" : r.Message);
                return;
            }
            if (_deckDir.TryGetValue(_item, out var old)) TryDelete(old);
            _deckDir[_item] = dir;
            _deckName[_item] = Path.GetFileNameWithoutExtension(path);
            _deck[_item] = r.Images.Select((img, i) => new SlideItem($"Slide {i + 1}", "", img)).ToArray();
            LoadItem(_item, 0);
            MainWindow.Current?.Toast($"Đã nạp {r.Images.Length} slide từ {Path.GetFileName(path)}");
        }
        catch (Exception ex)
        {
            Logger.Error("Mở file pptx lỗi", ex);
            MainWindow.Current?.Toast("Không mở được file");
        }
        finally { OpenBtn.IsEnabled = true; }
    }

    static void TryDelete(string dir)
    {
        try { if (Directory.Exists(dir)) Directory.Delete(dir, true); } catch { /* dọn bộ nhớ đệm, lỗi cũng không sao */ }
    }

    void OnPptRecheck(object? s, RoutedEventArgs e) => CheckPowerPoint(true);

    void OnEdit(object? s, RoutedEventArgs e) => SetMode(false);
    void OnGo(object? s, RoutedEventArgs e) => SetMode(true);

    void OnRefrain(object? s, RoutedEventArgs e)
    {
        for (int j = _live; j >= 0; j--)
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
    }

    void OnRadio(object? s, RoutedEventArgs e)
    {
        if (s is not ToggleButton tb || tb.Parent is not Panel p) return;
        tb.IsChecked = true;
        foreach (var other in p.Children.OfType<ToggleButton>()) if (other != tb) other.IsChecked = false;
    }
}
