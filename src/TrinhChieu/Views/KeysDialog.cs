using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using TrinhChieu.Services;

namespace TrinhChieu.Views;

/// <summary>12.11: bảng phím tắt (F1). Esc để đóng.</summary>
public sealed class KeysDialog : Window
{
    public KeysDialog()
    {
        Title = Loc.T("Phím tắt");
        Width = 560; Height = 560;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        var list = new StackPanel { Spacing = 6, Margin = new Thickness(20) };
        void Group(string name) => list.Children.Add(new TextBlock { Text = Loc.T(name), FontSize = 18, FontWeight = FontWeight.Bold, Margin = new Thickness(0, 8, 0, 4) });
        void Row(string key, string what) => list.Children.Add(new TextBlock { Text = $"{Loc.T(key)}:  {Loc.T(what)}", FontSize = 16, TextWrapping = TextWrapping.Wrap });

        Group("Khi chiếu");
        Row("→ / ←", "slide kế / slide trước");
        Row("Số rồi Enter", "đến slide");
        Row("Home / End", "slide đầu / slide cuối");
        Row("B hoặc .", "màn đen");
        Row("W hoặc ,", "màn trắng");
        Row(RefrainKeys.Refrain.ToString(), "về điệp khúc");
        Row("Ctrl hoặc Shift + → / ←", "bài sau / bài trước");
        Group("Khi soạn");
        Row("F5", "bắt đầu chiếu");
        Row("Nhấn đúp vào chữ", "sửa chữ tại chỗ");
        Row("Ctrl+Enter / Esc", "xong / huỷ dòng đang sửa");
        Row("L", "mở Lịch phụng vụ để chọn ngày lễ (ở màn Thư viện, khi không đang gõ chữ)");
        Row("F1", "mở bảng này");

        Content = new ScrollViewer { Content = list };
        KeyDown += (_, e) => { if (e.Key == Key.Escape) Close(); };
    }
}
