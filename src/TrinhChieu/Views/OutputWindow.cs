using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform;
using Avalonia.Threading;
using TrinhChieu.Controls;
using TrinhChieu.Services;

namespace TrinhChieu.Views;

/// <summary>5.1: cửa sổ toàn màn hình cho tivi / máy chiếu. Chỉ có slide, không có nút nào.</summary>
public sealed class OutputWindow : Window
{
    readonly SlidePreview _slide = new();
    readonly TextBlock _coverText = new() { Foreground = Brushes.White, FontSize = 48, TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap,
        HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
    readonly Border _cover = new() { Background = Brushes.Black };

    readonly TextBlock _ticker = new() { Foreground = Brushes.White, FontWeight = FontWeight.Bold };
    readonly Canvas _strip = new() { ClipToBounds = true, IsVisible = false,
        Background = new SolidColorBrush(Color.Parse("#CC000000")), VerticalAlignment = VerticalAlignment.Bottom };
    readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(30) };
    double _x = double.MaxValue;

    /// <summary>12.11c: phím bấm khi cửa sổ này đang được chọn (lỡ bấm chuột lên tivi) được chuyển cho màn điều khiển xử lý như thường.</summary>
    public Action<KeyEventArgs>? KeyForward { get; set; }

    /// <summary>12.11c: đưa bàn phím về cửa sổ điều khiển (sau khi bấm chuột hoặc bấm phím trên màn chiếu).</summary>
    public Action? FocusBack { get; set; }

    /// <summary>5.5: chữ chạy từ phải sang trái ở đáy màn hình.</summary>
    public void ApplyTicker()
    {
        _strip.IsVisible = TickerDialog.On && TickerDialog.Message.Length > 0;
        _ticker.Text = TickerDialog.Message;
        _ticker.FontSize = TickerDialog.FontPx;
        _strip.Height = TickerDialog.FontPx * 1.5;
        _x = double.MaxValue;
        if (_strip.IsVisible) _timer.Start(); else _timer.Stop();
    }

    void Step()
    {
        _ticker.Measure(Avalonia.Size.Infinity);
        if (_x < -_ticker.DesiredSize.Width || _x > _strip.Bounds.Width) _x = _strip.Bounds.Width;
        _x -= TickerDialog.Speed * _timer.Interval.TotalSeconds;
        Canvas.SetLeft(_ticker, _x);
    }

    readonly Screen _target;

    public OutputWindow(Screen target)
    {
        _target = target;
        Title = Loc.T("SMass · Màn chiếu");
        SystemDecorations = SystemDecorations.None;
        ShowInTaskbar = false;
        ShowActivated = false;   // phím bấm vẫn thuộc màn điều khiển
        Topmost = true;
        Background = Brushes.Black;
        WindowStartupLocation = WindowStartupLocation.Manual;
        // 14.x: đặt sẵn đúng vị trí VÀ kích thước của màn hình đích (đổi từ pixel thật sang đơn vị của Avalonia), không chỉ trông vào FullScreen
        Position = target.Bounds.Position;
        double sc = target.Scaling > 0 ? target.Scaling : 1;
        Width = target.Bounds.Width / sc;
        Height = target.Bounds.Height / sc;
        _cover.Child = _coverText;
        var grid = new Grid();
        grid.Children.Add(_slide);
        grid.Children.Add(_cover);
        _strip.Children.Add(_ticker);
        grid.Children.Add(_strip);
        Content = grid;
        _timer.Tick += (_, _) => Step();
        KeyDown += (_, e) =>
        {
            try { KeyForward?.Invoke(e); }
            catch (Exception ex) { Services.Logger.Error("Chuyển phím từ màn chiếu lỗi", ex); }
            e.Handled = true;
            FocusBack?.Invoke();
        };
        PointerPressed += (_, _) => FocusBack?.Invoke();
        Closed += (_, _) => _timer.Stop();
        ApplyTicker();
        Opened += (_, _) => Cover();
    }

    /// <summary>Kéo cửa sổ lên đúng màn hình thứ hai rồi mới toàn màn hình; nếu Windows vẫn để sai chỗ thì phủ kín màn đó bằng cửa sổ không viền.</summary>
    void Cover()
    {
        Position = _target.Bounds.Position;
        Dispatcher.UIThread.Post(() =>
        {
            WindowState = WindowState.FullScreen;
            DispatcherTimer.RunOnce(Verify, TimeSpan.FromMilliseconds(500));
        }, DispatcherPriority.Background);
    }

    void Verify()
    {
        try
        {
            var now = Screens.ScreenFromWindow(this);
            bool ok = now != null && now.Bounds == _target.Bounds && WindowState == WindowState.FullScreen;
            Services.Logger.Info($"Màn chiếu: đích {_target.Bounds} x{_target.Scaling}, thực tế {now?.Bounds.ToString() ?? "?"}, vị trí {Position}, trạng thái {WindowState}, {(ok ? "ĐÚNG" : "SAI -> phủ kín bằng cửa sổ không viền")}");
            if (ok) return;
            WindowState = WindowState.Normal;
            double sc = _target.Scaling > 0 ? _target.Scaling : 1;
            Position = _target.Bounds.Position;
            Width = _target.Bounds.Width / sc;
            Height = _target.Bounds.Height / sc;
            Topmost = true;
            Position = _target.Bounds.Position;
        }
        catch (Exception ex) { Services.Logger.Error("Đặt màn chiếu lên màn hình thứ hai lỗi", ex); }
    }

    public void Update(string? image, IBrush? cover, string? coverText, bool countdown = false)
    {
        _slide.ImagePath = image;
        _cover.IsVisible = cover != null || image == null;   // chưa có ảnh thì để màn đen
        _cover.Background = cover ?? Brushes.Black;
        _coverText.Inlines ??= new InlineCollection();
        var text = cover != null ? coverText ?? "" : "";
        // 12.8: dòng cuối là đồng hồ đếm ngược thì viết thật to
        int cut = countdown ? text.LastIndexOf('\n') : -1;
        _coverText.Inlines.Clear();
        if (cut < 0) { _coverText.Inlines.Add(new Run(text)); return; }
        _coverText.Inlines.Add(new Run(text[..(cut + 1)]));
        _coverText.Inlines.Add(new Run(text[(cut + 1)..]) { FontSize = 200, FontWeight = FontWeight.Bold });
    }
}
