using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform;
using TrinhChieu.Services;

namespace TrinhChieu.Views;

/// <summary>Máy có từ 3 màn hình trở lên: hỏi chiếu lên màn nào (trước đây app tự lấy màn đầu tiên, dễ chọn nhầm màn không có tivi).</summary>
public sealed class ScreenPickDialog : Window
{
    ScreenPickDialog(Screen here, IReadOnlyList<Screen> candidates)
    {
        Title = Loc.T("Chọn màn hình để chiếu");
        Width = 620;
        SizeToContent = SizeToContent.Height;
        CanResize = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        this.Bind(BackgroundProperty, this.GetResourceObservable("BgBrush"));

        var panel = new StackPanel { Margin = new Thickness(24), Spacing = 12 };
        var head = new TextBlock
        {
            Text = Loc.T("Chiếu lên màn hình nào? (App nhớ lựa chọn, lần sau tự chiếu. Muốn đổi: bấm chuột phải vào nút Màn chiếu)"),
            FontSize = 22, FontWeight = FontWeight.Bold, TextWrapping = TextWrapping.Wrap
        };
        head.Bind(TextBlock.ForegroundProperty, head.GetResourceObservable("TextBrush"));
        panel.Children.Add(head);

        int n = 0;
        foreach (var sc in candidates)
        {
            n++;
            var s = sc;
            string side = s.Bounds.X >= here.Bounds.Right ? Loc.T("bên phải màn điều khiển")
                        : s.Bounds.Right <= here.Bounds.X ? Loc.T("bên trái màn điều khiển")
                        : s.Bounds.Y >= here.Bounds.Bottom ? Loc.T("phía dưới màn điều khiển")
                        : s.Bounds.Bottom <= here.Bounds.Y ? Loc.T("phía trên màn điều khiển") : "";
            var b = new Button
            {
                Content = $"{Loc.T("Màn")} {n}: {s.Bounds.Width}×{s.Bounds.Height}  {side}".TrimEnd() + (s.IsPrimary ? "  (" + Loc.T("màn chính") + ")" : ""),
                FontSize = 20, FontWeight = FontWeight.Bold,
                HorizontalAlignment = HorizontalAlignment.Stretch, Padding = new Thickness(16, 14)
            };
            b.Click += (_, _) => Close(s);
            panel.Children.Add(b);
        }
        var cancel = new Button { Content = Loc.T("Huỷ"), FontSize = 18, HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Center, Padding = new Thickness(16, 10) };
        cancel.IsCancel = true;
        cancel.Click += (_, _) => Close(null);
        panel.Children.Add(cancel);
        Content = panel;
    }

    /// <summary>Trả về màn hình được chọn, hoặc null nếu huỷ.</summary>
    public static Task<Screen?> AskAsync(Window owner, Screen here, IReadOnlyList<Screen> candidates)
        => new ScreenPickDialog(here, candidates).ShowDialog<Screen?>(owner);
}
