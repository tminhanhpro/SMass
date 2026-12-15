using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using TrinhChieu.Services;

namespace TrinhChieu.Views;

/// <summary>12.12b: chọn giao diện chiếu cho slide app tự ghi, có ô xem trước. Dựng bằng code.</summary>
public sealed class SlideStyleDialog : Window
{
    readonly ComboBox _preset = new() { Width = 260, PlaceholderText = Loc.T("Chọn mẫu màu") };
    readonly TextBox _bg = new(), _text = new(), _refrain = new();
    readonly ComboBox _font = new() { Width = 260 };
    readonly CheckBox _bold = new() { Content = Loc.T("Chữ đậm") };
    readonly CheckBox _justify = new() { Content = Loc.T("Căn đều hai bên (bỏ tích: căn giữa)") };
    readonly CheckBox _fade = new() { Content = Loc.T("Chuyển trang mờ dần") };
    // 12.12c
    readonly CheckBox _italic = new() { Content = Loc.T("Chữ nghiêng") };
    readonly TextBlock _imageName = new() { TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center };
    string _image = "";   // 12.12d: ảnh nền (rỗng = dùng màu nền)
    readonly CheckBox _fixed = new() { Content = Loc.T("Cỡ chữ cố định (bỏ tích: tự vừa khung)") };
    readonly NumericUpDown _fixedPt = new() { Minimum = 24, Maximum = 120, Increment = 2, FormatString = "0", Width = 130 };
    readonly NumericUpDown _minPt = new() { Minimum = 20, Maximum = 60, Increment = 2, FormatString = "0", Width = 130 };
    readonly ComboBox _spacing = new() { Width = 130, ItemsSource = new[] { "80%", "90%", "100%", "110%", "120%", "130%", "150%", "180%" } };
    readonly ComboBox _margin = new() { Width = 130, };
    readonly TextBlock _line = new() { Text = "Con hân hoan bước vào nhà Chúa", FontSize = 22, TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap };
    readonly TextBlock _chorus = new() { Text = "ĐK: Muôn lời ca chúc tụng", FontSize = 22, TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap };
    readonly Border _screen = new() { Width = 384, Height = 216, CornerRadius = new CornerRadius(8), Padding = new Thickness(16) };
    readonly TextBlock _hint = new() { TextWrapping = TextWrapping.Wrap, Opacity = 0.75, Text = Loc.T("Tivi 32 inch đọc rõ từ khoảng 5 m khi chữ từ 28 pt trở lên. Cỡ nhỏ nhất chỉ dùng khi chữ tự vừa khung.") };
    readonly TextBlock _note = new() { TextWrapping = TextWrapping.Wrap, Text = Loc.T("Áp dụng cho slide tạo từ lúc này. Slide đã tạo và bài PowerPoint nhập vào giữ nguyên.") };

    SlideStyleDialog()
    {
        Title = Loc.T("Giao diện chiếu");
        Width = 440;
        SizeToContent = SizeToContent.Height;
        MaxHeight = 700;
        CanResize = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        var now = SlideStyle.Load();
        _preset.ItemsSource = SlideStyle.Presets.Select(p => new ComboBoxItem { Content = Loc.T(p.Name) }).ToList();
        var marginItems = SlideStyle.Margins.Select(m => new ComboBoxItem { Content = Loc.T(m), Tag = m }).ToList();   // Tag = khoá gốc để lưu, Content = chữ hiện
        _font.ItemsSource = SlideStyle.Fonts.Append(now.Font).Distinct().ToList();
        _font.SelectedItem = now.Font;
        _bg.Text = now.Background;
        _text.Text = now.Text;
        _refrain.Text = now.Refrain;
        _bold.IsChecked = now.Bold;
        _justify.IsChecked = now.Justify;
        _fade.IsChecked = now.Fade;
        _italic.IsChecked = now.Italic;
        _image = now.BgImage;
        _fixed.IsChecked = now.FixedSize;
        _fixedPt.Value = now.FixedPt;
        _minPt.Value = now.MinPt;
        _spacing.SelectedItem = now.LineSpacing + "%";
        if (_spacing.SelectedItem == null) _spacing.SelectedItem = "100%";
        _margin.ItemsSource = marginItems;
        _margin.SelectedItem = marginItems.FirstOrDefault(i => (string)i.Tag! == now.Margin);

        var lines = new StackPanel { Spacing = 10, VerticalAlignment = VerticalAlignment.Center };
        lines.Children.Add(_line);
        lines.Children.Add(_chorus);
        _screen.Child = lines;

        var save = new Button { Content = Loc.T("Lưu") };
        save.Classes.Add("chip");
        save.Classes.Add("active");
        save.Click += (_, _) => SaveStyle();
        var cancel = new Button { Content = Loc.T("Đóng") };
        cancel.Classes.Add("chip");
        cancel.Click += (_, _) => Close();
        var bar = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right };
        bar.Children.Add(cancel);
        bar.Children.Add(save);

