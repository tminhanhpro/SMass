using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace TrinhChieu.Views;

/// <summary>5.5: nội dung, tốc độ, cỡ chữ của chữ chạy trên tivi.</summary>
public sealed class TickerDialog : Window
{
    public static string Message = "";
    public static double Speed = 120, FontPx = 40;
    public static bool On;

    TickerDialog()
    {
        Title = "Chữ chạy";
        Width = 640; SizeToContent = SizeToContent.Height;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        var back = new Button { Content = "← QUAY LẠI" };
        back.Classes.Add("back");
        back.Click += (_, _) => Close();
        var text = new TextBox { Text = Message, Watermark = "Nội dung thông báo", FontSize = 18 };
        var speed = new Slider { Minimum = 40, Maximum = 300, Value = Speed };
        var size = new Slider { Minimum = 20, Maximum = 90, Value = FontPx };
        var on = new CheckBox { Content = "BẬT chữ chạy trên tivi", IsChecked = true, FontSize = 18 };
        var save = new Button { Content = "ÁP DỤNG", FontSize = 18, FontWeight = FontWeight.Bold, Padding = new Thickness(30, 12) };
        save.Click += (_, _) =>
        {
            Message = (text.Text ?? "").Replace('\r', ' ').Replace('\n', ' ').Trim();
            Speed = speed.Value; FontPx = size.Value; On = on.IsChecked == true;
            Close();
        };

        var p = new StackPanel { Margin = new Thickness(16), Spacing = 10 };
        foreach (Control c in new Control[] { back, text, new TextBlock { Text = "Tốc độ" }, speed,
                     new TextBlock { Text = "Cỡ chữ" }, size, on, save })
            p.Children.Add(c);
        Content = p;
    }

    public static Task ShowAsync(Window owner) => new TickerDialog().ShowDialog(owner);
}
