using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using TrinhChieu.Services;

namespace TrinhChieu.Views;

/// <summary>12.13: bảng nhỏ trên thanh trên để đổi Tối/Sáng và màu nhấn, không phải vào Cài đặt (nên không hỏi PIN).</summary>
public partial class ShowView
{
    void OnLook(object? s, RoutedEventArgs e)
    {
        if (s is not Control anchor) return;
        var body = new StackPanel { Spacing = 8, Width = 300 };
        FillLook(body);
        new Flyout { Content = body }.ShowAt(anchor);
    }

    static void FillLook(StackPanel body)
    {
        body.Children.Clear();
        var modes = new WrapPanel();
        foreach (var (key, name) in new[] { ("Windows", "Theo máy"), ("Sang", "Sáng"), ("Toi", "Tối") })
        {
            var b = new Button { Content = Loc.T(name) };
            b.Classes.Add("chip");
            b.Classes.Set("active", ThemeService.Settings.Mode == key);
            b.Click += (_, _) => { ThemeService.SetMode(key); FillLook(body); };
            modes.Children.Add(b);
        }
        body.Children.Add(modes);

        var colors = new WrapPanel();
        foreach (var t in ThemeService.All) colors.Children.Add(Swatch(body, t.Key, t.Name, t.Accent));
        body.Children.Add(colors);

        var auto = new Button { Content = Loc.T("Tự đổi theo lịch phụng vụ"), HorizontalAlignment = HorizontalAlignment.Stretch };
        auto.Classes.Add("chip");
        auto.Classes.Set("active", ThemeService.Settings.Theme == "Auto");
        auto.Click += (_, _) => { ThemeService.SetTheme("Auto"); FillLook(body); };
        body.Children.Add(auto);
    }

    static Button Swatch(StackPanel body, string key, string name, Color color)
    {
        bool on = ThemeService.Settings.Theme == key;
        var dot = new Border
        {
            Width = 28, Height = 28, CornerRadius = new CornerRadius(14), Background = new SolidColorBrush(color),
            // không chỉ dựa vào màu: màu đang chọn có dấu ✓
            Child = new TextBlock { Text = on ? "✓" : "", Foreground = Brushes.Black, FontWeight = FontWeight.Bold, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center },
        };
        var b = new Button { Content = dot };
        b.Classes.Add("chip");
        b.Classes.Add("icon");
        b.Classes.Set("active", on);
        ToolTip.SetTip(b, Loc.T(name));
        Avalonia.Automation.AutomationProperties.SetName(b, Loc.T("Màu ") + Loc.T(name));
        b.Click += (_, _) => { ThemeService.SetTheme(key); FillLook(body); };
        return b;
    }
}
