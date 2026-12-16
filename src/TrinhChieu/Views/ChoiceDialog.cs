using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using TrinhChieu.Services;

namespace TrinhChieu.Views;

/// <summary>Hộp hỏi: một câu, vài nút xếp dọc. Trả về số thứ tự nút đã bấm (0, 1, 2...), -1 = đóng hộp / bấm Esc.
/// Dùng cho: chọn nguồn file thay phần lễ (máy tính / thư viện) và popup khi chữ tràn khung.</summary>
public sealed class ChoiceDialog : Window
{
    ChoiceDialog(string title, string message, string[] buttons)
    {
        Title = title;
        Width = 520;
        SizeToContent = SizeToContent.Height;
        CanResize = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        var panel = new StackPanel { Margin = new Thickness(20), Spacing = 10 };
        panel.Children.Add(new TextBlock { Text = message, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 6) });
        for (int i = 0; i < buttons.Length; i++)
        {
            int index = i;
            var b = new Button
            {
                Content = buttons[i],
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Center,
            };
            b.Classes.Add("chip");
            if (i == 0) b.Classes.Add("active");
            b.Click += (_, _) => Close(index);
            panel.Children.Add(b);
        }
        Content = panel;
        KeyDown += (_, e) => { if (e.Key == Key.Escape) { e.Handled = true; Close(null); } };
    }

    public static async Task<int> AskAsync(Window owner, string title, string message, params string[] buttons)
    {
        int? r = await new ChoiceDialog(title, message, buttons).ShowDialog<int?>(owner);
        return r ?? -1;
    }
}
