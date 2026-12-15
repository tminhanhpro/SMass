using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using TrinhChieu.Services;

namespace TrinhChieu.Views;

/// <summary>Cảnh báo đỏ khi tắt app: thoát hay dùng tiếp.</summary>
public sealed class ExitDialog : Window
{
    ExitDialog()
    {
        Title = Loc.T("Cảnh báo thoát");
        Width = 560;
        SizeToContent = SizeToContent.Height;
        CanResize = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        this.Bind(BackgroundProperty, this.GetResourceObservable("BgBrush"));   // cùng màu nền với app ở từng chế độ

        var stay = Make(Loc.T("TIẾP TỤC SỬ DỤNG"), "#2E7D32", "#FFFFFF");
        stay.IsDefault = true;
        stay.IsCancel = true;          // Enter hoặc Esc đều ở lại
        stay.Click += (_, _) => Close(false);
        var exit = Make(Loc.T("THOÁT APP"), "#C62828", "#FFFFFF");
        exit.Click += (_, _) => Close(true);

        var panel = new StackPanel { Margin = new Thickness(24), Spacing = 18 };
        panel.Children.Add(Text(Loc.T("⚠ BẠN MUỐN TẮT APP?"), 30, true));
        panel.Children.Add(Text(Loc.T("Nếu đang trong giờ lễ, hãy bấm TIẾP TỤC SỬ DỤNG."), 18));
        if (TrinhChieu.Services.SelfLive.IsRunning) panel.Children.Add(Text(Loc.T("App đang PHÁT TRỰC TIẾP. Thoát app là ngắt livestream."), 18, true));
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*") };
        row.Children.Add(exit);            // trái: thoát (đỏ)
        row.Children.Add(stay);            // phải: tiếp tục (xanh lá)
        exit.Margin = new Thickness(0, 0, 8, 0);
        stay.Margin = new Thickness(8, 0, 0, 0);
        Grid.SetColumn(stay, 1);
        panel.Children.Add(row);
        Content = panel;
        Opened += (_, _) => stay.Focus();
    }

    static TextBlock Text(string t, double size, bool warn = false) { var tb = new TextBlock
    {
        Text = t, FontSize = size, FontWeight = FontWeight.Bold, Foreground = warn ? new SolidColorBrush(Color.Parse("#E53935")) : null,
        TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center
    }; if (!warn) tb.Bind(TextBlock.ForegroundProperty, tb.GetResourceObservable("TextBrush")); return tb; }

    static Button Make(string t, string bg, string fg) => new()
    {
        Content = t, FontSize = 20, FontWeight = FontWeight.Bold,
        Background = new SolidColorBrush(Color.Parse(bg)), Foreground = new SolidColorBrush(Color.Parse(fg)),
        HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Center,
        Padding = new Thickness(16, 14)
    };

    public static Task<bool> AskAsync(Window owner) => new ExitDialog().ShowDialog<bool>(owner);
}
