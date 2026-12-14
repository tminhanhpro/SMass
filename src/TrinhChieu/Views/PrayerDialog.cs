using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.VisualTree;
using TrinhChieu.Services;

namespace TrinhChieu.Views;

/// <summary>12.2b: thư viện Kinh (tìm, thêm, sửa, xoá, đưa vào phần lễ). Dựng bằng code.
/// slot = null thì chỉ quản lý. Đóng trả về (đường dẫn file, tên hiện ở ô lễ), hoặc null nếu không thêm vào lễ.</summary>
public sealed class PrayerDialog : Window
{
    const string AllBooks = "Tất cả sách";

    readonly TextBox _search = new() { Watermark = "Tìm theo tên hoặc lời (gõ không dấu được)" };
    readonly ComboBox _filter = new() { HorizontalAlignment = HorizontalAlignment.Stretch };
    readonly ListBox _list = new();
    readonly TextBox _title = new() { Watermark = "Tên kinh (để trống: lấy dòng đầu)" };
    readonly TextBox _book = new() { Watermark = "Sách (để trống: " + PrayerStore.DefaultBook + ")" };
    readonly TextBox _text = new() { AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, Watermark = "Lời kinh. Dòng trống là sang slide mới" };
    readonly TextBlock _note = new() { TextWrapping = TextWrapping.Wrap };
    readonly PrayerStore _store = PrayerStore.Instance;
    Prayer? _current;
    bool _filling;
    readonly OrderSlot? _slot;
    OrderSlot? _target;   // 12.2d: phần lễ được chọn ở ô "Thêm vào"
    readonly ComboBox _into = new() { MinWidth = 200 };
    readonly List<OrderSlot> _targets = new();
    // 12.2e: kéo kinh từ danh sách thả vào một sách để chuyển
    const string DragFormat = "smass-prayer-id";
    readonly WrapPanel _bookDrop = new();
    PointerPressedEventArgs? _dragStart;
    Point _dragFrom;

