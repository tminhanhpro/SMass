using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using TrinhChieu.Services;

namespace TrinhChieu.Views;

/// <summary>12.18: hướng dẫn nhanh. Cửa sổ nhỏ không chặn app, người dùng tự tích bước đã làm; nhớ tiến độ trên máy.</summary>
public sealed class GuideDialog : Window
{
    static readonly (string Title, string How, string Page, string Target)[] Steps =
    {
        ("Chọn loại buổi", "Ở màn Thư viện, phần soạn lễ: chọn mẫu Chúa nhật, Lễ cưới hoặc An táng.", "lib", "OrderTemplates"),
        ("Chọn ngày lễ", "Bấm ô \"Chọn ngày lễ\"; app hiện tên ngày phụng vụ và lọc đúng mùa.", "lib", "MassDay"),
        ("Mở thư viện bài hát", "Bấm \"Thư viện\" ở cuối thanh bên. Gõ tên hoặc lời để tìm, không cần dấu.", "show", "LibraryBtn"),
        ("Thêm bài vào Nhập lễ", "Kéo thẻ bài vào ô, hoặc bấm \"Chọn câu\" trên ô để lấy từng câu và lặp ĐK.", "lib", "Slots"),
        ("Thêm kinh", "Bấm \"Kinh\" trên ô cần thêm, chọn kinh rồi bấm \"Thêm vào lễ\".", "lib", "Slots"),
        ("Sửa chữ ngay trên trang", "Ở màn chiếu, nhấn đúp vào chữ trên khung xem trước. App tự lưu.", "show", "Preview"),
        ("Đổi giao diện chiếu", "Bấm \"Giao diện chiếu\" để chọn màu và font. Áp cho slide tạo sau đó.", "lib", "StyleBtn"),
        ("Bắt đầu chiếu", "Bấm \"▶ Đưa lên màn chiếu\", bật màn chiếu rồi bấm GO.", "show", "GoBtn"),
        ("Chuyển trang khi chiếu", "Dùng phím → và ←. Bấm F1 để xem đủ phím tắt.", "show", "ThumbList"),
        ("Dừng chiếu", "Bấm Esc rồi xác nhận.", "show", "GoBtn"),
    };

