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
    DispatcherTimer? _toastTimer;

    public MainWindow()
    {
        InitializeComponent();
        Current = this;
        ThemeService.Changed += ApplyFont;
        ApplyFont();
        Navigate("show");
    }

    private void InitializeComponent() => AvaloniaXamlLoader.Load(this);

    void ApplyFont() => FontSize = 14 * ThemeService.Scale;

    public void Navigate(string page)
    {
        if (page == "set") _settings.Refresh();
        Host.Content = page switch { "lib" => _lib, "set" => _settings, _ => _show };
    }

    public void Toast(string msg)
    {
        ToastText.Text = msg;
        ToastBox.IsVisible = true;
        _toastTimer?.Stop();
        _toastTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2.8) };
        _toastTimer.Tick += (_, _) => { ToastBox.IsVisible = false; _toastTimer?.Stop(); };
        _toastTimer.Start();
    }
}
