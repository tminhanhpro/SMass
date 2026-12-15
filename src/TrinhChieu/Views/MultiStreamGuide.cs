using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using TrinhChieu.Services;

namespace TrinhChieu.Views;

/// <summary>8.4: hướng dẫn phát đồng thời YouTube và Facebook bằng plugin nhiều luồng RTMP của OBS.
/// App không giữ khoá luồng: khoá chỉ nhập trong OBS.</summary>
public sealed class MultiStreamGuide : Window
{
    const string PluginPage = "https://github.com/sorayuki/obs-multi-rtmp/releases";

    public MultiStreamGuide()
    {
        Title = Loc.T("Phát YouTube và Facebook cùng lúc");
        Width = 560; Height = 640;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        var p = new StackPanel { Margin = new Thickness(20), Spacing = 10 };
        void H(string t) => p.Children.Add(new TextBlock { Text = t, FontWeight = FontWeight.Bold, FontSize = 16, Margin = new Thickness(0, 8, 0, 0) });
        void T(string t) => p.Children.Add(new SelectableTextBlock { Text = t, TextWrapping = TextWrapping.Wrap });

        T(Loc.T("OBS chỉ phát được một luồng. Muốn phát YouTube và Facebook cùng lúc, cài thêm plugin \"Multiple RTMP outputs\" (obs-multi-rtmp). Làm một lần, các Chúa nhật sau chỉ bấm phát."));

        H(Loc.T("1. Cài plugin"));
        T(Loc.T("Bấm nút bên dưới để mở trang tải, chọn file cài đặt cho Windows (đuôi .exe hoặc .zip, theo hướng dẫn trên trang). Đóng OBS trước khi cài, cài xong mở lại OBS."));
        var open = new Button { Content = Loc.T("Mở trang tải plugin") };
        open.Click += (_, _) =>
        {
            try { Process.Start(new ProcessStartInfo(PluginPage) { UseShellExecute = true }); }
            catch (Exception ex) { Logger.Error("Không mở được trang plugin", ex); }
        };
        p.Children.Add(open);

        H(Loc.T("2. Luồng chính: YouTube"));
        T(Loc.T("Trong OBS: Cài đặt > Luồng (Stream) > Dịch vụ: YouTube - RTMPS, dán Khoá luồng (Stream key) lấy ở YouTube Studio > Phát trực tiếp. Luồng chính này là luồng mà nút \"Bắt đầu / dừng phát\" của app điều khiển."));

        H(Loc.T("3. Thêm Facebook vào plugin"));
        T(Loc.T("Trong OBS mở menu Dock (hoặc Docks / Bố cục), bật \"Multiple output\" (tên có thể khác theo phiên bản). Trong khung này bấm \"Thêm đích mới\", chọn Facebook (hoặc Custom) rồi nhập:\n• Máy chủ (Server): rtmps://live-api-s.facebook.com:443/rtmp/\n• Khoá luồng (Stream key): lấy ở Facebook > Tạo video trực tiếp > Phần mềm phát trực tiếp.\nKhoá luồng Facebook thường chỉ dùng được cho một buổi, nên mỗi Chúa nhật có thể phải dán khoá mới."));

        H(Loc.T("4. Phát"));
        T(Loc.T("Bấm \"Bắt đầu phát\" trong app (hoặc trong OBS) để phát YouTube. Facebook chạy theo khung plugin: nếu plugin có ô đồng bộ với luồng chính thì bật ô đó, nếu không thì bấm bắt đầu ở đích Facebook. Dừng thì làm ngược lại và kiểm tra cả hai nơi đã dừng."));

        H(Loc.T("Lưu ý"));
        T(Loc.T("• Mỗi nơi phát tốn một luồng tải lên: băng thông upload cần gấp đôi (ví dụ 2 luồng 720p khoảng 2 × 4 Mbps). Wi-Fi nhà thờ yếu thì dùng dây mạng, hoặc hạ chất lượng.\n• Máy yếu thì mã hóa hai luồng nặng hơn; phần chiếu trong nhà thờ luôn được ưu tiên.\n• Thử phát riêng tư (YouTube: Không công khai, Facebook: Chỉ mình tôi) vài phút trước lễ.\n• Không gửi ảnh chụp có hiện khoá luồng cho ai. SMass không lưu khoá luồng."));

        var close = new Button { Content = Loc.T("Đóng"), Margin = new Thickness(0, 8, 0, 0) };
        close.Click += (_, _) => Close();
        p.Children.Add(close);

        Content = new ScrollViewer { Content = p };
    }
}
