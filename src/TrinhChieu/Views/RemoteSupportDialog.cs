using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using TrinhChieu.Services;

namespace TrinhChieu.Views;

/// <summary>Hướng dẫn tải HopToDesk và gửi ID, mật khẩu cho nhóm hỗ trợ.</summary>
public sealed class RemoteSupportDialog : Window
{
    const string Page = "https://www.hoptodesk.com/vi";

    static readonly string[] Steps =
    {
        "1.  Bấm TẢI HOPTODESK. Ở trang vừa mở, chọn Windows (64-bit) để tải file về.",
        "2.  Mở file vừa tải (thường nằm trong thư mục Downloads). Nếu Windows hỏi có cho chạy không, chọn Yes (Có).",
        "3.  Có thể dùng ngay, không bắt buộc cài. Muốn cài hẳn vào máy thì bấm nút Cài đặt (Install) trong cửa sổ HopToDesk.",
        "4.  Trên cửa sổ HopToDesk có ID và Mật khẩu của máy này. Chụp hình hoặc chép lại cả hai.",
        "5.  Gửi ID và Mật khẩu vào nhóm hỗ trợ (Zalo hoặc Facebook), rồi để máy bật, chờ người hỗ trợ kết nối.",
    };

    RemoteSupportDialog(Action zalo, Action facebook)
    {
        Title = Loc.T("Hỗ trợ từ xa");
        Width = 620;
        SizeToContent = SizeToContent.Height;
        CanResize = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        this.Bind(BackgroundProperty, this.GetResourceObservable("BgBrush"));

        var panel = new StackPanel { Margin = new Thickness(24), Spacing = 12 };
        panel.Children.Add(Text(Loc.T("🖥 HỖ TRỢ TỪ XA"), 24, true));
        foreach (var s in Steps) panel.Children.Add(Text(Loc.T(s), 15));
        panel.Children.Add(Text(Loc.T("⚠ Ai có ID và Mật khẩu đều điều khiển được máy. Chỉ cho người quản trị nhóm hỗ trợ kết nối, và tắt HopToDesk ngay khi hỗ trợ xong."), 15, true));
        panel.Children.Add(Btn("⬇  TẢI HOPTODESK", "#6A1B9A", () =>
        {
            try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Page) { UseShellExecute = true }); }
            catch (Exception ex) { Logger.Error("Mở trang HopToDesk lỗi", ex); panel.Children.Add(Text(Loc.T("Không mở được. Hãy tự mở địa chỉ này: ") + Page, 15, true)); }
        }));
        panel.Children.Add(Btn("💬  MỞ NHÓM ZALO", "#0068FF", zalo));
        panel.Children.Add(Btn("👥  MỞ NHÓM FACEBOOK", "#1877F2", facebook));
        var close = Btn("ĐÓNG", "#757575", Close);
        close.IsCancel = true;
        panel.Children.Add(close);
        Content = new ScrollViewer { Content = panel, MaxHeight = 700 };
    }

    static TextBlock Text(string t, double size, bool bold = false)
    {
        var tb = new TextBlock { Text = t, FontSize = size, TextWrapping = TextWrapping.Wrap, FontWeight = bold ? FontWeight.Bold : FontWeight.Normal };
        tb.Bind(TextBlock.ForegroundProperty, tb.GetResourceObservable("TextBrush"));
        return tb;
    }

    static Button Btn(string text, string bg, Action run)
    {
        var b = new Button
        {
            Content = Loc.T(text), FontSize = 16, FontWeight = FontWeight.Bold, Padding = new Thickness(14, 10),
            Background = new SolidColorBrush(Color.Parse(bg)), Foreground = Brushes.White,
            HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Center,
        };
        b.Click += (_, _) => run();
        return b;
    }

    public static Task ShowAsync(Window owner, Action zalo, Action facebook) => new RemoteSupportDialog(zalo, facebook).ShowDialog(owner);
}
