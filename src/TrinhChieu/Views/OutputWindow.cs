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

    readonly Screen? _target;

    /// <summary>Máy chỉ có 1 màn hình: màn chiếu mở thành cửa sổ thường (có thanh tiêu đề, kéo được, đổi cỡ được) ngay trên màn đó.
    /// Bấm đúp vào slide hoặc bấm F11 để phóng to toàn màn hình, bấm lại để thu nhỏ.</summary>
    public bool Windowed => _target == null;

    public OutputWindow(Screen? target)
    {
        _target = target;
        Title = Loc.T("SMass · Màn chiếu");
        Background = Brushes.Black;
        WindowStartupLocation = WindowStartupLocation.Manual;
        if (target == null)
        {
            SystemDecorations = SystemDecorations.Full;
            ShowInTaskbar = true;
            CanResize = true;
            Topmost = false;
            Width = 960;
            Height = 540;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
        }
        else
        {
            SystemDecorations = SystemDecorations.None;
            ShowInTaskbar = false;
            CanResize = false;
            ShowActivated = false;   // phím bấm vẫn thuộc màn điều khiển
            Topmost = true;
            // đặt sẵn vị trí và cỡ gần đúng; vị trí chính xác (pixel thật) đặt trong Cover()
            Position = target.Bounds.Position;
            double sc = target.Scaling > 0 ? target.Scaling : 1;
            Width = target.Bounds.Width / sc;
            Height = target.Bounds.Height / sc;
        }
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
            if (!Windowed) FocusBack?.Invoke();
        };
        PointerPressed += (_, _) => { if (!Windowed) FocusBack?.Invoke(); };
        DoubleTapped += (_, _) => { if (Windowed) WindowState = WindowState == WindowState.FullScreen ? WindowState.Normal : WindowState.FullScreen; };
        Closed += (_, _) => _timer.Stop();
        ApplyTicker();
        Opened += (_, _) => Cover();
    }

    /// <summary>Làm giống app Youtube Player (chiếu được): KHÔNG dùng chế độ FullScreen, mà là cửa sổ không viền
    /// đặt đúng toạ độ + kích thước pixel thật của màn hình đích, luôn nằm trên cùng, không giành phím,
    /// và đặt lại toạ độ ngay khi cửa sổ vừa hiện (lần nữa sau 0,3 và 1 giây cho Windows ổn định).</summary>
    void Cover()
    {
        if (_target == null) return;   // chế độ cửa sổ thường: để Windows tự đặt
        Place();
        DispatcherTimer.RunOnce(Place, TimeSpan.FromMilliseconds(300));
        DispatcherTimer.RunOnce(() => { Place(); LogState(); }, TimeSpan.FromMilliseconds(1000));
    }

    void Place()
    {
        try
        {
            if (_target == null) return;
            var b = _target.Bounds;
            if (OperatingSystem.IsWindows() && TryGetPlatformHandle() is { } h && h.Handle != IntPtr.Zero)
            {
                // pixel thật, không qua đổi DPI của Avalonia (hai màn hình khác tỉ lệ thì đổi DPI dễ làm lệch cỡ)
                SetWindowPos(h.Handle, HWND_TOPMOST, b.X, b.Y, b.Width, b.Height, SWP_NOACTIVATE | SWP_SHOWWINDOW);
            }
            else
            {
                double sc = _target.Scaling > 0 ? _target.Scaling : 1;
                Position = b.Position;
                Width = b.Width / sc;
                Height = b.Height / sc;
            }
        }
        catch (Exception ex) { Services.Logger.Error("Đặt màn chiếu lên màn hình thứ hai lỗi", ex); }
    }

    void LogState()
    {
        try
        {
            if (_target == null) return;
            var now = Screens.ScreenFromWindow(this);
            Services.Logger.Info($"Màn chiếu: đích {_target.Bounds} x{_target.Scaling}, thực tế {now?.Bounds.ToString() ?? "?"}, vị trí {Position}, cỡ {Bounds.Size} x{RenderScaling}, {(now != null && now.Bounds == _target.Bounds ? "ĐÚNG màn hình" : "SAI màn hình")}");
        }
        catch { /* chỉ để ghi log */ }
    }

    static readonly IntPtr HWND_TOPMOST = new(-1);
    const uint SWP_NOACTIVATE = 0x0010, SWP_SHOWWINDOW = 0x0040;
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int x, int y, int cx, int cy, uint flags);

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
