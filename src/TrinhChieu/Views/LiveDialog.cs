using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using TrinhChieu.Services;

namespace TrinhChieu.Views;

/// <summary>8.3: bắt đầu / dừng phát và chuyển cảnh OBS.</summary>
public sealed class LiveDialog : Window
{
    readonly StackPanel _panel = new() { Margin = new Thickness(20), Spacing = 8 };
    readonly TextBlock _status = new() { TextWrapping = TextWrapping.Wrap };
    readonly Action<bool> _streaming;

    /// <param name="streaming">báo cho màn chính bắt đầu / dừng đếm giờ (5.9)</param>
    public LiveDialog(Action<bool> streaming)
    {
        _streaming = streaming;
        Title = Loc.T("Phát trực tiếp (OBS)");
        Width = 420;
        Height = 560;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Content = new ScrollViewer { Content = _panel };
        _panel.Children.Add(_status);
        Opened += async (_, _) => await Load();
    }

    Button Add(Panel p, string text, Func<Task> run)
    {
        var b = new Button { Content = text };
        b.Click += async (_, _) =>
        {
            b.IsEnabled = false;
            try { await run(); }
            catch (Exception ex) { Logger.Error("Lệnh OBS lỗi", ex); _status.Text = ex.Message; }
            finally { b.IsEnabled = true; }
        };
        p.Children.Add(b);
        return b;
    }

    async Task Load()
    {
        var ticker = new CheckBox { Content = Loc.T("Chữ chạy trên livestream") };
        Add(_panel, Loc.T("Tạo cảnh SMass / cập nhật chữ chạy"), async () =>
        {
            await ObsSlides.SetupAsync(ticker.IsChecked == true, TickerDialog.Message);
            _status.Text = Loc.T("Đã cập nhật cảnh SMass trong OBS");
        });
        _panel.Children.Add(ticker);

        // Bắt đầu và dừng đều phải bấm hai lần để tránh lỡ tay trong giờ lễ
        bool armed = false;
        Button go = null!;
        go = Add(_panel, Loc.T("Bắt đầu / dừng phát"), async () =>
        {
            bool on = (await ObsClient.Request("GetStreamStatus")).GetProperty("outputActive").GetBoolean();
            if (on) { if (!await ConfirmOffDialog.AskLiveAsync(this)) return; }
            else if (!armed) { armed = true; go.Content = Loc.T("Bấm lần nữa để BẮT ĐẦU PHÁT"); return; }
            armed = false;
            go.Content = Loc.T("Bắt đầu / dừng phát");
            await ObsClient.Request(on ? "StopStream" : "StartStream");
            _streaming(!on);
            _status.Text = on ? Loc.T("Đã dừng phát") : Loc.T("Đã bắt đầu phát");
        });

        var self = new Button { Content = Loc.T("Phát bằng app (không cần OBS): YouTube, Facebook") };
        self.Click += (_, _) => new SelfLiveDialog().Show(this);
        _panel.Children.Add(self);

        var dev = new Button { Content = Loc.T("Máy quay và micro cho chế độ tự phát (không cần OBS)") };
        dev.Click += (_, _) => new LiveDeviceDialog().ShowDialog(this);
        _panel.Children.Add(dev);

        var guide = new Button { Content = Loc.T("Hướng dẫn phát YouTube + Facebook cùng lúc") };
        guide.Click += (_, _) => new MultiStreamGuide().ShowDialog(this);
        _panel.Children.Add(guide);

        try
        {
            var list = await ObsClient.Request("GetSceneList");
            _panel.Children.Add(new TextBlock { Text = Loc.T("Chuyển cảnh:") });
            foreach (var sc in list.GetProperty("scenes").EnumerateArray().Reverse())
            {
                string name = sc.GetProperty("sceneName").GetString()!;
                Add(_panel, name, () => ObsClient.Request("SetCurrentProgramScene", new { sceneName = name }));
            }
        }
        catch (Exception ex) { Logger.Error("Không kết nối OBS", ex); _status.Text = Loc.T("Chưa kết nối được OBS. Vào Cài đặt > Livestream. ") + ex.Message; }
    }
}
