using Avalonia.Interactivity;
using Avalonia.Media;
using TrinhChieu.Services;

namespace TrinhChieu.Views;

/// <summary>Nút "Đang Lễ": bật (đỏ) thì chặn thoát app.</summary>
public partial class ShowView
{
    /// <summary>true = đang trong thánh lễ, không cho thoát app.</summary>
    public static bool MassOn { get; private set; }

    async void OnMassToggle(object? s, RoutedEventArgs e)
    {
        if (MassOn && (MainWindow.Current is not { } owner || !await ConfirmOffDialog.AskMassAsync(owner))) { Focus(); return; }
        MassOn = !MassOn;
        MassBtn.Content = Loc.T(MassOn ? "● Đang Lễ: BẬT" : "Đang Lễ: TẮT");
        var brush = new SolidColorBrush(Color.Parse(MassOn ? "#C62828" : "#2E7D32"));
        MassBtn.Background = brush;
        foreach (var key in new[] { "ButtonBackgroundPointerOver", "ButtonBackgroundPressed" }) MassBtn.Resources[key] = brush;
        foreach (var key in new[] { "ButtonForegroundPointerOver", "ButtonForegroundPressed" }) MassBtn.Resources[key] = Brushes.White;
        MainWindow.Current?.Toast(MassOn ? "Đang Lễ: đã khoá, không thoát được app" : "Đã tắt Đang Lễ, có thể thoát app", 5);
        Focus();   // trả bàn phím về màn chiếu
    }

    public void InitMassButton()
    {
        foreach (var key in new[] { "ButtonBackgroundPointerOver", "ButtonBackgroundPressed" }) MassBtn.Resources[key] = MassBtn.Background;
        foreach (var key in new[] { "ButtonForegroundPointerOver", "ButtonForegroundPressed" }) MassBtn.Resources[key] = Brushes.White;
    }
}
