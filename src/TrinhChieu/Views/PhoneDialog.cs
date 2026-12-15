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
    bool _showViewCode;   // 13.4g: hiện mã QR chỉ xem

    public PhoneDialog()
    {
        Title = Loc.T("Điều khiển bằng điện thoại");
        Width = 440;
        SizeToContent = SizeToContent.Height;
        CanResize = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        MaxHeight = 700;   // màn 1366x768: có hai mã QR nên cho cuộn
        Content = new ScrollViewer { Content = _panel, VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto };
        Build();
    }

    void Build()
    {
        _panel.Children.Clear();
        string? ip = RemoteServer.LocalIp();
        if (ip == null) { Text(Loc.T("Máy chưa vào mạng Wi-Fi hoặc mạng dây nên chưa tạo được mã.")); return; }
        string url = $"http://{ip}:{RemoteServer.Port}/?k={RemoteServer.Token}";
        Text(Loc.T("Điện thoại vào cùng Wi-Fi với máy này rồi quét mã:"));
        AddQr(url, 300);
        // 13.4g: mã QR riêng cho người chỉ xem (không bấm được gì trên màn chiếu)
        var viewBtn = new Button { Content = new TextBlock { Text = _showViewCode ? Loc.T("Ẩn mã QR chỉ xem") : Loc.T("Mã QR chỉ xem (cho người phụ trách livestream, ca đoàn)"), TextWrapping = TextWrapping.Wrap } };
        viewBtn.Click += (_, _) => { _showViewCode = !_showViewCode; Build(); };
        _panel.Children.Add(viewBtn);
        if (_showViewCode)
        {
            string vurl = $"http://{ip}:{RemoteServer.Port}/?k={RemoteServer.ViewToken}";
            Text(Loc.T("Mã này chỉ cho xem slide, tên bài, đồng hồ và danh sách lễ. Điện thoại quét mã này không điều khiển được gì, kể cả khi tự sửa địa chỉ. Bấm \"Ngắt mọi điện thoại\" thì cả hai mã đổi mới."));
            AddQr(vurl, 220);
        }
        _panel.Children.Add(new TextBlock { Text = Loc.T("Điện thoại đang nối"), FontWeight = FontWeight.SemiBold });
        var phones = RemoteServer.Phones();
        if (phones.Count == 0) Text(Loc.T("Chưa có điện thoại nào nối (hoặc đã quá 2 phút không thấy)."));
        foreach (var ph in phones)
        {
            var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto,Auto") };
            string mode = ph.ByViewCode ? Loc.T("Chỉ xem (mã QR chỉ xem)") : ph.ViewOnly ? Loc.T("Chỉ xem") : Loc.T("Điều khiển");
            row.Children.Add(new TextBlock
            {
                Text = Loc.TF("{0} · {1} · nối từ {2:HH:mm}, thấy lần cuối {3} giây trước", ph.Name.Length > 0 ? ph.Name : Loc.T("Điện thoại"), mode, ph.First, (int)(DateTime.Now - ph.Last).TotalSeconds),
                TextWrapping = TextWrapping.Wrap, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center
            });
            string id = ph.Id;
            var perm = new Button { Content = ph.ViewOnly ? Loc.T("Cho điều khiển") : Loc.T("Chỉ xem"), Margin = new Thickness(6, 0, 0, 0) };
            if (ph.ByViewCode)
            {
                perm.IsEnabled = false;
                ToolTip.SetTip(perm, Loc.T("Máy này vào bằng mã QR chỉ xem. Muốn cho điều khiển, bảo họ quét mã QR điều khiển ở trên."));
            }
            else
            {
                ToolTip.SetTip(perm, ph.ViewOnly ? Loc.T("Cho điện thoại này bấm được Tới, Lui, Màn đen... trên màn chiếu.") : Loc.T("Điện thoại này chỉ xem được, bấm nút không có tác dụng."));
                perm.Click += (_, _) => { RemoteServer.SetViewOnly(id, !ph.ViewOnly); Build(); };
            }
            Grid.SetColumn(perm, 1);
            row.Children.Add(perm);
            var one = new Button { Content = Loc.T("Ngắt"), Margin = new Thickness(6, 0, 0, 0) };
            Grid.SetColumn(one, 2);
            one.Click += (_, _) => { RemoteServer.Disconnect(id); Build(); };
            row.Children.Add(one);
            _panel.Children.Add(row);
        }
        var refresh = new Button { Content = Loc.T("Làm mới danh sách") };
        refresh.Click += (_, _) => Build();
        _panel.Children.Add(refresh);
        var cut = new Button { Content = Loc.T("Ngắt mọi điện thoại") };
        cut.Click += (_, _) => { RemoteServer.DisconnectAll(); Build(); };
        _panel.Children.Add(cut);
        Text(Loc.T("Quét được mà không mở được trang? Windows Firewall đang chặn:\n1. Khi Windows hỏi, đánh dấu \"Private networks\" rồi bấm \"Allow access\".\n2. Lỡ bấm Cancel: mở Start, gõ \"Allow an app through Windows Firewall\" > Change settings > tìm SMass, đánh dấu Private.\n3. Wi-Fi nhà thờ phải để là mạng Private: Settings > Network & Internet > Wi-Fi > tên mạng > Private."));
    }

    void AddQr(string url, int size)
    {
        using var gen = new QRCodeGenerator();
        using var qr = gen.CreateQrCode(url, QRCodeGenerator.ECCLevel.M);
        var png = new PngByteQRCode(qr).GetGraphic(10);
        _panel.Children.Add(new Image { Source = new Bitmap(new MemoryStream(png)), Width = size, Height = size });
        _panel.Children.Add(new SelectableTextBlock { Text = url, TextWrapping = TextWrapping.Wrap, FontSize = 12 });
    }

    void Text(string t) => _panel.Children.Add(new TextBlock { Text = t, TextWrapping = TextWrapping.Wrap });
}
