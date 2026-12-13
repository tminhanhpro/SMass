using Avalonia.Controls;
using Avalonia.Markup.Xaml;
using Avalonia.Threading;
using TrinhChieu.Services;

namespace TrinhChieu.Views;

public partial class MainWindow : Window
{
    public static MainWindow? Current { get; private set; }

    readonly ShowView _show = new();
    readonly LibraryView _lib = new();
    readonly SettingsView _settings = new();
    readonly PasteView _paste = new();
    DispatcherTimer? _toastTimer;

    public MainWindow()
    {
        InitializeComponent();
        Current = this;
        ThemeService.Changed += ApplyFont;
        ApplyFont();
        Navigate("show");
        if (Program.StartupNotice is { } notice)   // 3.9: vừa khôi phục thư viện ở lần mở này
            DispatcherTimer.RunOnce(() => Toast(notice, 14), TimeSpan.FromSeconds(1));
    }

    private void InitializeComponent() => AvaloniaXamlLoader.Load(this);

    void ApplyFont() => FontSize = 14 * ThemeService.Scale;

    bool _exitConfirmed, _askingExit;

    // Người dùng bấm X hoặc Alt+F4 thì luôn hỏi; app tự đóng hoặc Windows tắt máy thì không chặn.
    protected override async void OnClosing(WindowClosingEventArgs e)
    {
        base.OnClosing(e);
        if (_exitConfirmed || e.IsProgrammatic || e.CloseReason != WindowCloseReason.WindowClosing) return;
        e.Cancel = true;
        if (_askingExit) return;
        _askingExit = true;
        try
        {
            if (await ExitDialog.AskAsync(this)) { _exitConfirmed = true; Close(); }
        }
        catch (Exception ex) { Logger.Error("Hộp hỏi thoát lỗi", ex); _exitConfirmed = true; Close(); }
        finally { _askingExit = false; }
    }

    public async Task ShowOrderAsync(ServiceOrder order)
    {
        Navigate("show");
        await _show.LoadOrderAsync(order);
    }

    public void Navigate(string page)
    {
        if (page == "set") { _ = OpenSettingsAsync(); return; }   // 3.11: Cài đặt có thể hỏi PIN
        Host.Content = page switch { "lib" => _lib, "paste" => _paste, _ => _show };
    }

    bool _askingPin;

    async Task OpenSettingsAsync()
    {
        if (_askingPin) return;
        _askingPin = true;
        try
        {
            if (!await PinDialog.AllowAsync(this, "mở Cài đặt")) return;
            _settings.Refresh();
            Host.Content = _settings;
        }
        catch (Exception ex) { Logger.Error("Không mở được Cài đặt", ex); }
        finally { _askingPin = false; }
    }

    public void Toast(string msg, double seconds = 2.8)
    {
        ToastText.Text = msg;
        ToastBox.IsVisible = true;
        _toastTimer?.Stop();
        _toastTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(seconds) };
        _toastTimer.Tick += (_, _) => { ToastBox.IsVisible = false; _toastTimer?.Stop(); };
        _toastTimer.Start();
    }
}
