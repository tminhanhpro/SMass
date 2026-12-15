using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using TrinhChieu.Services;

namespace TrinhChieu.Views;

/// <summary>4.7: hỏi khi bài trong gói trùng tên bài trong máy. true = dùng bản trong máy, false = bản trong gói, null = hủy.</summary>
public sealed class ClashDialog : Window
{
    ClashDialog(IEnumerable<string> titles)
    {
        Title = Loc.T("Bài trùng");
        Width = 520;
        SizeToContent = SizeToContent.Height;
        CanResize = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        var panel = new StackPanel { Margin = new Thickness(20), Spacing = 12 };
        panel.Children.Add(new TextBlock { TextWrapping = TextWrapping.Wrap,
            Text = Loc.T("Máy này có bài cùng tên nhưng nội dung khác:\n• ") + string.Join("\n• ", titles) + Loc.T("\n\nLễ này dùng bản nào? File trong máy không bị đè.") });
        Add(panel, Loc.T("Dùng bản trong gói"), false);
        Add(panel, Loc.T("Dùng bản trong máy"), true);
        Add(panel, Loc.T("Hủy"), null);
        Content = panel;
    }

    void Add(StackPanel p, string text, bool? result)
    {
        var b = new Button { Content = text };
        b.Click += (_, _) => Close(result);
        p.Children.Add(b);
    }

    public static Task<bool?> AskAsync(Window owner, IEnumerable<string> titles) => new ClashDialog(titles).ShowDialog<bool?>(owner);
}
