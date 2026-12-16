using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using TrinhChieu.Services;

namespace TrinhChieu.Views;

/// <summary>Hỏi lại trước khi tắt "Đang Lễ" hoặc dừng phát trực tiếp (cùng kiểu cảnh báo tắt app).</summary>
public sealed class ConfirmOffDialog : Window
{
    ConfirmOffDialog(string title, string detail, string offText)
    {
        Title = Loc.T("Xác nhận");
        Width = 560;
        SizeToContent = SizeToContent.Height;
        CanResize = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        this.Bind(BackgroundProperty, this.GetResourceObservable("BgBrush"));

        var stay = Make(Loc.T("GIỮ NGUYÊN"), "#2E7D32");
        stay.IsDefault = true;
        stay.IsCancel = true;          // Enter hoặc Esc đều giữ nguyên
        stay.Click += (_, _) => Close(false);
        var off = Make(Loc.T(offText), "#C62828");
        off.Click += (_, _) => Close(true);

        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*") };
        off.Margin = new Thickness(0, 0, 8, 0);
        stay.Margin = new Thickness(8, 0, 0, 0);
        row.Children.Add(off);
        row.Children.Add(stay);
        Grid.SetColumn(stay, 1);

        Content = new StackPanel { Margin = new Thickness(24), Spacing = 18, Children = { Text(Loc.T(title), 28), Text(Loc.T(detail), 18), row } };
        Opened += (_, _) => stay.Focus();
    }

    static TextBlock Text(string t, double size)
    {
        var tb = new TextBlock { Text = t, FontSize = size, FontWeight = FontWeight.Bold, TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center };
        tb.Bind(TextBlock.ForegroundProperty, tb.GetResourceObservable("TextBrush"));
        return tb;
    }

    static Button Make(string t, string bg) => new()
    {
        Content = t, FontSize = 19, FontWeight = FontWeight.Bold,
        Background = new SolidColorBrush(Color.Parse(bg)), Foreground = Brushes.White,
        HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Center,
        Padding = new Thickness(16, 14)
    };

    public static Task<bool> AskMassAsync(Window owner) => new ConfirmOffDialog("⚠ BẠN MUỐN TẮT \"ĐANG LỄ\"?",
        "Tắt rồi thì app có thể bị thoát. Nếu đang trong giờ lễ, hãy bấm GIỮ NGUYÊN.", "TẮT ĐANG LỄ").ShowDialog<bool>(owner);

    public static Task<bool> AskLiveAsync(Window owner) => new ConfirmOffDialog("⚠ BẠN MUỐN DỪNG PHÁT TRỰC TIẾP?",
        "Người đang xem sẽ mất hình và tiếng ngay.", "DỪNG PHÁT").ShowDialog<bool>(owner);
}
