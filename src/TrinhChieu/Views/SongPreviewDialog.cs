using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using TrinhChieu.Services;

namespace TrinhChieu.Views;

/// <summary>12.3e: "Xem trước" trên thẻ bài: hiện lời của bài (đọc từ file, mỗi slide cách nhau một dòng trống). Đóng trả về true nếu bấm "+ Vào lễ".</summary>
public sealed class SongPreviewDialog : Window
{
    SongPreviewDialog(SongRow song, string body, string note)
    {
        Title = "Xem trước · " + song.Title;
        Width = 640; Height = 620; MinWidth = 420; MinHeight = 360;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        var head = new TextBlock { Text = song.Title, FontSize = 20, FontWeight = FontWeight.Bold, TextWrapping = TextWrapping.Wrap };
        var info = new TextBlock { Text = note, Opacity = 0.7, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 10) };
        var text = new TextBox
        {
            Text = body, IsReadOnly = true, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, FontSize = 18,
        };
        var add = new Button { Content = "+ Vào lễ" };
        add.Classes.Add("chip"); add.Classes.Add("active");
        add.Click += (_, _) => Close(true);
        var close = new Button { Content = "Đóng" };
        close.Classes.Add("chip");
        close.Click += (_, _) => Close(false);
        var bar = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 10, 0, 0) };
        bar.Children.Add(add);
        bar.Children.Add(close);

        var top = new StackPanel(); top.Children.Add(head); top.Children.Add(info);
        var root = new Grid { RowDefinitions = new RowDefinitions("Auto,*,Auto"), Margin = new Thickness(16) };
        Grid.SetRow(top, 0); Grid.SetRow(text, 1); Grid.SetRow(bar, 2);
        root.Children.Add(top); root.Children.Add(text); root.Children.Add(bar);
        Content = root;
        KeyDown += (_, e) => { if (e.Key == Key.Escape) Close(false); };
    }

    /// <summary>Đọc lời ở nền rồi mở hộp. Trả về true nếu người dùng bấm "+ Vào lễ".</summary>
    public static async Task<bool> ShowAsync(Window owner, SongRow song)
    {
        string path = song.Files.Length > 0 ? song.Files[0].Path : "";
        string body, note;
        if (path.Length == 0 || !File.Exists(path)) { body = ""; note = "Bài này không còn file trên máy."; }
        else
        {
            var r = await Task.Run(() => DeckText.Extract(path));
            body = r.Body;
            note = r.Status switch
            {
                "ok" => "Lời đọc từ file (chỉ để xem; sửa chữ ở màn chiếu bằng nhấn đúp trên xem trước).",
                "empty" => "File không có chữ (có thể toàn hình).",
                "ppt" => "File .ppt hoặc .pps cũ chưa đọc được lời. Đưa bài vào lễ để xem bằng PowerPoint.",
                _ => "Không đọc được file (hỏng hoặc không phải .pptx, .ppsx).",
            };
        }
        return await new SongPreviewDialog(song, body, note).ShowDialog<bool>(owner);
    }
}
