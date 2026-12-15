using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using TrinhChieu.Services;

namespace TrinhChieu.Views;

/// <summary>12.6: gõ hoặc dán chữ cho một phần lễ, thấy trước các slide, rồi đưa thẳng vào lễ. Dựng bằng code.
/// Đóng trả về (đường dẫn file, tên hiện ở ô lễ), hoặc null nếu huỷ.</summary>
public sealed class TextSlideDialog : Window
{
    public sealed record Result(string Path, string Title);

    readonly ComboBox _template = new() { Width = 200 };
    readonly TextBox _title = new() { Watermark = Loc.T("Tên (để trống: lấy dòng đầu)") };
    readonly TextBox _text = new() { AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, Watermark = Loc.T("Gõ hoặc dán chữ. Dòng trống là sang slide mới") };
    readonly StackPanel _preview = new() { Spacing = 6 };
    readonly TextBlock _note = new() { TextWrapping = TextWrapping.Wrap };
    List<LyricSplitter.Slide> _slides = new();
    readonly CheckBox _append = new() { Content = Loc.T("Nối thêm vào chữ đã soạn (không thay)"), IsVisible = false, Margin = new Thickness(0, 0, 0, 8) };
    string _kept = "";   // chữ đã soạn trước đó, giữ lại khi đang bật "Nối thêm"

    /// <summary>12.6b: chữ dùng để chia slide. Đang nối thêm thì là chữ cũ, dòng trống, rồi chữ mới.</summary>
    string Effective
    {
        get
        {
            string now = _text.Text ?? "";
            if (_append.IsChecked != true || _kept.Trim().Length == 0) return now;
            return now.Trim().Length == 0 ? _kept : _kept.TrimEnd() + "\n\n" + now.TrimStart();
        }
    }

    TextSlideDialog(OrderSlot slot, string start)
    {
        Title = Loc.T("Soạn chữ") + " · " + Loc.T(slot.Part);
        Width = 860;
        Height = 620;
        MinWidth = 640;
        MinHeight = 420;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        var old = slot.Empty ? null : TextSlides.Read(slot.Path);
        var tplItems = TextSlides.TemplateNames.Select(n => new ComboBoxItem { Content = Loc.T(n), Tag = n }).ToList();
        string wantTpl = old?.Template ?? TextSlides.TemplateFor(slot.Part);
        _template.ItemsSource = tplItems;
        _template.SelectedItem = tplItems.FirstOrDefault(i => (string)i.Tag! == wantTpl);
        _title.Text = old?.Title ?? "";
        _text.Text = old?.Text ?? start;
        if (old != null && TextSlides.EditedSince(slot.Path))
            _note.Text = Loc.T("Lưu ý: bài này đã được sửa sau khi soạn. Soạn lại ở đây sẽ dùng chữ cũ, không có các sửa đó.");
        else if (!slot.Empty && old == null)
            _note.Text = Loc.TF("Ô này đang có bài \"{0}\". Đưa chữ vào lễ sẽ thay bài đó (file bài vẫn còn).", slot.Title);

        _append.IsVisible = old != null && old.Text.Trim().Length > 0;
        _append.IsCheckedChanged += (_, _) =>
        {
            // Bật: giữ chữ cũ lại, ô gõ để trống cho chữ mới. Tắt: trả chữ cũ về ô gõ (chữ mới gõ dở sẽ nối sau).
            string typed = _text.Text ?? "";
            if (_append.IsChecked == true) { _kept = typed; _text.Text = ""; }
            else { _text.Text = _kept.Trim().Length == 0 ? typed : (typed.Trim().Length == 0 ? _kept : _kept.TrimEnd() + "\n\n" + typed.TrimStart()); _kept = ""; }
        };

        var left = new Grid { RowDefinitions = new RowDefinitions("Auto,Auto,Auto,*,Auto"), Margin = new Thickness(0, 0, 12, 0) };
        _template.Margin = _title.Margin = new Thickness(0, 0, 0, 8);
        Grid.SetRow(_title, 1);
        Grid.SetRow(_append, 2);
        Grid.SetRow(_text, 3);
        Grid.SetRow(_note, 4);
        left.Children.Add(_template);
        left.Children.Add(_title);
        left.Children.Add(_append);
        left.Children.Add(_text);
        left.Children.Add(_note);

        var scroll = new ScrollViewer { Content = _preview };
        Grid.SetColumn(scroll, 1);
        var body = new Grid { ColumnDefinitions = new ColumnDefinitions("*,300") };
        body.Children.Add(left);
        body.Children.Add(scroll);

        var ok = new Button { Content = Loc.T("Đưa vào lễ") };
        ok.Classes.Add("chip");
        ok.Classes.Add("active");
        ok.Click += (_, _) => Accept();
        var cancel = new Button { Content = Loc.T("Huỷ") };
        cancel.Classes.Add("chip");
        cancel.Click += (_, _) => Close(null);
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
        Preview();
    }

    public static Task<Result?> AskAsync(Window owner, OrderSlot slot, string start = "") => new TextSlideDialog(slot, start).ShowDialog<Result?>(owner);

    string Chosen => (_template.SelectedItem as ComboBoxItem)?.Tag as string ?? "Bài hát";

    void Preview()
    {
        _slides = TextSlides.Split(Effective, Chosen, _title.Text ?? "");
        _preview.Children.Clear();
        _preview.Children.Add(new TextBlock { Text = _slides.Count == 0 ? Loc.T("Chưa có slide") : Loc.TF("{0} slide", _slides.Count), FontWeight = FontWeight.Bold });
        foreach (var s in _slides.Take(60))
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

    void Accept()
    {
        Preview();
        if (_slides.Count == 0) { _note.Text = Loc.T("Chưa có chữ để tạo slide."); return; }
        try
        {
            var src = new TextSlides.Source(Chosen, (_title.Text ?? "").Trim(), Effective);
            string path = TextSlides.Create(OrderStore.Instance.TextDir, src, _slides);
            Close(new Result(path, TextSlides.NameOf(src)));
        }
        catch (Exception ex) { Logger.Error("Không ghi được slide chữ soạn", ex); _note.Text = Loc.T("Không tạo được: ") + ex.Message; }
    }
}