    static string FilePath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "TrinhChieu", "huong-dan.txt");
    static GuideDialog? _open;

    /// <summary>Số thứ tự các bước, để nơi khác gọi <see cref="Mark"/> khi người dùng làm đúng.</summary>
    public const int StepType = 0, StepDate = 1, StepLibrary = 2, StepAddSong = 3, StepAddPrayer = 4,
        StepEditText = 5, StepStyle = 6, StepStart = 7, StepTurn = 8, StepStop = 9;

    static readonly HashSet<int> _done = new();
    static bool _loaded;
    readonly List<CheckBox> _ticks = new();
    readonly ProgressBar _bar = new() { Minimum = 0, Maximum = Steps.Length };
    readonly TextBlock _count = new() { FontWeight = FontWeight.Bold };

    static void Load()
    {
        if (_loaded) return;
        _loaded = true;
        try
        {
            if (File.Exists(FilePath))
                foreach (var part in File.ReadAllText(FilePath).Split(','))
                    if (int.TryParse(part, out int n) && n >= 0 && n < Steps.Length) _done.Add(n);
        }
        catch (Exception ex) { Logger.Error("Không đọc được tiến độ hướng dẫn", ex); }
    }

    /// <summary>12.18: tự tích bước khi người dùng làm đúng việc đó. Gọi nhiều lần vô hại; không bao giờ ném lỗi.</summary>
    public static void Mark(int step)
    {
        try
        {
            Load();
            if (step < 0 || step >= Steps.Length || !_done.Add(step)) return;
            Save();
            _open?.Sync();
        }
        catch (Exception ex) { Logger.Error("Không tự tích được bước hướng dẫn", ex); }
    }

    GuideDialog()
    {
        Title = Loc.T("Hướng dẫn nhanh");
        Width = 460;
        Height = 560;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Load();

        var list = new StackPanel { Spacing = 10 };
        for (int i = 0; i < Steps.Length; i++)
        {
            int idx = i;
            var text = new StackPanel { Spacing = 2 };
            text.Children.Add(new TextBlock { Text = $"{i + 1}. {Loc.T(Steps[i].Title)}", FontWeight = FontWeight.SemiBold, TextWrapping = TextWrapping.Wrap });
            text.Children.Add(new TextBlock { Text = Loc.T(Steps[i].How), TextWrapping = TextWrapping.Wrap, MaxWidth = 300, Opacity = 0.8 });
            var tick = new CheckBox { Content = text, IsChecked = _done.Contains(i), HorizontalAlignment = HorizontalAlignment.Stretch };
            tick.IsCheckedChanged += (_, _) =>
            {
                if (_syncing) return;
                if (tick.IsChecked == true) _done.Add(idx); else _done.Remove(idx);
                Progress();
                Save();
            };
            _ticks.Add(tick);
            // 12.18c: "Chỉ chỗ" chuyển sang đúng màn và nháy nút cần bấm
            var point = new Button { Content = Loc.T("Chỉ chỗ"), VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(8, 0, 0, 0) };
            ToolTip.SetTip(point, Loc.T("Chuyển sang đúng màn hình và làm nút cần bấm nhấp nháy"));
            string page = Steps[i].Page, target = Steps[i].Target;
            point.Click += (_, _) => MainWindow.Current?.PointAt(page, target);
            var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
            Grid.SetColumn(point, 1);
            row.Children.Add(tick);
            row.Children.Add(point);
            list.Children.Add(row);
        }

        var root = new Grid { RowDefinitions = new RowDefinitions("Auto,Auto,Auto,*"), Margin = new Thickness(16) };
        _bar.Margin = new Thickness(0, 6, 0, 8);
        // 12.18d: bài tập mẫu để tập các bước 3 đến 6
        var sample = new Button { Content = Loc.T("Tạo bài tập mẫu \"Hát Lên Mừng Chúa\""), Margin = new Thickness(0, 0, 0, 12) };
        ToolTip.SetTip(sample, Loc.T("Thêm một bài hát ngắn vào thư viện để tập thêm bài vào lễ, chọn câu và sửa chữ"));
        sample.Click += async (_, _) =>
        {
            try
            {
                sample.IsEnabled = false;
                var r = await Task.Run(GuideSample.Ensure);
                MainWindow.Current?.Toast(r.AddedToLibrary
                    ? Loc.T("Đã thêm bài tập mẫu vào thư viện. Ở màn Thư viện gõ \"Hat Len\" vào ô tìm để thấy bài.")
                    : Loc.T("Bài tập mẫu đã có trong thư viện. Ở màn Thư viện gõ \"Hat Len\" vào ô tìm."), 8);
            }
            catch (Exception ex) { Logger.Error("Không tạo được bài tập mẫu", ex); MainWindow.Current?.Toast(Loc.T("Không tạo được bài tập mẫu: ") + ex.Message, 8); }
            finally { sample.IsEnabled = true; }
        };
        var scroll = new ScrollViewer { Content = list };
        Grid.SetRow(_bar, 1);
        Grid.SetRow(sample, 2);
        Grid.SetRow(scroll, 3);
        root.Children.Add(_count);
        root.Children.Add(_bar);
        root.Children.Add(sample);
        root.Children.Add(scroll);
        Content = root;
        Progress();
        Closed += (_, _) => _open = null;
    }

    /// <summary>Chỉ mở một cửa sổ; đang mở thì đưa lên trước.</summary>
    public static void Open(Window owner)
    {
        if (_open != null) { _open.Activate(); return; }
        _open = new GuideDialog();
        _open.Show(owner);
    }

    bool _syncing;

    /// <summary>Cập nhật các ô tích khi bước được tự tích lúc cửa sổ đang mở.</summary>
    void Sync()
    {
        _syncing = true;
        try { for (int i = 0; i < _ticks.Count; i++) _ticks[i].IsChecked = _done.Contains(i); }
        finally { _syncing = false; }
        Progress();
    }

    void Progress()
    {
        _bar.Value = _done.Count;
        _count.Text = Loc.TF("Bắt đầu nhanh {0}/{1}", _done.Count, Steps.Length);
    }

    static void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllText(FilePath, string.Join(',', _done.OrderBy(x => x)));
        }
        catch (Exception ex) { Logger.Error("Không lưu được tiến độ hướng dẫn", ex); }
    }
}
