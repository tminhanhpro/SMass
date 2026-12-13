using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using QRCoder;
using TrinhChieu.Services;

namespace TrinhChieu.Views;

/// <summary>6.1: mã QR để điện thoại kết nối. Không khoá màn điều khiển.</summary>
public sealed class PhoneDialog : Window
{
    readonly StackPanel _panel = new() { Margin = new Thickness(20), Spacing = 12 };

    public PhoneDialog()
    {
        Title = "Điều khiển bằng điện thoại";
        Width = 440;
        SizeToContent = SizeToContent.Height;
        CanResize = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Content = _panel;
        Build();
    }

    void Build()
    {
        _panel.Children.Clear();
        string? ip = RemoteServer.LocalIp();
        if (ip == null) { Text("Máy chưa vào mạng Wi-Fi hoặc mạng dây nên chưa tạo được mã."); return; }
        string url = $"http://{ip}:{RemoteServer.Port}/?k={RemoteServer.Token}";
        using var gen = new QRCodeGenerator();
        using var qr = gen.CreateQrCode(url, QRCodeGenerator.ECCLevel.M);
        var png = new PngByteQRCode(qr).GetGraphic(10);
        Text("Điện thoại vào cùng Wi-Fi với máy này rồi quét mã:");
        _panel.Children.Add(new Image { Source = new Bitmap(new MemoryStream(png)), Width = 300, Height = 300 });
        _panel.Children.Add(new SelectableTextBlock { Text = url, TextWrapping = TextWrapping.Wrap, FontSize = 12 });
        var cut = new Button { Content = "Ngắt mọi điện thoại" };
        cut.Click += (_, _) => { RemoteServer.DisconnectAll(); Build(); };
        _panel.Children.Add(cut);
        Text("Quét được mà không mở được trang? Windows Firewall đang chặn:\n1. Khi Windows hỏi, đánh dấu \"Private networks\" rồi bấm \"Allow access\".\n2. Lỡ bấm Cancel: mở Start, gõ \"Allow an app through Windows Firewall\" > Change settings > tìm SMass, đánh dấu Private.\n3. Wi-Fi nhà thờ phải để là mạng Private: Settings > Network & Internet > Wi-Fi > tên mạng > Private.");
    }

    void Text(string t) => _panel.Children.Add(new TextBlock { Text = t, TextWrapping = TextWrapping.Wrap });
}
