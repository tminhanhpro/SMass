using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using TrinhChieu.Services;

namespace TrinhChieu.Views;

/// <summary>7.4: đồng bộ tất cả hoặc chọn từng bài.</summary>
public sealed class SyncDialog : Window
{
    readonly StackPanel _panel = new() { Margin = new Thickness(20), Spacing = 10 };
    readonly TextBlock _status = new() { TextWrapping = TextWrapping.Wrap };
    readonly bool _pick;
    bool _closed;

    public SyncDialog(bool pick)
    {
        _pick = pick;
        Title = Loc.T("Thư viện chung");
        Width = 520;
        Height = 560;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Content = new ScrollViewer { Content = _panel };
        Closed += (_, _) => _closed = true;
        var c = LibrarySync.Load();
        if (c.Code.Length == 0) Setup(c); else Opened += async (_, _) => await Run(c);
    }

    void Setup(LibrarySync.Config c)
    {
        var url = new TextBox { Watermark = Loc.T("Địa chỉ máy chủ (https://...workers.dev)"), Text = c.Url };
        var name = new TextBox { Watermark = Loc.T("Tên giáo xứ") };
        var key = new TextBox { Watermark = Loc.T("Mật khẩu đăng ký"), PasswordChar = '•' };
        var ok = new Button { Content = Loc.T("Đăng ký") };
        ok.Click += async (_, _) =>
        {
            ok.IsEnabled = false;
            try
            {
                var done = await LibrarySync.RegisterAsync(url.Text ?? "", name.Text ?? "", key.Text ?? "");
                _panel.Children.Clear();
                await Run(done);
            }
            catch (Exception ex) { Logger.Error("Đăng ký thư viện chung lỗi", ex); _status.Text = ex.Message; ok.IsEnabled = true; }
        };
        foreach (var x in new Control[] { url, name, key, ok, _status }) _panel.Children.Add(x);
    }

    async Task Run(LibrarySync.Config c)
    {
        _panel.Children.Add(_status);
        _status.Text = Loc.T("Đang xem danh sách...");
        try
        {
            var todo = (await LibrarySync.ListAsync(c)).Where(s => !LibrarySync.UpToDate(c, s)).ToList();
            if (!_pick) { await Get(c, todo); return; }
            _status.Text = todo.Count == 0 ? Loc.T("Không có bài mới") : Loc.T("Chọn bài muốn lấy:");
            var boxes = todo.Select(s => new CheckBox { Content = $"{s.Title} · {s.Parish}", Tag = s }).ToList();
            var go = new Button { Content = Loc.T("Lấy bài đã chọn"), IsEnabled = todo.Count > 0 };
            go.Click += async (_, _) =>
            {
                go.IsEnabled = false;
                await Get(c, boxes.Where(b => b.IsChecked == true).Select(b => (LibrarySync.Remote)b.Tag!).ToList());
                go.IsEnabled = true;
            };
            _panel.Children.Add(go);
            foreach (var b in boxes)
            {
                var song = (LibrarySync.Remote)b.Tag!;
                var report = new Button { Content = Loc.T("Báo lỗi") };
                var hide = new Button { Content = Loc.T("Ẩn") };
                var row = new WrapPanel();
                report.Click += async (_, _) =>
                {
                    try { await LibrarySync.ReportAsync(c, song.Id, "Bài có lỗi"); report.Content = Loc.T("Đã báo"); report.IsEnabled = false; }
                    catch (Exception ex) { Logger.Error("Báo lỗi bài", ex); _status.Text = Loc.T("Không gửi được: ") + ex.Message; }
                };
                hide.Click += (_, _) => { c.Hidden.Add(song.Id); LibrarySync.Save(c); b.IsChecked = false; row.IsVisible = false; };
                row.Children.Add(b); row.Children.Add(report); row.Children.Add(hide);
                _panel.Children.Add(row);
            }
        }
        catch (Exception ex) { Logger.Error("Đồng bộ lỗi", ex); _status.Text = Loc.T("Không đồng bộ được: ") + ex.Message; }
    }

    /// <summary>7.5: hỏi từng bài trùng.</summary>
    async Task<int?> Ask(string title, string path)
    {
        var w = new Window { Title = Loc.T("Bài trùng"), Width = 500, SizeToContent = SizeToContent.Height, WindowStartupLocation = WindowStartupLocation.CenterOwner };
        var p = new StackPanel { Margin = new Thickness(20), Spacing = 10 };
        p.Children.Add(new TextBlock { TextWrapping = TextWrapping.Wrap, Text = Loc.TF("\"{0}\" trên thư viện chung khác với bản trong máy:\n{1}", title, path) });
        void Add(string text, int? value)
        {
            var b = new Button { Content = text };
            b.Click += (_, _) => w.Close(value);
            p.Children.Add(b);
        }
        Add(Loc.T("Dùng bản chung (bản cũ được sao lưu)"), 0);
        Add(Loc.T("Giữ bản trong máy"), 1);
        Add(Loc.T("Giữ cả hai"), 2);
        Add(Loc.T("Để sau"), null);
        w.Content = p;
        return await w.ShowDialog<int?>(this);
    }

    async Task Get(LibrarySync.Config c, List<LibrarySync.Remote> songs)
    {
        int got = 0, skipped = 0, done = 0;
        try
        {
            foreach (var s in songs)
            {
                if (_closed) return;
                _status.Text = Loc.TF("Đang lấy {0}/{1}: {2}", ++done, songs.Count, s.Title);
                if (await LibrarySync.GetAsync(c, s, Ask)) got++; else skipped++;
            }
            _status.Text = Loc.TF("Xong: lấy {0} bài", got) + (skipped > 0 ? Loc.TF(", {0} bài không lấy", skipped) : "");
        }
        catch (Exception ex) { Logger.Error("Đồng bộ lỗi", ex); _status.Text = Loc.TF("Dừng sau {0} bài: {1}. Bấm đồng bộ lại để làm tiếp.", got, ex.Message); }
    }
}
