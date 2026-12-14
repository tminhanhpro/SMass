using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace TrinhChieu.Views;

/// <summary>Cảnh báo đỏ khi tắt app: thoát hay dùng tiếp.</summary>
public sealed class ExitDialog : Window
{
    ExitDialog()
    {
        Title = "Cảnh báo thoát";
        Width = 560;
        SizeToContent = SizeToContent.Height;
        CanResize = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = new SolidColorBrush(Color.Parse("#B00020"));

        var stay = Make("TIẾP TỤC SỬ DỤNG", "#FFFFFF", "#111111");
        stay.IsDefault = true;
        stay.IsCancel = true;          // Enter hoặc Esc đều ở lại
        stay.Click += (_, _) => Close(false);
        var exit = Make("THOÁT APP", "#111111", "#FFFFFF");
        exit.Click += (_, _) => Close(true);

        var panel = new StackPanel { Margin = new Thickness(24), Spacing = 18 };
        panel.Children.Add(Text("⚠ BẠN MUỐN TẮT APP?", 30));
        panel.Children.Add(Text("Nếu đang trong giờ lễ, hãy bấm TIẾP TỤC SỬ DỤNG.", 18));
        if (TrinhChieu.Services.SelfLive.IsRunning) panel.Children.Add(Text("App đang PHÁT TRỰC TIẾP. Thoát app là ngắt livestream.", 18));
        panel.Children.Add(stay);
        panel.Children.Add(exit);
        Content = panel;
        Opened += (_, _) => stay.Focus();
    }

    static TextBlock Text(string t, double size) => new()
    {
        Text = t, FontSize = size, FontWeight = FontWeight.Bold, Foreground = Brushes.White,
        TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center
    };

    static Button Make(string t, string bg, string fg) => new()
    {
        Content = t, FontSize = 20, FontWeight = FontWeight.Bold,
        Background = new SolidColorBrush(Color.Parse(bg)), Foreground = new SolidColorBrush(Color.Parse(fg)),
        HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Center,
        Padding = new Thickness(16, 14)
    };

    public static Task<bool> AskAsync(Window owner) => new ExitDialog().ShowDialog<bool>(owner);
}
