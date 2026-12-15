using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using TrinhChieu.Models;
using TrinhChieu.Services;

namespace TrinhChieu.Views;

/// <summary>12.5b: hộp "Nhập lễ": tìm bài, tích từng slide, lặp ĐK, đưa bản riêng vào phần lễ. Dựng bằng code.</summary>
public sealed class PickDialog : Window
{
    readonly TextBox _search = new() { Watermark = Loc.T("Tìm theo tên bài hoặc lời") };
    readonly CheckBox _samePart = new();
    readonly ListBox _songs = new();
    readonly StackPanel _slides = new() { Spacing = 4 };
    readonly CheckBox _repeat = new() { Content = Loc.T("Lặp ĐK sau mỗi câu") };
    readonly CheckBox _copy = new() { Content = Loc.T("Tạo bản riêng cho lễ này (để sửa mà không đổi thư viện)") };
    readonly TextBlock _note = new() { TextWrapping = TextWrapping.Wrap };
    readonly List<CheckBox> _ticks = new();
    readonly string _part;
    List<DeckPick.Slide> _deck = new();
    SongRow? _song;
    string _file = "";

    PickDialog(OrderSlot slot)
    {
        _part = slot.Part;
        Title = Loc.T("Nhập lễ · ") + Loc.T(slot.Part);
        Width = 900;
        Height = 640;
        MinWidth = 680;
        MinHeight = 460;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        _samePart.Content = Loc.TF("Chỉ bài thuộc phần \"{0}\"", _part);
        _samePart.IsVisible = SampleData.Parts.Contains(_part);
        _samePart.IsChecked = _samePart.IsVisible;

        var left = new Grid { RowDefinitions = new RowDefinitions("Auto,Auto,*"), Margin = new Thickness(0, 0, 12, 0) };
        _search.Margin = new Thickness(0, 0, 0, 8);
        Place(left, _search, 0);
        Place(left, _samePart, 1);
        Place(left, _songs, 2);

        var right = new Grid { RowDefinitions = new RowDefinitions("*,Auto,Auto,Auto") };
        Place(right, new ScrollViewer { Content = _slides }, 0);
        Place(right, _repeat, 1);
        Place(right, _copy, 2);
        Place(right, _note, 3);
        Grid.SetColumn(right, 1);

        var body = new Grid { ColumnDefinitions = new ColumnDefinitions("300,*") };
        body.Children.Add(left);
        body.Children.Add(right);

        var bar = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 10, 0, 0) };
        bar.Children.Add(Chip(Loc.T("Xoá khỏi thư viện"), RemoveSong));   // 12.5c
        bar.Children.Add(Chip(Loc.T("Huỷ"), () => Close(null)));
        bar.Children.Add(Chip(Loc.T("Thêm vào lễ"), Accept, true));

        var root = new Grid { RowDefinitions = new RowDefinitions("*,Auto"), Margin = new Thickness(16) };
        Place(root, body, 0);
        Place(root, bar, 1);
        Content = root;

        _search.TextChanged += (_, _) => Guard(FillSongs);
        _samePart.IsCheckedChanged += (_, _) => Guard(FillSongs);
        _repeat.IsCheckedChanged += (_, _) => Guard(Count);
        _songs.SelectionChanged += (_, _) =>
        {
            if (_songs.SelectedItem is ListBoxItem { Tag: SongRow s } && s.Id != _song?.Id) Guard(() => Open(s));
        };
        Guard(() =>
        {
            FillSongs();
            if (slot.SongId > 0 && LibraryDb.Instance.Get(slot.SongId) is { } current) Open(current);
        });
    }

    public static Task<SongBookDialog.Result?> AskAsync(Window owner, OrderSlot slot) => new PickDialog(slot).ShowDialog<SongBookDialog.Result?>(owner);

    static void Place(Grid g, Control c, int row) { Grid.SetRow(c, row); g.Children.Add(c); }

    static Button Chip(string text, Action click, bool active = false)
    {
        var b = new Button { Content = text };
        b.Classes.Add("chip");
        if (active) b.Classes.Add("active");
        b.Click += (_, _) => click();
        return b;
    }

    void Guard(Action a)
    {
        try { a(); }
        catch (Exception ex) { Logger.Error("Hộp Nhập lễ lỗi", ex); _note.Text = Loc.T("Không làm được: ") + ex.Message; }
    }

    /// <summary>12.5c: bỏ bài đang chọn khỏi thư viện (hỏi mã PIN nếu đã đặt). Không xoá file .pptx trên máy; lễ đã soạn không đổi.</summary>
    async void RemoveSong()
    {
        try
        {
            if (_song is not { } song) { _note.Text = Loc.T("Hãy chọn bài cần xoá khỏi thư viện."); return; }
            if (!await PinDialog.AllowAsync(this, Loc.TF("xoá bài \"{0}\" khỏi thư viện", song.Title))) return;
            LibraryDb.Instance.DeleteSong(song.Id);
            _song = null;
            _slides.Children.Clear();
            _deck = new();
            _ticks.Clear();
            FillSongs();
            _note.Text = Loc.T("Đã xoá bài khỏi thư viện. File PowerPoint trên máy và lễ đã soạn không đổi.");
        }
        catch (Exception ex) { Logger.Error("Không xoá được bài khỏi thư viện", ex); _note.Text = Loc.T("Không xoá được: ") + ex.Message; }
    }

    void FillSongs()
    {
        IEnumerable<SongRow> rows = TextUtil.Plain(_search.Text).Length > 0
            ? LibraryDb.Instance.Search(_search.Text!).Select(h => h.Song)
            : LibraryDb.Instance.List();
        if (_samePart.IsChecked == true) rows = rows.Where(s => s.Parts.Contains(_part));
        _songs.ItemsSource = rows.Take(300).Select(s => new ListBoxItem
        {
            Content = s.SungDates.Length > 0 ? Loc.TF("{0}  · đã hát {1} lần", s.Title, s.SungDates.Length) : s.Title,
            Tag = s,
        }).ToList();
    }

    void Open(SongRow song)
    {
        _song = song;
        _deck = new();
        _ticks.Clear();
        _slides.Children.Clear();
        _file = song.Files.Select(f => f.Path).FirstOrDefault(File.Exists) ?? "";
        if (_file.Length == 0) { _note.Text = Loc.T("File của bài này không còn trên máy."); return; }
        if (!DeckKind.IsOpenXml(_file))
        {
            _note.Text = Loc.T("File .ppt cũ không chọn từng câu được; sẽ đưa cả bài vào lễ.");
            return;
        }
        _deck = DeckPick.Read(_file);
        var marked = RefrainStore.Overrides(_file);
        _deck = _deck.Select(s => marked.TryGetValue(s.Id, out bool r) ? s with { Refrain = r } : s).ToList();
        foreach (var s in _deck)
        {
            var text = new TextBlock { Text = s.Text.Length > 0 ? s.Text : Loc.T("(slide không có chữ)"), TextWrapping = TextWrapping.Wrap, MaxWidth = 500 };
            if (s.Refrain) { text.Foreground = Brushes.Goldenrod; text.FontWeight = FontWeight.Bold; }
            var tick = new CheckBox { Content = text, IsChecked = true };
            tick.IsCheckedChanged += (_, _) => Guard(Count);
            _ticks.Add(tick);
            _slides.Children.Add(tick);
        }
        Count();
    }

    List<int> Order() => DeckPick.Arrange(_deck, _deck.Where(s => _ticks[s.Index].IsChecked == true).Select(s => s.Index).ToHashSet(), _repeat.IsChecked == true);

    void Count()
    {
        if (_deck.Count > 0) _note.Text = Loc.TF("Sẽ thêm {0} trang", Order().Count) + (_deck.Any(s => s.Refrain) ? "" : Loc.T(" (bài không có slide ĐK)"));
    }

    void Accept() => Guard(() =>
    {
        if (_song is not { } song || _file.Length == 0) { _note.Text = Loc.T("Hãy chọn một bài còn file."); return; }
        string path = _file;
        if (_deck.Count > 0)
        {
            var order = Order();
            if (order.Count == 0) { _note.Text = Loc.T("Hãy tích ít nhất một slide."); return; }
            if (_copy.IsChecked == true || !order.SequenceEqual(_deck.Select(s => s.Index)))
            {
                Directory.CreateDirectory(OrderStore.Instance.TextDir);
                path = Path.Combine(OrderStore.Instance.TextDir, $"chon-{DateTime.Now:yyyyMMdd-HHmmss}-{Guid.NewGuid().ToString("N")[..6]}{Path.GetExtension(_file)}");
                var ids = DeckPick.Create(_file, order, path);
                // giữ các dấu ĐK đánh tay sang bản mới
                for (int i = 0; i < ids.Count; i++)
                    RefrainStore.Set(path, ids[i], _deck[order[i]].Refrain, RefrainStore.LooksLikeRefrain(_deck[order[i]].Text));
            }
        }
        Close(new SongBookDialog.Result(song.Id, song.Title, path));
    });
}