    PrayerDialog(OrderSlot? slot, IReadOnlyList<OrderSlot>? targets = null)
    {
        _slot = slot;
        _target = slot;
        if (slot != null && targets != null) _targets.AddRange(targets);
        Title = slot == null ? "Thư viện Kinh" : "Thư viện Kinh · " + slot.Part;
        Width = 880;
        Height = 600;
        MinWidth = 640;
        MinHeight = 420;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        var left = new Grid { RowDefinitions = new RowDefinitions("Auto,Auto,*,Auto"), Margin = new Thickness(0, 0, 12, 0) };
        _search.Margin = _filter.Margin = _title.Margin = _book.Margin = new Thickness(0, 0, 0, 8);
        Place(left, _search, 0);
        Place(left, _filter, 1);
        Place(left, _list, 2);
        var dropBox = new StackPanel { Spacing = 4, Margin = new Thickness(0, 8, 0, 0) };
        dropBox.Children.Add(new TextBlock { Text = "Kéo một kinh thả vào tên sách để chuyển sách:", Classes = { "muted" }, TextWrapping = TextWrapping.Wrap });
        dropBox.Children.Add(_bookDrop);
        Place(left, dropBox, 3);

        var right = new Grid { RowDefinitions = new RowDefinitions("Auto,Auto,*,Auto") };
        Place(right, _title, 0);
        Place(right, _book, 1);
        Place(right, _text, 2);
        Place(right, _note, 3);
        Grid.SetColumn(right, 1);

        var body = new Grid { ColumnDefinitions = new ColumnDefinitions("280,*") };
        body.Children.Add(left);
        body.Children.Add(right);

        var bar = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 10, 0, 0) };
        bar.Children.Add(Chip("Kinh mới", () => { _list.SelectedItem = null; LoadPrayer(null); _title.Focus(); }));
        bar.Children.Add(Chip("Xoá", Remove));
        bar.Children.Add(Chip("Lưu", () => Save()));
        if (slot != null && _targets.Count > 1)
        {
            // 12.2d: ô "Thêm vào" chỉ liệt kê các phần loại Kinh / chữ của lễ
            _into.ItemsSource = _targets.Select(t => t.Part + (t.Empty ? "" : " (thay bài đang có)")).ToList();
            _into.SelectedIndex = Math.Max(0, _targets.IndexOf(slot));
            _into.SelectionChanged += (_, _) => { if (_into.SelectedIndex >= 0) _target = _targets[_into.SelectedIndex]; };
            bar.Children.Add(new TextBlock { Text = "Thêm vào:", VerticalAlignment = VerticalAlignment.Center });
            bar.Children.Add(_into);
        }
        if (slot != null) bar.Children.Add(Chip("Thêm vào lễ", AddToMass, true));
        bar.Children.Add(Chip("Đóng", () => Close(null)));

        // 12.2c: thu gọn cột danh sách để soạn lời rộng hơn
        var collapse = Chip("◀ Thu gọn danh sách", () => { });
        collapse.Click += (_, _) =>
        {
            bool hide = left.IsVisible;
            left.IsVisible = !hide;
            body.ColumnDefinitions[0].Width = hide ? new GridLength(0) : new GridLength(280);
            collapse.Content = hide ? "▶ Hiện danh sách" : "◀ Thu gọn danh sách";
        };
        bar.Children.Insert(0, collapse);

        var root = new Grid { RowDefinitions = new RowDefinitions("*,Auto"), Margin = new Thickness(16) };
        Place(root, body, 0);
        Place(root, bar, 1);
        Content = root;

        _search.TextChanged += (_, _) => Fill();
        _filter.SelectionChanged += (_, _) => { if (!_filling) Fill(); };
        _list.SelectionChanged += (_, _) =>
        {
            if (!_filling && _list.SelectedItem is ListBoxItem { Tag: Prayer p }) LoadPrayer(p);
        };
        // 12.2c: nhấp đúp để thêm vào lễ (khi mở từ một phần lễ); chuột phải: thêm vào lễ, sửa, chuyển sách, xoá
        _list.DoubleTapped += (_, _) => { if (_slot != null && _current != null) AddToMass(); };
        MenuItem Item(string header, Action run, bool enabled = true)
        {
            var m = new MenuItem { Header = header, IsEnabled = enabled };
            m.Click += (_, _) => run();
            return m;
        }
        var menu = new ContextMenu();
        menu.Opening += (_, e) =>
        {
            bool has = _current != null;
            menu.ItemsSource = new Control[]
            {
                Item("Thêm vào lễ", AddToMass, _slot != null && has),
                Item("Sửa lời", () => _text.Focus(), has),
                Item("Chuyển sang sách khác…", () => { _book.Focus(); _book.SelectAll(); _note.Text = "Gõ tên sách mới rồi bấm Lưu."; }, has),
                new Separator(),
                Item("Xoá", Remove, has),
            };
        };
        _list.ContextMenu = menu;
        _list.AddHandler(InputElement.PointerPressedEvent, (_, e) =>
        {
            _dragStart = null;
            if (e.GetCurrentPoint(_list).Properties.IsLeftButtonPressed && e.Source is Control c
                && c.FindAncestorOfType<ListBoxItem>(true) is { Tag: Prayer })
            { _dragStart = e; _dragFrom = e.GetPosition(_list); }
        }, handledEventsToo: true);
        _list.AddHandler(InputElement.PointerReleasedEvent, (_, _) => _dragStart = null, handledEventsToo: true);
        _list.AddHandler(InputElement.PointerMovedEvent, async (_, e) =>
        {
            if (_dragStart is not { } start || !e.GetCurrentPoint(_list).Properties.IsLeftButtonPressed) return;
            var d = e.GetPosition(_list) - _dragFrom;
            if (Math.Abs(d.X) + Math.Abs(d.Y) < 10) return;
            _dragStart = null;
            if (start.Source is not Control c || c.FindAncestorOfType<ListBoxItem>(true) is not { Tag: Prayer p }) return;
            var data = new DataObject();
            data.Set(DragFormat, p.Id);
            try { await DragDrop.DoDragDrop(start, data, DragDropEffects.Move); }
            catch (Exception ex) { Logger.Error("Kéo kinh lỗi", ex); }
        }, handledEventsToo: true);
        Guard(() => { Books(); Fill(); });
    }

    public static Task<TextSlideDialog.Result?> AskAsync(Window owner, OrderSlot? slot) => new PrayerDialog(slot).ShowDialog<TextSlideDialog.Result?>(owner);

    /// <summary>12.2d: như AskAsync nhưng cho chọn phần lễ đích trong số <paramref name="targets"/>; trả về kinh và phần lễ được chọn.</summary>
    public static async Task<(TextSlideDialog.Result Made, OrderSlot Target)?> AskWithTargetAsync(Window owner, OrderSlot slot, IReadOnlyList<OrderSlot> targets)
    {
        var d = new PrayerDialog(slot, targets);
        var made = await d.ShowDialog<TextSlideDialog.Result?>(owner);
        return made == null ? null : (made, d._target ?? slot);
    }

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
        catch (Exception ex) { Logger.Error("Thư viện Kinh lỗi", ex); _note.Text = "Không làm được: " + ex.Message; }
    }

    void Books()
    {
        _filling = true;
        string chosen = _filter.SelectedItem as string ?? AllBooks;
        var items = _store.Books.Prepend(AllBooks).ToList();
        _filter.ItemsSource = items;
        _filter.SelectedItem = items.Contains(chosen) ? chosen : AllBooks;
        _filling = false;
        BuildBookDrop();
    }

    /// <summary>12.2e: mỗi sách là một nút nhận kinh được kéo thả vào.</summary>
    void BuildBookDrop()
    {
        _bookDrop.Children.Clear();
        foreach (var book in _store.Books)
        {
            var b = new Button { Content = book, Margin = new Thickness(0, 0, 6, 6) };
            b.Classes.Add("chip");
            ToolTip.SetTip(b, "Thả kinh vào đây để chuyển sang sách \"" + book + "\"");
            DragDrop.SetAllowDrop(b, true);
            b.AddHandler(DragDrop.DragOverEvent, (_, e) =>
                e.DragEffects = e.Data.Contains(DragFormat) ? DragDropEffects.Move : DragDropEffects.None);
            string target = book;
            b.AddHandler(DragDrop.DropEvent, (_, e) =>
            {
                if (e.Data.Get(DragFormat) is string id) MoveTo(id, target);
                e.Handled = true;
            });
            _bookDrop.Children.Add(b);
        }
    }

    void MoveTo(string id, string book) => Guard(() =>
    {
        var p = _store.Search(null, null).FirstOrDefault(x => x.Id == id);
        if (p == null) { _note.Text = "Không thấy kinh vừa kéo."; return; }
        if (string.Equals(p.Book, book, StringComparison.OrdinalIgnoreCase)) { _note.Text = $"\"{p.Title}\" đã ở sách \"{book}\"."; return; }
        var moved = _store.Save(p.Id, book, p.Title, p.Text);
        if (_current?.Id == p.Id) LoadPrayer(moved);
        Books();
        Fill();
        _note.Text = $"Đã chuyển \"{p.Title}\" sang sách \"{book}\".";
    });

    void Fill() => Guard(() =>
    {
        _filling = true;
        string? book = _filter.SelectedItem as string;
        var items = _store.Search(_search.Text, book == AllBooks ? null : book)
            .Select(p => new ListBoxItem { Content = p.Title, Tag = p }).ToList();
        _list.ItemsSource = items;
        _list.SelectedItem = items.FirstOrDefault(i => ((Prayer)i.Tag!).Id == _current?.Id);
        _filling = false;
    });

    void LoadPrayer(Prayer? p)
    {
        _current = p;
        _title.Text = p?.Title ?? "";
        _book.Text = p?.Book ?? (_filter.SelectedItem as string is { } b && b != AllBooks ? b : "");
        _text.Text = p?.Text ?? "";
        _note.Text = "";
    }

    bool Save()
    {
        bool ok = false;
        Guard(() =>
        {
            _current = _store.Save(_current?.Id, _book.Text, _title.Text, _text.Text);
            _title.Text = _current.Title;
            _book.Text = _current.Book;
            Books();
            Fill();
            _note.Text = "Đã lưu vào thư viện Kinh.";
            ok = true;
        });
        return ok;
    }

    async void Remove()
    {
        try
        {
            if (_current is not { } p) { _note.Text = "Hãy chọn kinh cần xoá."; return; }
            if (!await PinDialog.AllowAsync(this, $"xoá kinh \"{p.Title}\"")) return;
            _store.Delete(p.Id);
            LoadPrayer(null);
            Books();
            Fill();
            _note.Text = "Đã xoá. Lễ đã soạn trước đó không đổi.";
        }
        catch (Exception ex) { Logger.Error("Không xoá được kinh", ex); _note.Text = "Không xoá được: " + ex.Message; }
    }

    /// <summary>Đưa đúng chữ đang hiện vào lễ (kể cả chưa bấm Lưu, thư viện không đổi).</summary>
    void AddToMass() => Guard(() =>
    {
        var src = new TextSlides.Source("Kinh đọc", (_title.Text ?? "").Trim(), _text.Text ?? "");
        var slides = TextSlides.Split(src.Text, src.Template, src.Title);
        if (slides.Count == 0) { _note.Text = "Hãy chọn hoặc gõ một kinh."; return; }
        string path = TextSlides.Create(OrderStore.Instance.TextDir, src, slides);
        Close(new TextSlideDialog.Result(path, TextSlides.NameOf(src)));
    });
}
