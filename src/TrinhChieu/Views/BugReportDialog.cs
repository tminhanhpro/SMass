using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using TrinhChieu.Services;

namespace TrinhChieu.Views;

/// <summary>
/// Nút "Gửi báo lỗi": hiện cửa sổ nêu các trường hợp cần lưu file lỗi để gửi kèm, có nút "Lưu file lỗi" và nút "Mở nhóm Zalo".
/// Bấm "Mở nhóm Zalo" thì trước hết hiện lời nhắc: nhắn rõ lỗi thế nào và gửi kèm hình chụp màn hình, rồi mới mở nhóm.
/// </summary>
public sealed class BugReportDialog : Window
{
    const string ZaloGroup = "https://zalo.me/g/jiikzmlezhbxzyqcndyg";
    const string FacebookGroup = "https://m.me/cm/BlWEEX8AgMbtoBTa/?send_source=cm:copy_invite_link";

    static readonly string[] Cases =
    {
        Loc.T("App bị treo, đơ, tự tắt, hoặc hiện bảng báo lỗi màu đỏ."),
        Loc.T("Màn chiếu không lên, hiện sai, đen màn, hoặc bấm GO không được."),
        Loc.T("Slide sai chữ, mất hình, mất bài, hoặc mở file PowerPoint không được."),
        Loc.T("Phát trực tiếp bị đứt, mất tiếng hoặc mất hình."),
        Loc.T("Sửa chữ không lưu được, hoặc thư viện bài bị mất, bị lỗi dữ liệu."),
        Loc.T("Bất cứ lỗi nào mà bạn không rõ vì sao."),
    };

    readonly StackPanel _main = new() { Spacing = 14 };
    readonly StackPanel _notice = new() { Spacing = 14, IsVisible = false };
    readonly TextBlock _status = new() { TextWrapping = TextWrapping.Wrap, FontSize = 15, FontWeight = FontWeight.SemiBold };
    readonly TextBlock _noticeWarn = new() { TextWrapping = TextWrapping.Wrap, FontSize = 15, FontWeight = FontWeight.Bold, IsVisible = false, Foreground = new SolidColorBrush(Color.Parse("#E53935")) };
    Button _save = null!;
    bool _saved;

    BugReportDialog()
    {
        Title = Loc.T("Gửi báo lỗi");
        Width = 640;
        SizeToContent = SizeToContent.Height;
        CanResize = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        this.Bind(BackgroundProperty, this.GetResourceObservable("BgBrush"));

        BuildMain();
        BuildNotice();
        var root = new StackPanel { Margin = new Thickness(24) };
        root.Children.Add(_main);
        root.Children.Add(_notice);
        Content = new ScrollViewer { Content = root, VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto, MaxHeight = 720 };
    }

    void BuildMain()
    {
        _main.Children.Add(Text(Loc.T("🐞 GỬI BÁO LỖI"), 26, true));
        _main.Children.Add(Text(Loc.T("Khi app gặp sự cố, hãy báo cho nhóm hỗ trợ để được sửa nhanh."), 16));
        _main.Children.Add(Text(Loc.T("Các trường hợp CẦN lưu file lỗi để gửi kèm:"), 17, true));
        var list = new StackPanel { Spacing = 5, Margin = new Thickness(8, 0, 0, 0) };
        foreach (var c in Cases) list.Children.Add(Text("•  " + c, 15));
        _main.Children.Add(list);
        _main.Children.Add(Text(Loc.T("File lỗi chỉ gồm nhật ký hoạt động và thông tin máy. Không có mật khẩu, khoá luồng, mã PIN hay file bài của bạn."), 14, muted: true));

        _save = Make(Loc.T("💾  LƯU FILE LỖI"), "#1565C0", "#FFFFFF");
        _save.Click += async (_, _) => await SaveAsync();
        var zalo = Make(Loc.T("💬  MỞ NHÓM ZALO"), "#0068FF", "#FFFFFF");
        zalo.Click += (_, _) => { _main.IsVisible = false; _noticeWarn.IsVisible = !_saved; _notice.IsVisible = true; };
        var face = Make(Loc.T("👥  MỞ NHÓM FACEBOOK"), "#1877F2", "#FFFFFF");
        face.Click += (_, _) => Open(FacebookGroup);
        var remote = Make(Loc.T("🖥  HỖ TRỢ TỪ XA"), "#6A1B9A", "#FFFFFF");
        remote.Click += (_, _) => RemoteSupportDialog.ShowAsync(this, () => Open(ZaloGroup), () => Open(FacebookGroup));
        var close = Make(Loc.T("ĐÓNG"), "#757575", "#FFFFFF");
        close.IsCancel = true;
        close.Click += (_, _) => Close();

        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*") };
        _save.Margin = new Thickness(0, 0, 6, 0);
        zalo.Margin = new Thickness(6, 0, 0, 0);
        row.Children.Add(_save);
        row.Children.Add(zalo);
        Grid.SetColumn(zalo, 1);
        _main.Children.Add(row);
        var row2 = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*") };
        remote.Margin = new Thickness(0, 0, 6, 0);
        face.Margin = new Thickness(6, 0, 0, 0);
        row2.Children.Add(remote);
        row2.Children.Add(face);
        Grid.SetColumn(face, 1);
        _main.Children.Add(row2);
        _main.Children.Add(_status);
        _main.Children.Add(close);
    }

