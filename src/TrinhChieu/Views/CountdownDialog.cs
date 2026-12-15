using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using TrinhChieu.Services;

namespace TrinhChieu.Views;

/// <summary>12.8: chọn giờ lễ và lời nhắc. Trả về (giờ "HH:mm", lời nhắc); giờ rỗng = tắt đếm ngược; null = huỷ.</summary>
public sealed class CountdownDialog : Window
{
    public sealed record Result(string Time, string Note);

    CountdownDialog(string time, string note)
    {
        Title = Loc.T("Đếm ngược trước lễ");
        Width = 440;
        SizeToContent = SizeToContent.Height;
        CanResize = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        var timeBox = new TextBox { Watermark = Loc.T("Giờ bắt đầu lễ, ví dụ 17:30"), Text = time };
        var noteBox = new TextBox { AcceptsReturn = true, Height = 110, TextWrapping = TextWrapping.Wrap,
            Watermark = Loc.T("Lời nhắc, mỗi dòng một dòng trên màn hình"), Text = note.Length > 0 ? note : Loc.T("Xin tắt chuông điện thoại") };
        var error = new TextBlock { TextWrapping = TextWrapping.Wrap };

        Button Make(string text, Action run)
        {
            var b = new Button { Content = text };
            b.Classes.Add("chip");
            b.Click += (_, _) => run();
            return b;
        }
        var bar = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right };
        bar.Children.Add(Make(Loc.T("Tắt đếm ngược"), () => Close(new Result("", ""))));
        bar.Children.Add(Make(Loc.T("Huỷ"), () => Close(null)));
        bar.Children.Add(Make(Loc.T("Đồng ý"), () =>
        {
            if (Countdown.Normalize(timeBox.Text) is not { } t) { error.Text = Loc.T("Giờ chưa đúng. Gõ dạng 17:30"); return; }
            Close(new Result(t, (noteBox.Text ?? "").Replace("\r\n", "\n").Trim()));
        }));

        var body = new StackPanel { Spacing = 10, Margin = new Thickness(18) };
        body.Children.Add(timeBox);
        body.Children.Add(noteBox);
        body.Children.Add(error);
        body.Children.Add(bar);
        Content = body;
    }

    public static Task<Result?> AskAsync(Window owner, string time, string note) => new CountdownDialog(time, note).ShowDialog<Result?>(owner);
}
