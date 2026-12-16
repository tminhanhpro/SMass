using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform;
using Avalonia.Threading;
using TrinhChieu.Services;

namespace TrinhChieu.Views;

/// <summary>Nút "Nhận diện" ở Cài đặt: hiện số màn hình thật to trên đúng màn đó trong vài giây (bấm vào là tắt).</summary>
public sealed class ScreenIdentify : Window
{
    readonly Screen _target;

    ScreenIdentify(Screen target, int number, string caption)
    {
        _target = target;
        SystemDecorations = SystemDecorations.None;
        ShowInTaskbar = false;
        ShowActivated = false;
        Topmost = true;
        CanResize = false;
        Background = new SolidColorBrush(Color.Parse("#EE0B0D1A"));
        WindowStartupLocation = WindowStartupLocation.Manual;
        Position = target.Bounds.Position;
        double sc = target.Scaling > 0 ? target.Scaling : 1;
        Width = target.Bounds.Width / sc;
        Height = target.Bounds.Height / sc;

        var num = new TextBlock { Text = number.ToString(), FontSize = 320, FontWeight = FontWeight.Bold, Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center };
        var cap = new TextBlock { Text = caption, FontSize = 30, Foreground = new SolidColorBrush(Color.Parse("#B4A9FF")), HorizontalAlignment = HorizontalAlignment.Center, TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap };
        var frame = new Border { BorderBrush = new SolidColorBrush(Color.Parse("#8B7CFF")), BorderThickness = new Thickness(10), Child = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Spacing = 8, Children = { num, cap } } };
        Content = frame;
        PointerPressed += (_, _) => Close();
        Opened += (_, _) =>
        {
            Place();
            DispatcherTimer.RunOnce(Place, TimeSpan.FromMilliseconds(250));   // Windows đặt lại toạ độ sau khi hiện, nên đặt thêm một lần
            DispatcherTimer.RunOnce(() => { try { Close(); } catch { /* đã đóng */ } }, TimeSpan.FromSeconds(4));
        };
    }

    void Place()
    {
        try
        {
            Position = _target.Bounds.Position;
            double sc = _target.Scaling > 0 ? _target.Scaling : 1;
            Width = _target.Bounds.Width / sc;
            Height = _target.Bounds.Height / sc;
        }
        catch { /* cửa sổ vừa đóng */ }
    }

    /// <summary>Hiện số của một màn hình. Bấm Nhận diện lần nữa trên màn khác thì các số hiện cùng lúc.</summary>
    public static void ShowFor(Screen target, int number, string caption)
    {
        try { new ScreenIdentify(target, number, caption).Show(); }
        catch (Exception ex) { Logger.Error("Nhận diện màn hình lỗi", ex); }
    }

    /// <summary>Khoá nhận biết một màn hình (vị trí + cỡ pixel), dùng để nhớ màn nào được bật.</summary>
    public static string Key(Screen s) => $"{s.Bounds.X},{s.Bounds.Y},{s.Bounds.Width}x{s.Bounds.Height}";
}
