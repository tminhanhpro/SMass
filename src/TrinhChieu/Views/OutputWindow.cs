using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using TrinhChieu.Controls;

namespace TrinhChieu.Views;

/// <summary>5.1: cửa sổ toàn màn hình cho tivi / máy chiếu. Chỉ có slide, không có nút nào.</summary>
public sealed class OutputWindow : Window
{
    readonly SlidePreview _slide = new();
    readonly TextBlock _coverText = new() { Foreground = Brushes.White, FontSize = 48,
        HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
    readonly Border _cover = new() { Background = Brushes.Black };

    readonly TextBlock _ticker = new() { Foreground = Brushes.White, FontWeight = FontWeight.Bold };
    readonly Canvas _strip = new() { ClipToBounds = true, IsVisible = false,
        Background = new SolidColorBrush(Color.Parse("#CC000000")), VerticalAlignment = VerticalAlignment.Bottom };
    readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(30) };
    double _x = double.MaxValue;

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

    public OutputWindow(PixelPoint at)
    {
        Title = "SMass · Màn chiếu";
        SystemDecorations = SystemDecorations.None;
        ShowInTaskbar = false;
        ShowActivated = false;   // phím bấm vẫn thuộc màn điều khiển
        Topmost = true;
        Background = Brushes.Black;
        WindowStartupLocation = WindowStartupLocation.Manual;
        Position = at;
        _cover.Child = _coverText;
        var grid = new Grid();
        grid.Children.Add(_slide);
        grid.Children.Add(_cover);
        _strip.Children.Add(_ticker);
        grid.Children.Add(_strip);
        Content = grid;
        _timer.Tick += (_, _) => Step();
        Closed += (_, _) => _timer.Stop();
        ApplyTicker();
        Opened += (_, _) => WindowState = WindowState.FullScreen;
    }

    public void Update(string? image, IBrush? cover, string? coverText)
    {
        _slide.ImagePath = image;
        _cover.IsVisible = cover != null || image == null;   // chưa có ảnh thì để màn đen
        _cover.Background = cover ?? Brushes.Black;
        _coverText.Text = cover != null ? coverText : "";
    }
}
