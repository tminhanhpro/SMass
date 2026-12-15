using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using TrinhChieu.Services;

namespace TrinhChieu.Views;

/// <summary>13.6i: hộp xem trước khi nhập bài đọc hàng loạt từ file chữ. Hiện số ngày và số phần tìm được, danh sách lỗi hoặc cảnh báo kèm số dòng,
/// ô chọn "Ghi đè phần đã nhập tay". Bấm "Nhập" mới ghi (một lần cho cả lô); Esc hoặc "Huỷ" không đổi gì. Phần có lỗi trong file bị bỏ, phần còn lại vẫn nhập được.</summary>
public sealed class ReadingImportDialog : Window
{
    readonly ReadingImportResult _res;
    readonly CheckBox _over = new() { Content = Loc.T("Ghi đè phần đã nhập tay (mặc định: giữ bản đã nhập tay)") };
    readonly TextBlock _msg = new() { TextWrapping = TextWrapping.Wrap, Foreground = new SolidColorBrush(Color.Parse("#E5534B")) };
    bool _imported;

    public bool Imported => _imported;

    public ReadingImportDialog(string fileName, ReadingImportResult res)
    {
        _res = res;
        Title = Loc.T("Nhập bài đọc từ file");
        Width = 640; Height = 600; MinWidth = 520;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        var list = new StackPanel { Spacing = 10, Margin = new Thickness(0, 0, 12, 0) };
        list.Children.Add(new TextBlock { Text = fileName, FontSize = 16, FontWeight = FontWeight.Bold, TextWrapping = TextWrapping.Wrap });
        list.Children.Add(new TextBlock
        {
            Text = res.Items.Count == 0
                ? Loc.T("Không tìm thấy phần bài đọc nào trong file.")
                : Loc.TF("Tìm thấy {0} phần bài đọc của {1} ngày. Bấm \"Nhập\" để ghi vào bài đọc nhập tay.", res.Items.Count, res.Days),
            TextWrapping = TextWrapping.Wrap,
        });
        if (res.Problems.Count > 0)
        {
            list.Children.Add(new TextBlock { Text = Loc.TF("Cần xem lại ({0}):", res.Problems.Count), FontWeight = FontWeight.Bold });
            var box = new TextBox { Text = string.Join("\n", res.Problems), IsReadOnly = true, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, MinHeight = 120, MaxHeight = 260 };
            Avalonia.Automation.AutomationProperties.SetName(box, Loc.T("Danh sách lỗi và cảnh báo của file"));
            list.Children.Add(box);
        }
        list.Children.Add(_over);
        list.Children.Add(new TextBlock
        {
            Text = Loc.T("Cách viết file (.txt, mã UTF-8): dòng \"== 20/12/2026\" mở một ngày; dòng \"-- Đáp ca | Tv 88\" mở một phần (Bài đọc 1, Đáp ca, Bài đọc 2, Alleluia, Tin Mừng; tham chiếu sau dấu | có thể bỏ); chữ của phần viết ngay bên dưới, dòng trống để tách slide."),
            FontSize = 12, Opacity = 0.7, TextWrapping = TextWrapping.Wrap,
        });

        var ok = new Button { Content = Loc.T("Nhập"), MinHeight = 40, MinWidth = 90, IsEnabled = res.Items.Count > 0 };
        ok.Click += (_, _) => Import();
        var cancel = new Button { Content = Loc.T("Huỷ"), MinHeight = 40, MinWidth = 90 };
        cancel.Click += (_, _) => Close();
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right };
        buttons.Children.Add(ok); buttons.Children.Add(cancel);
        var bottom = new StackPanel { Spacing = 8, Margin = new Thickness(0, 8, 0, 0) };
        bottom.Children.Add(_msg); bottom.Children.Add(buttons);
        DockPanel.SetDock(bottom, Dock.Bottom);

        var dock = new DockPanel { Margin = new Thickness(16) };
        dock.Children.Add(bottom);
        dock.Children.Add(new ScrollViewer { Content = list });
        Content = dock;

        KeyDown += (_, e) => { if (e.Key == Key.Escape) { Close(); e.Handled = true; } };
    }

    void Import()
    {
        try
        {
            var c = ReadingStore.Instance.Import(_res.Items, _over.IsChecked == true);
            _imported = true;
            string msg = Loc.TF("Đã nhập: thêm {0}, thay {1}, giữ bản đã nhập tay {2}, giống hệt {3}.", c.Added, c.Replaced, c.Kept, c.Same);
            Logger.Info("Nhập bài đọc từ file: " + msg);
            MainWindow.Current?.Toast(msg);
            Close();
        }
        catch (Exception ex) { Logger.Error("Nhập bài đọc từ file lỗi", ex); _msg.Text = Loc.T("Không nhập được: ") + ex.Message; }
    }
}
