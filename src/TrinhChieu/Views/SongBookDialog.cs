using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using TrinhChieu.Services;

namespace TrinhChieu.Views;

/// <summary>12.3b: sách hát. Tìm theo tên bài, lời, tên sách; thêm/bỏ bài, đưa vào lễ, xuất sách ra thư mục. Dựng bằng code.
/// slot = null thì chỉ quản lý. Đóng trả về bài đã chọn cho phần lễ, hoặc null.</summary>
public sealed class SongBookDialog : Window
{
    public sealed record Result(long SongId, string Title, string Path);

    readonly TextBox _bookSearch = new() { Watermark = Loc.T("Tìm sách") };
    readonly ListBox _books = new();
    readonly TextBox _newBook = new() { Watermark = Loc.T("Tên sách mới") };
    readonly TextBox _search = new() { Watermark = Loc.T("Tìm theo tên bài hoặc lời") };
    readonly CheckBox _whole = new() { Content = Loc.T("Tìm trong cả thư viện (để thêm bài vào sách)") };
    readonly ListBox _songs = new();
    readonly TextBlock _note = new() { TextWrapping = TextWrapping.Wrap };
    readonly SongBookStore _store = SongBookStore.Instance;
    bool _filling;

    string? Book => (_books.SelectedItem as ListBoxItem)?.Tag as string;
    SongRow? Song => (_songs.SelectedItem as ListBoxItem)?.Tag as SongRow;

    SongBookDialog(OrderSlot? slot)
    {
        Title = slot == null ? Loc.T("Sách hát") : Loc.T("Sách hát") + " · " + Loc.T(slot.Part);
        Width = 1020;
        Height = 600;
        MinWidth = 900;
        MinHeight = 420;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        var left = new Grid { RowDefinitions = new RowDefinitions("Auto,*,Auto,Auto"), Margin = new Thickness(0, 0, 12, 0) };
        _bookSearch.Margin = _search.Margin = new Thickness(0, 0, 0, 8);
        _newBook.Margin = new Thickness(0, 8, 0, 8);
        var bookBar = Bar(Chip(Loc.T("Tạo sách"), Create), Chip(Loc.T("Xoá sách"), DeleteBook));
        Place(left, _bookSearch, 0);
        Place(left, _books, 1);
        Place(left, _newBook, 2);
        Place(left, bookBar, 3);

        var right = new Grid { RowDefinitions = new RowDefinitions("Auto,Auto,*,Auto") };
        Place(right, _search, 0);
        Place(right, _whole, 1);
        Place(right, _songs, 2);
        Place(right, _note, 3);
        Grid.SetColumn(right, 1);

        var body = new Grid { ColumnDefinitions = new ColumnDefinitions("260,*") };
        body.Children.Add(left);
        body.Children.Add(right);

        var bar = Bar(Chip(Loc.T("Bài mới…"), NewSong), Chip(Loc.T("Đổi tên bài"), RenameSong), Chip(Loc.T("Xoá bài khỏi thư viện"), DeleteSongAsync), Chip(Loc.T("Thêm vào sách"), AddSong), Chip(Loc.T("Bỏ khỏi sách"), RemoveSong), Chip(Loc.T("Xuất sách này"), Export));
        if (slot != null) bar.Children.Add(Chip(Loc.T("Thêm vào lễ"), AddToMass, true));
        bar.Children.Add(Chip(Loc.T("Đóng"), () => Close(null)));
        bar.HorizontalAlignment = HorizontalAlignment.Right;
        bar.Margin = new Thickness(0, 10, 0, 0);

        var root = new Grid { RowDefinitions = new RowDefinitions("*,Auto"), Margin = new Thickness(16) };
        Place(root, body, 0);
        Place(root, bar, 1);
        Content = root;

        _bookSearch.TextChanged += (_, _) => Guard(FillBooks);
        _books.SelectionChanged += (_, _) => { if (!_filling) Guard(FillSongs); };
        _search.TextChanged += (_, _) => Guard(FillSongs);
        _whole.IsCheckedChanged += (_, _) => Guard(FillSongs);
        Guard(() => { FillBooks(); FillSongs(); });
    }