        var root = new StackPanel { Margin = new Thickness(16), Spacing = 8 };
        foreach (var c in new Control[] { _screen, _preset, Row(Loc.T("Màu nền"), _bg), Row(Loc.T("Màu chữ"), _text), Row(Loc.T("Màu ĐK"), _refrain), _font, _bold, _italic, _justify, _fade, ImageRow(), _fixed, Row2(Loc.T("Cỡ cố định (pt)"), _fixedPt), Row2(Loc.T("Cỡ nhỏ nhất (pt)"), _minPt), Row2(Loc.T("Giãn dòng"), _spacing), Row2(Loc.T("Lề"), _margin), _hint, _note, bar })
            root.Children.Add(c);
        Content = new ScrollViewer { Content = root, VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto };   // 12.12c: nhiều ô hơn nên cho cuộn ở màn thấp

        _preset.SelectionChanged += (_, _) =>
        {
            if (_preset.SelectedIndex < 0) return;
            var p = SlideStyle.Presets[_preset.SelectedIndex];
            _bg.Text = p.Background;
            _text.Text = p.Text;
            _refrain.Text = p.Refrain;
        };
        _bg.TextChanged += (_, _) => Preview();
        _text.TextChanged += (_, _) => Preview();
        _refrain.TextChanged += (_, _) => Preview();
        _font.SelectionChanged += (_, _) => Preview();
        _bold.IsCheckedChanged += (_, _) => Preview();
        _italic.IsCheckedChanged += (_, _) => Preview();
        _justify.IsCheckedChanged += (_, _) => Preview();
        _spacing.SelectionChanged += (_, _) => Preview();
        _margin.SelectionChanged += (_, _) => Preview();
        _fixed.IsCheckedChanged += (_, _) => { _fixedPt.IsEnabled = _fixed.IsChecked == true; _minPt.IsEnabled = _fixed.IsChecked != true; };
        _fixedPt.IsEnabled = now.FixedSize;
        _minPt.IsEnabled = !now.FixedSize;
        Preview();
    }

    public static Task ShowFor(Window owner) => new SlideStyleDialog().ShowDialog(owner);

    static Control Row(string label, TextBox box)
    {
        box.Width = 140;
        box.Watermark = Loc.T("Mã màu, ví dụ FFFFFF");
        var p = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        p.Children.Add(new TextBlock { Text = label, MinWidth = 80, VerticalAlignment = VerticalAlignment.Center });
        p.Children.Add(box);
        return p;
    }

    /// <summary>12.12d: chọn ảnh nền (png, jpg, tối đa 12 MB). Có ảnh thì ảnh thay màu nền; nên chọn ảnh 16:9 và tối để chữ vẫn đọc rõ.</summary>
    Control ImageRow()
    {
        var pick = new Button { Content = Loc.T("Ảnh nền…") };
        pick.Classes.Add("chip");
        pick.Click += async (_, _) =>
        {
            try
            {
                var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
                {
                    Title = Loc.T("Chọn ảnh nền cho slide"),
                    AllowMultiple = false,
                    FileTypeFilter = new[] { new FilePickerFileType(Loc.T("Hình (png, jpg)")) { Patterns = new[] { "*.png", "*.jpg", "*.jpeg" } } },
                });
                if (files.Count == 0) return;
                string path = files[0].TryGetLocalPath() ?? "";
                if (new SlideStyle(BgImage: path).BackgroundImagePath() == null) { _note.Text = Loc.T("Chọn file png hoặc jpg còn trên máy, nhỏ hơn 12 MB."); return; }
                _image = path;
                Preview();
            }
            catch (Exception ex) { Logger.Error("Chọn ảnh nền lỗi", ex); _note.Text = Loc.T("Không chọn được ảnh: ") + ex.Message; }
        };
        var clear = new Button { Content = Loc.T("Bỏ ảnh nền") };
        clear.Classes.Add("chip");
        clear.Click += (_, _) => { _image = ""; Preview(); };
        var p = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        p.Children.Add(pick);
        p.Children.Add(clear);
        p.Children.Add(_imageName);
        return p;
    }

    static Control Row2(string label, Control box)
    {
        var p = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        p.Children.Add(new TextBlock { Text = label, MinWidth = 130, VerticalAlignment = VerticalAlignment.Center });
        p.Children.Add(box);
        return p;
    }

    int Percent() => int.TryParse((_spacing.SelectedItem as string ?? "100%").TrimEnd('%'), out var v) ? v : 100;

    SlideStyle Chosen() => new(_bg.Text ?? "", _text.Text ?? "", _refrain.Text ?? "", _font.SelectedItem as string ?? "Arial",
        _bold.IsChecked == true, _justify.IsChecked == true, _fade.IsChecked == true,
        _fixed.IsChecked == true, (int)(_fixedPt.Value ?? 40), (int)(_minPt.Value ?? 24), Percent(), (_margin.SelectedItem as ComboBoxItem)?.Tag as string ?? "Vừa",
        _italic.IsChecked == true, _image);

    void Preview()
    {
        var s = Chosen().Clean();
        IBrush Paint(string hex) => new SolidColorBrush(Color.Parse("#" + hex));
        _screen.Background = Paint(s.Background);
        _imageName.Text = s.BackgroundImagePath() is { } ip ? System.IO.Path.GetFileName(ip) : Loc.T("(không dùng ảnh nền)");
        if (s.BackgroundImagePath() is { } img)
        {
            try { _screen.Background = new ImageBrush(new Avalonia.Media.Imaging.Bitmap(img)) { Stretch = Stretch.UniformToFill }; }
            catch (Exception ex) { Logger.Error("Không xem trước được ảnh nền", ex); }
        }
        _line.Foreground = Paint(s.Text);
        _chorus.Foreground = Paint(s.Refrain);
        _line.FontFamily = _chorus.FontFamily = AppFonts.Family(s.Font);
        _line.FontWeight = _chorus.FontWeight = s.Bold ? FontWeight.Bold : FontWeight.Normal;
        _line.FontStyle = _chorus.FontStyle = s.Italic ? FontStyle.Italic : FontStyle.Normal;
        _line.TextAlignment = _chorus.TextAlignment = s.Justify ? TextAlignment.Justify : TextAlignment.Center;
        _line.LineHeight = _chorus.LineHeight = 22 * 1.2 * s.LineSpacing / 100.0;   // 12.12c: xem trước giãn dòng và lề
        _screen.Padding = new Thickness(s.Margin == "Mỏng" ? 8 : s.Margin == "Rộng" ? 36 : 16);
    }

    void SaveStyle()
    {
        if (SlideStyle.Color(_bg.Text) == null || SlideStyle.Color(_text.Text) == null || SlideStyle.Color(_refrain.Text) == null)
        {
            _note.Text = Loc.T("Mã màu phải gồm 6 ký tự 0-9 hoặc A-F.");
            return;
        }
        try { Chosen().Save(); GuideDialog.Mark(GuideDialog.StepStyle); Close(); }
        catch (Exception ex) { Logger.Error("Không lưu được giao diện chiếu", ex); _note.Text = Loc.T("Không lưu được: ") + ex.Message; }
    }
}