    void BuildNotice()
    {
        _notice.Children.Add(Text(Loc.T("TRƯỚC KHI VÀO NHÓM ZALO"), 24, true));
        _notice.Children.Add(Text(Loc.T("Xin bạn nhắn thật rõ cho mọi người biết bạn gặp lỗi gì, để được giúp nhanh. Bạn cứ kể ngắn gọn các ý sau:"), 16));
        var list = new StackPanel { Spacing = 8, Margin = new Thickness(8, 0, 0, 0) };
        list.Children.Add(Text(Loc.T("1.  Bạn đang làm gì thì bị lỗi (ví dụ: đang bấm GO ở phần Bài hát nhập lễ)."), 15));
        list.Children.Add(Text(Loc.T("2.  App bị sao (ví dụ: đứng hình, hiện chữ đỏ, màn chiếu bị đen, không nghe tiếng)."), 15));
        list.Children.Add(Text(Loc.T("3.  Lỗi xảy ra mỗi lần hay thỉnh thoảng, và là lần đầu hay đã bị nhiều lần."), 15));
        _notice.Children.Add(list);
        _notice.Children.Add(Text(Loc.T("📷 Nếu được, hãy chụp hình màn hình chỗ bị lỗi (bấm phím Windows + Shift + S, hoặc chụp màn hình bằng điện thoại) rồi gửi kèm vào nhóm. Càng nhiều hình càng dễ tìm ra lỗi."), 15, true));
        _notice.Children.Add(Text(Loc.T("📎 Nhớ gửi kèm file lỗi đã lưu vào nhóm."), 15));
        _notice.Children.Add(_noticeWarn);
        _noticeWarn.Text = Loc.T("Bạn chưa lưu file lỗi. Hãy bấm QUAY LẠI, chọn LƯU FILE LỖI trước rồi mới mở nhóm Zalo.");

        var open = Make(Loc.T("ĐÃ HIỂU, MỞ ZALO"), "#0068FF", "#FFFFFF");
        open.IsDefault = true;
        open.Click += (_, _) => OpenZalo();
        var back = Make(Loc.T("QUAY LẠI"), "#757575", "#FFFFFF");
        back.IsCancel = true;
        back.Click += (_, _) => { _notice.IsVisible = false; _main.IsVisible = true; };
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*") };
        back.Margin = new Thickness(0, 0, 6, 0);
        open.Margin = new Thickness(6, 0, 0, 0);
        row.Children.Add(back);
        row.Children.Add(open);
        Grid.SetColumn(open, 1);
        _notice.Children.Add(row);
    }

    async Task SaveAsync()
    {
        _save.IsEnabled = false;
        try
        {
            var file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                Title = Loc.T("Lưu file báo lỗi"),
                SuggestedFileName = BugReport.SuggestedName(),
                DefaultExtension = "zip",
                FileTypeChoices = new[] { new FilePickerFileType("File zip") { Patterns = new[] { "*.zip" } } },
            });
            if (file == null) return;
            var (zip, logs) = await Task.Run(BugReport.Build);
            await using (var st = await file.OpenWriteAsync()) await st.WriteAsync(zip);
            _saved = true;
            _status.Foreground = new SolidColorBrush(Color.Parse("#2E7D32"));
            _status.Text = Loc.TF("✔ Đã lưu file lỗi ({0} ngày nhật ký). Bấm MỞ NHÓM ZALO rồi gửi file này vào nhóm.", logs);
        }
        catch (Exception ex)
        {
            Logger.Error("Tạo file báo lỗi lỗi", ex);
            _status.Foreground = new SolidColorBrush(Color.Parse("#E53935"));
            _status.Text = Loc.T("Không tạo được file báo lỗi: ") + ex.Message;
        }
        finally { _save.IsEnabled = true; }
    }

    void OpenZalo()
    {
        try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(ZaloGroup) { UseShellExecute = true }); Close(); }
        catch (Exception ex)
        {
            Logger.Error("Mở nhóm Zalo lỗi", ex);
            _noticeWarn.Text = Loc.T("Không mở được Zalo. Hãy tự mở Zalo và vào nhóm hỗ trợ: ") + ZaloGroup;
            _noticeWarn.IsVisible = true;
        }
    }

    void Open(string url)
    {
        try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(url) { UseShellExecute = true }); }
        catch (Exception ex)
        {
            Logger.Error("Mở liên kết lỗi: " + url, ex);
            _status.Foreground = new SolidColorBrush(Color.Parse("#E53935"));
            _status.Text = Loc.T("Không mở được. Hãy tự mở địa chỉ này: ") + url;
        }
    }

    TextBlock Text(string t, double size, bool bold = false, bool muted = false)
    {
        var tb = new TextBlock { Text = t, FontSize = size, TextWrapping = TextWrapping.Wrap, FontWeight = bold ? FontWeight.Bold : FontWeight.Normal };
        if (muted) tb.Opacity = 0.7;
        tb.Bind(TextBlock.ForegroundProperty, tb.GetResourceObservable("TextBrush"));
        return tb;
    }

    static Button Make(string t, string bg, string fg) => new()
    {
        Content = t, FontSize = 17, FontWeight = FontWeight.Bold,
        Background = new SolidColorBrush(Color.Parse(bg)), Foreground = new SolidColorBrush(Color.Parse(fg)),
        HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Center,
        Padding = new Thickness(14, 12)
    };

    public static Task ShowAsync(Window owner) => new BugReportDialog().ShowDialog(owner);
}