    public static Task<Result?> AskAsync(Window owner, OrderSlot? slot) => new SongBookDialog(slot).ShowDialog<Result?>(owner);

    static void Place(Grid g, Control c, int row) { Grid.SetRow(c, row); g.Children.Add(c); }

    static StackPanel Bar(params Control[] items)
    {
        var p = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        foreach (var c in items) p.Children.Add(c);
        return p;
    }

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
        catch (Exception ex) { Logger.Error("Sách hát lỗi", ex); _note.Text = Loc.T("Không làm được: ") + ex.Message; }
    }

    void FillBooks() => FillBooks(Book);

    void FillBooks(string? choose)
    {
        _filling = true;
        var items = _store.Names(_bookSearch.Text).Select(n => new ListBoxItem { Content = n, Tag = n }).ToList();
        _books.ItemsSource = items;
        _books.SelectedItem = items.FirstOrDefault(i => (string)i.Tag! == choose) ?? items.FirstOrDefault();
        _filling = false;
        FillSongs();
    }

    void FillSongs()
    {
        var inBook = Book is { } b ? _store.Songs(b).ToHashSet() : new HashSet<long>();
        string q = _search.Text ?? "";
        IEnumerable<SongRow> rows = TextUtil.Plain(q).Length > 0
            ? LibraryDb.Instance.Search(q).Select(h => h.Song)
            : LibraryDb.Instance.List();
        if (_whole.IsChecked != true) rows = rows.Where(s => inBook.Contains(s.Id));
        var list = rows.ToList();
        _songs.ItemsSource = list.Take(300)
            .Select(s => new ListBoxItem { Content = (_whole.IsChecked == true && inBook.Contains(s.Id) ? "✓ " : "") + s.Title, Tag = s }).ToList();
        _note.Text = Book == null ? Loc.T("Gõ tên rồi bấm \"Tạo sách\".")
            : list.Count > 300 ? Loc.T("Đang hiện 300 bài đầu, gõ thêm để lọc.")
            : list.Count == 0 ? Loc.T("Chưa có bài. Tích \"Tìm trong cả thư viện\" để thêm.") : Loc.TF("{0} bài", list.Count);
    }

    void Create() => Guard(() =>
    {
        string name = _store.Create(_newBook.Text);
        _newBook.Text = "";
        _bookSearch.Text = "";
        _whole.IsChecked = true;
        FillBooks(name);
    });

    async void DeleteBook()
    {
        try
        {
            if (Book is not { } b) return;
            if (!await PinDialog.AllowAsync(this, Loc.TF("xoá sách \"{0}\"", b))) return;
            _store.Delete(b);
            FillBooks(null);
        }
        catch (Exception ex) { Logger.Error("Không xoá được sách", ex); _note.Text = Loc.T("Không xoá được: ") + ex.Message; }
    }

    /// <summary>12.3c: tạo bài mới; có chọn sách thì thêm luôn vào sách đó.</summary>
    async void NewSong()
    {
        try
        {
            long id = await SongNewDialog.AskAsync(this);
            if (id == 0) return;
            string? book = Book;
            if (book != null) _store.Add(book, id);
            _whole.IsChecked = false;
            _search.Text = "";
            FillSongs();
            _note.Text = book != null ? Loc.TF("Đã tạo bài mới và thêm vào sách \"{0}\".", book) : Loc.T("Đã tạo bài mới trong thư viện (chưa có sách nào được chọn).");
        }
        catch (Exception ex) { Logger.Error("Tạo bài mới lỗi", ex); _note.Text = Loc.T("Không tạo được bài: ") + ex.Message; }
    }

    async void RenameSong()
    {
        try
        {
            if (Song is not { } s) { _note.Text = Loc.T("Hãy chọn một bài."); return; }
            var box = new TextBox { Text = s.Title, MinWidth = 340, Margin = new Thickness(0, 0, 0, 12) };
            var ok = new Button { Content = Loc.T("Đổi tên") };
            ok.Classes.Add("chip"); ok.Classes.Add("active");
            var no = new Button { Content = Loc.T("Huỷ") };
            no.Classes.Add("chip");
            var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right };
            row.Children.Add(no); row.Children.Add(ok);
            var col = new StackPanel { Margin = new Thickness(16) };
            col.Children.Add(box); col.Children.Add(row);
            var dlg = new Window { Title = Loc.T("Đổi tên bài"), SizeToContent = SizeToContent.WidthAndHeight, WindowStartupLocation = WindowStartupLocation.CenterOwner, Content = col };
            ok.Click += (_, _) => dlg.Close(box.Text);
            no.Click += (_, _) => dlg.Close(null);
            string? name = await dlg.ShowDialog<string?>(this);
            if (name == null || name.Trim().Length == 0 || name.Trim() == s.Title) return;
            LibraryDb.Instance.Rename(s.Id, name);
            FillSongs();
            _note.Text = Loc.TF("Đã đổi tên thành \"{0}\". File .pptx giữ nguyên tên cũ.", name.Trim());
        }
        catch (Exception ex) { Logger.Error("Đổi tên bài lỗi", ex); _note.Text = Loc.T("Không đổi được tên: ") + ex.Message; }
    }

    async void DeleteSongAsync()
    {
        try
        {
            if (Song is not { } s) { _note.Text = Loc.T("Hãy chọn một bài."); return; }
            if (!await PinDialog.AllowAsync(this, Loc.TF("xoá bài \"{0}\" khỏi thư viện", s.Title))) return;
            LibraryDb.Instance.DeleteSong(s.Id);
            FillSongs();
            _note.Text = Loc.TF("Đã xoá \"{0}\" khỏi thư viện. File .pptx trên máy không bị xoá.", s.Title);
        }
        catch (Exception ex) { Logger.Error("Xoá bài lỗi", ex); _note.Text = Loc.T("Không xoá được: ") + ex.Message; }
    }

    void AddSong() => Guard(() =>
    {
        if (Book is not { } b || Song is not { } s) { _note.Text = Loc.T("Hãy chọn một sách và một bài."); return; }
        _store.Add(b, s.Id);
        FillSongs();
        _note.Text = Loc.TF("Đã thêm \"{0}\" vào sách \"{1}\".", s.Title, b);
    });

    void RemoveSong() => Guard(() =>
    {
        if (Book is not { } b || Song is not { } s) { _note.Text = Loc.T("Hãy chọn một sách và một bài."); return; }
        _store.Remove(b, s.Id);
        FillSongs();
        _note.Text = Loc.TF("Đã bỏ \"{0}\" khỏi sách (bài vẫn còn trong thư viện).", s.Title);
    });

    void AddToMass() => Guard(() =>
    {
        if (Song is not { } s) { _note.Text = Loc.T("Hãy chọn một bài."); return; }
        var file = s.Files.FirstOrDefault(f => File.Exists(f.Path));
        if (file == null) { _note.Text = Loc.T("File của bài này không còn trên máy."); return; }
        Close(new Result(s.Id, s.Title, file.Path));
    });

    async void Export()
    {
        try
        {
            if (Book is not { } b) { _note.Text = Loc.T("Hãy chọn một sách."); return; }
            var picked = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions { Title = Loc.T("Chọn thư mục để xuất sách") });
            if (picked.Count == 0 || picked[0].Path is not { IsFile: true } uri) return;
            var ids = _store.Songs(b).ToHashSet();
            var songs = LibraryDb.Instance.List().Where(s => ids.Contains(s.Id))
                .SelectMany(s => s.Files.Select(f => (s.Title, b, f.Path))).ToList();
            var r = await Task.Run(() => SongExport.Run(songs, uri.LocalPath));
            _note.Text = Loc.TF("Đã xuất {0} file", r.Copied) + (r.Missing > 0 ? Loc.TF(", {0} file không còn trên máy", r.Missing) : "") + (r.Failed > 0 ? Loc.TF(", {0} file chép lỗi", r.Failed) : "");
        }
        catch (Exception ex) { Logger.Error("Xuất sách lỗi", ex); _note.Text = Loc.T("Không xuất được: ") + ex.Message; }
    }
}
