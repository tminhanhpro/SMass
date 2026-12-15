using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using TrinhChieu.Services;

namespace TrinhChieu.Views;

/// <summary>12.3c: tạo bài mới ngay trong thư viện (từ hộp Sách hát). Gõ tên và lời, chọn mẫu chia slide, xem trước, rồi ghi file .pptx
/// vào Tài liệu\SMass\Bai-moi và thêm bài vào thư viện (kèm phần lễ của mẫu). Dựng bằng code. Đóng trả về mã bài mới hoặc null.</summary>
public sealed class SongNewDialog : Window
{
    readonly ComboBox _template = new() { Width = 200 };
    readonly TextBox _title = new() { Watermark = Loc.T("Tên bài") };
    readonly TextBox _text = new() { AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, Watermark = Loc.T("Dán hoặc gõ lời. Dòng trống là sang slide mới; dòng bắt đầu bằng ĐK là điệp khúc") };
    readonly StackPanel _preview = new() { Spacing = 6 };
    readonly TextBlock _note = new() { TextWrapping = TextWrapping.Wrap };
    LyricSplitter.Result? _res;

    SongNewDialog()
    {
        Title = Loc.T("Bài mới");
        Width = 820;
        Height = 600;
        MinWidth = 640;
        MinHeight = 420;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        var tplItems = LyricSplitter.Templates.Select(t => new ComboBoxItem { Content = Loc.T(t.Name), Tag = t.Name }).ToList();
        _template.ItemsSource = tplItems;
        _template.SelectedItem = tplItems.First(i => (string)i.Tag! == "Bài hát");
        _template.Margin = _title.Margin = new Thickness(0, 0, 0, 8);

        var left = new Grid { RowDefinitions = new RowDefinitions("Auto,Auto,*,Auto"), Margin = new Thickness(0, 0, 12, 0) };
        Grid.SetRow(_title, 1);
        Grid.SetRow(_text, 2);
        Grid.SetRow(_note, 3);
        left.Children.Add(_template);
        left.Children.Add(_title);
        left.Children.Add(_text);
        left.Children.Add(_note);

        var scroll = new ScrollViewer { Content = _preview };
        Grid.SetColumn(scroll, 1);
        var body = new Grid { ColumnDefinitions = new ColumnDefinitions("*,280") };
        body.Children.Add(left);
        body.Children.Add(scroll);

        var ok = new Button { Content = Loc.T("Tạo bài") };
        ok.Classes.Add("chip");
        ok.Classes.Add("active");
        ok.Click += (_, _) => Accept();
        var cancel = new Button { Content = Loc.T("Huỷ") };
        cancel.Classes.Add("chip");
        cancel.Click += (_, _) => Close(0L);
        var bar = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 10, 0, 0) };
        bar.Children.Add(cancel);
        bar.Children.Add(ok);

        var root = new Grid { RowDefinitions = new RowDefinitions("*,Auto"), Margin = new Thickness(16) };
        Grid.SetRow(bar, 1);
        root.Children.Add(body);
        root.Children.Add(bar);
        Content = root;

        _template.SelectionChanged += (_, _) => Preview();
        _text.TextChanged += (_, _) => Preview();
        _title.TextChanged += (_, _) => Preview();
        Preview();
    }

    /// <summary>Trả về mã bài vừa tạo, hoặc 0 nếu huỷ.</summary>
    public static async Task<long> AskAsync(Window owner) => await new SongNewDialog().ShowDialog<long>(owner);

    LyricSplitter.Template Chosen => LyricSplitter.Templates.FirstOrDefault(t => t.Name == (_template.SelectedItem as ComboBoxItem)?.Tag as string) ?? LyricSplitter.Templates.First(t => t.Name == "Bài hát");

    void Preview()
    {
        _res = LyricSplitter.Split(_text.Text ?? "", Chosen, _title.Text);
        _preview.Children.Clear();
        _preview.Children.Add(new TextBlock { Text = _res.Slides.Count == 0 ? Loc.T("Chưa có slide") : Loc.TF("{0} slide", _res.Slides.Count), FontWeight = FontWeight.Bold });
        foreach (var s in _res.Slides.Take(60))
        {
            var box = new StackPanel { Spacing = 3 };
            box.Children.Add(new TextBlock { Text = PasteView.LabelText(s.Label), FontSize = 11, Foreground = Brushes.Silver });
            box.Children.Add(new TextBlock
            {
                Text = s.Text, TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center,
                Foreground = s.Refrain ? new SolidColorBrush(Color.Parse("#FFE08A")) : Brushes.White,
            });
            _preview.Children.Add(new Border { Background = new SolidColorBrush(Color.Parse("#0B1020")), CornerRadius = new CornerRadius(8), Padding = new Thickness(10), Child = box });
        }
    }

    static string Safe(string name)
    {
        foreach (char c in Path.GetInvalidFileNameChars()) name = name.Replace(c, '_');
        name = name.Trim().TrimEnd('.');
        return name.Length == 0 ? "Bai-moi" : (name.Length > 80 ? name[..80].TrimEnd() : name);
    }

    void Accept()
    {
        Preview();
        string title = (_res!.Title ?? "").Trim();
        if (_res.Slides.Count == 0 || title.Length == 0) { _note.Text = Loc.T("Cần có tên bài và lời để tạo slide."); return; }
        try
        {
            string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "SMass", "Bai-moi");
            Directory.CreateDirectory(dir);
            string path = Path.Combine(dir, Safe(title) + ".pptx");
            for (int n = 2; File.Exists(path) || LibraryDb.Instance.FindSongByPath(path) != null; n++)
                path = Path.Combine(dir, $"{Safe(title)} ({n}).pptx");   // không đè file đang có
            PptxWriter.Write(path, _res.Slides);
            var db = LibraryDb.Instance;
            long id = db.AddSong(title);
            db.AddFile(id, path);
            if (Chosen.Part.Length > 0) db.SetParts(id, new[] { Chosen.Part });
            Close(id);
        }
        catch (Exception ex) { Logger.Error("Không tạo được bài mới", ex); _note.Text = Loc.T("Không tạo được: ") + ex.Message; }
    }
}
