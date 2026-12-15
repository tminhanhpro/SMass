using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using TrinhChieu.Services;

namespace TrinhChieu.Views;

/// <summary>13.6 bước (1): nhập tay bài đọc của một ngày. Mỗi phần (Bài đọc 1, Đáp ca, Bài đọc 2, Alleluia, Tin Mừng) có ô tham chiếu và ô chữ.
/// Để trống cả hai thì phần đó bị bỏ. Bấm "Lưu" mới ghi; Esc hoặc "Huỷ" không đổi gì. Chữ nhập vào do người dùng chịu trách nhiệm về nguồn và bản quyền.</summary>
public sealed class ReadingsDialog : Window
{
    readonly DateOnly _date;
    readonly Dictionary<string, (TextBox Ref, TextBox Text)> _boxes = new();
    readonly TextBlock _msg = new() { TextWrapping = TextWrapping.Wrap, Foreground = new SolidColorBrush(Color.Parse("#E5534B")) };
    bool _saved;

    public bool Saved => _saved;

    public ReadingsDialog(DateOnly date)
    {
        _date = date;
        var info = LiturgyDay.Get(date);
        Title = Loc.T("Bài đọc ngày ") + date.ToString("dd/MM/yyyy");
        Width = 720; Height = 700; MinWidth = 560;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        var list = new StackPanel { Spacing = 12, Margin = new Thickness(0, 0, 12, 0) };
        list.Children.Add(new TextBlock { Text = info.TitleText, FontSize = 18, FontWeight = FontWeight.Bold, TextWrapping = TextWrapping.Wrap });
        list.Children.Add(new TextBlock
        {
            Text = Loc.T("Gõ hoặc dán bài đọc của ngày này. Chỉ cần ghi tham chiếu (ví dụ Is 40,1-5.9-11) nếu chưa có chữ. Để trống cả hai ô thì phần đó không có."),
            TextWrapping = TextWrapping.Wrap, Opacity = 0.8,
        });

        foreach (var part in ReadingStore.Parts)
        {
            var old = ReadingStore.Instance.Get(date, part);
            var rf = new TextBox { Text = old?.Ref ?? "", Watermark = Loc.T("Tham chiếu"), MaxLength = 80 };
            var tx = new TextBox { Text = old?.Text ?? "", Watermark = Loc.T("Chữ của ") + Loc.T(part).ToLowerInvariant(), AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, MinHeight = 90, MaxHeight = 220 };
            Avalonia.Automation.AutomationProperties.SetName(rf, Loc.T("Tham chiếu của ") + Loc.T(part));
            Avalonia.Automation.AutomationProperties.SetName(tx, Loc.T("Chữ của ") + Loc.T(part));
            _boxes[part] = (rf, tx);
            var p = new StackPanel { Spacing = 4 };
            p.Children.Add(new TextBlock { Text = part, FontWeight = FontWeight.Bold, FontSize = 16 });
            p.Children.Add(rf);
            p.Children.Add(tx);
            list.Children.Add(p);
        }

        var save = new Button { Content = Loc.T("Lưu"), MinHeight = 40, MinWidth = 90 };
        save.Click += (_, _) => Save();
        var cancel = new Button { Content = Loc.T("Huỷ"), MinHeight = 40, MinWidth = 90 };
        cancel.Click += (_, _) => Close();
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right };
        buttons.Children.Add(save); buttons.Children.Add(cancel);
        var bottom = new StackPanel { Spacing = 8, Margin = new Thickness(0, 8, 0, 0) };
        bottom.Children.Add(_msg); bottom.Children.Add(buttons);
        DockPanel.SetDock(bottom, Dock.Bottom);

        var dock = new DockPanel { Margin = new Thickness(16) };
        dock.Children.Add(bottom);
        dock.Children.Add(new ScrollViewer { Content = list });
        Content = dock;

        KeyDown += (_, e) => { if (e.Key == Key.Escape) { Close(); e.Handled = true; } };
    }

    void Save()
    {
        try
        {
            var parts = new Dictionary<string, (string, string)>();
            foreach (var kv in _boxes) parts[kv.Key] = (kv.Value.Ref.Text ?? "", kv.Value.Text.Text ?? "");
            ReadingStore.Instance.SaveDay(_date, parts);
            _saved = true;
            Close();
        }
        catch (Exception ex) { Logger.Error("Lưu bài đọc lỗi", ex); _msg.Text = Loc.T("Không lưu được: ") + ex.Message; }
    }
}
