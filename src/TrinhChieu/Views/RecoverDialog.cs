using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using TrinhChieu.Services;

namespace TrinhChieu.Views;

/// <summary>13.3: lần mở app sau khi tắt đột ngột mà còn bản làm việc chưa chép về file gốc thì hỏi khôi phục.
/// Không tự làm gì: mặc định là "Để sau" (Esc) nên không đụng tới file nào nếu người dùng chưa quyết.</summary>
public sealed class RecoverDialog : Window
{
    public enum Choice { Later, Recover, Discard }

    RecoverDialog(IReadOnlyList<WorkCopy.Orphan> items)
    {
        Title = Loc.T("Có chỗ sửa chưa lưu");
        Width = 600;
        SizeToContent = SizeToContent.Height;
        CanResize = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        var panel = new StackPanel { Margin = new Thickness(20), Spacing = 12 };
        panel.Children.Add(new TextBlock
        {
            Text = items.Count == 1 ? Loc.T("Lần trước app tắt khi bạn đang sửa một file trong PowerPoint, chỗ sửa chưa được lưu vào file gốc:")
                                    : Loc.TF("Lần trước app tắt khi bạn đang sửa {0} file trong PowerPoint, chỗ sửa chưa được lưu vào file gốc:", items.Count),
            TextWrapping = TextWrapping.Wrap, FontWeight = FontWeight.SemiBold
        });
        foreach (var o in items.Take(8))
            panel.Children.Add(new TextBlock
            {
                Text = "• " + Path.GetFileName(o.Original) + (o.OriginalChanged ? Loc.T("  (file gốc đã bị đổi, bản sửa sẽ lưu thành file mới)") : ""),
                TextWrapping = TextWrapping.Wrap
            });
        if (items.Count > 8) panel.Children.Add(new TextBlock { Text = Loc.TF("… và {0} file nữa", items.Count - 8), Opacity = 0.7 });
        panel.Children.Add(new TextBlock
        {
            Text = Loc.T("Khôi phục: chép chỗ sửa vào file gốc (app sao lưu file gốc trước, giữ 3 bản cũ). \"Để sau\" không đụng tới file nào, lần mở app sau sẽ hỏi lại."),
            TextWrapping = TextWrapping.Wrap, Opacity = 0.8
        });

        var recover = Make(Loc.T("Khôi phục"), Choice.Recover);
        var discard = Make(Loc.T("Bỏ chỗ sửa dở"), Choice.Discard);
        var later = Make(Loc.T("Để sau"), Choice.Later);
        later.IsCancel = true;
        recover.IsDefault = false;   // Enter không tự ghi đè: phải chủ động bấm
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right };
        row.Children.Add(later);
        row.Children.Add(discard);
        row.Children.Add(recover);
        panel.Children.Add(row);
        Content = panel;
        Opened += (_, _) => later.Focus();
    }

    Button Make(string text, Choice c)
    {
        var b = new Button { Content = text, Padding = new Thickness(16, 8) };
        b.Click += (_, _) => Close(c);
        return b;
    }

    public static Task<Choice> AskAsync(Window owner, IReadOnlyList<WorkCopy.Orphan> items) =>
        new RecoverDialog(items).ShowDialog<Choice>(owner);
}
