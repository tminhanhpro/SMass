using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using TrinhChieu.Services;

namespace TrinhChieu.Views;

/// <summary>9.4c: hộp đo lệch tiếng/hình. Trả về số mili giây phải làm trễ tiếng (null nếu đóng mà không chọn).</summary>
public sealed class AvSyncDialog : Window
{
    readonly TextBlock _say = new() { TextWrapping = TextWrapping.Wrap };
    readonly WrapPanel _frames = new() { Orientation = Orientation.Horizontal };
    readonly Button _start = new() { Content = Loc.T("Bắt đầu đo"), Padding = new Thickness(16, 10) };
    readonly Button _use = new() { Content = Loc.T("Dùng số này"), IsEnabled = false };
    readonly string _work = Path.Combine(Path.GetTempPath(), "TrinhChieu-do-" + Guid.NewGuid().ToString("N")[..8]);
    int _delay;

    public AvSyncDialog()
    {
        Title = Loc.T("Đo lệch tiếng và hình");
        Width = 720; Height = 600;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        _say.Text = Loc.T("Đứng trước máy quay, gần micro. Bấm \"Bắt đầu đo\", đợi 3 giây rồi vỗ tay MỘT cái thật to, hai tay nằm trong khung hình. Đo mất khoảng 15 giây.");
        var close = new Button { Content = Loc.T("Đóng") };
        var bottom = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { _start, _use, close } };
        var root = new DockPanel { Margin = new Thickness(16) };
        DockPanel.SetDock(_say, Dock.Top); DockPanel.SetDock(bottom, Dock.Bottom);
        root.Children.Add(_say); root.Children.Add(bottom);
        root.Children.Add(new ScrollViewer { Content = _frames, Margin = new Thickness(0, 12) });
        Content = root;
        close.Click += (_, _) => Close(null);
        _use.Click += (_, _) => Close((int?)_delay);
        _start.Click += async (_, _) => await MeasureAsync();
        Closed += (_, _) => Cleanup();
    }

    async Task MeasureAsync()
    {
        _start.IsEnabled = false; _use.IsEnabled = false;
        try
        {
            Cleanup();
            _say.Text = Loc.T("Đang thu... đợi 3 giây rồi vỗ tay một cái.");
            var probe = await Task.Run(FfmpegInfo.Check);
            if (probe.Path == null) { _say.Text = probe.Note; return; }
            var cfg = LiveSetup.Load();
            var r = await Task.Run(() => LiveSync.Measure(probe.Path, cfg, _work));
            if (r.Error.Length > 0) { _say.Text = r.Error; return; }
            _say.Text = Loc.T("Bấm vào khung hình ĐẦU TIÊN mà hai bàn tay đã chạm nhau.");
            foreach (var f in r.Frames)
            {
                var frame = f;
                var b = new Button { Padding = new Thickness(2), Margin = new Thickness(0, 0, 4, 4), Content = new Image { Source = new Bitmap(frame.Path), Width = 156 } };
                b.Click += (_, _) =>
                {
                    _delay = LiveSync.DelayMs(frame.Seconds, r.Heard);
                    _use.IsEnabled = true;
                    foreach (var other in _frames.Children.OfType<Button>()) other.BorderThickness = new Thickness(0);
                    b.BorderThickness = new Thickness(3); b.BorderBrush = Brushes.Orange;
                    _say.Text = _delay == 0 ? Loc.T("Tiếng và hình khớp nhau.")
                        : _delay > 0 ? Loc.TF("Hình chậm hơn tiếng {0} ms: khi phát sẽ làm trễ tiếng {0} ms.", _delay)
                        : Loc.TF("Tiếng chậm hơn hình {0} ms: khi phát sẽ cho tiếng sớm lên {0} ms.", -_delay);
                };
                _frames.Children.Add(b);
            }
        }
        catch (Exception ex) { Logger.Error("Hộp đo lệch tiếng/hình lỗi", ex); _say.Text = Loc.T("Lỗi: ") + ex.Message; }
        finally { _start.IsEnabled = true; _start.Content = Loc.T("Đo lại"); }
    }

    void Cleanup()
    {
        foreach (var img in _frames.Children.OfType<Button>().Select(b => b.Content).OfType<Image>()) (img.Source as IDisposable)?.Dispose();
        _frames.Children.Clear();
        try { if (Directory.Exists(_work)) Directory.Delete(_work, true); } catch { /* file còn bị giữ: bỏ */ }
    }
}
