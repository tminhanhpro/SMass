using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using TrinhChieu.Services;

namespace TrinhChieu.Views;

/// <summary>Cửa sổ gõ, sửa chữ của slide đang chọn. Trả về true nếu đã lưu.</summary>
public sealed class SlideEditDialog : Window
{
    SlideEditDialog(string path, int slideId, List<SlideEditor.Line> lines)
    {
        Title = "Gõ chữ trong app";
        Width = 760; Height = 600;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        var back = new Button { Content = "← QUAY LẠI" };
        back.Classes.Add("back");
        back.Click += (_, _) => Close(false);
        var save = new Button { Content = "LƯU", FontSize = 18, FontWeight = FontWeight.Bold,
            Padding = new Thickness(30, 12), HorizontalAlignment = HorizontalAlignment.Right };
        var error = new TextBlock { Foreground = Brushes.Red, FontSize = 16, FontWeight = FontWeight.Bold, TextWrapping = TextWrapping.Wrap };

        var list = new StackPanel { Spacing = 8 };
        var boxes = new List<(SlideEditor.Line Line, TextBox Box)>();
        foreach (var line in lines)
        {
            var box = new TextBox { Text = line.Text, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, FontSize = 18, IsReadOnly = line.OldFont };
            boxes.Add((line, box));
            list.Children.Add(box);
            if (line.OldFont) list.Children.Add(new TextBlock { Text = "Dòng trên dùng font cũ (VNI/TCVN3): hãy sửa trong PowerPoint." });
        }
        if (lines.Count == 0) list.Children.Add(new TextBlock { Text = "Slide này không có chữ để sửa." });

        save.Click += (_, _) =>
        {
            var changes = boxes.Where(b => !b.Line.OldFont && (b.Box.Text ?? "").Replace("\r", "") != b.Line.Text)
                .ToDictionary(b => b.Line.Index, b => b.Box.Text ?? "");
            if (changes.Count == 0) { Close(false); return; }
            try
            {
                BackupService.Backup(path);
                SlideEditor.Write(path, slideId, changes);
                Close(true);
            }
            catch (IOException ex) { Logger.Error("Lưu chữ lỗi", ex); error.Text = "KHÔNG LƯU ĐƯỢC. Hãy đóng file trong PowerPoint rồi bấm LƯU lại."; }
            catch (Exception ex) { Logger.Error("Lưu chữ lỗi", ex); error.Text = "KHÔNG LƯU ĐƯỢC: " + ex.Message; }
        };

        var top = new DockPanel();
        DockPanel.SetDock(back, Avalonia.Controls.Dock.Left);
        top.Children.Add(back);
        top.Children.Add(save);
        var root = new DockPanel { Margin = new Thickness(16) };
        DockPanel.SetDock(top, Avalonia.Controls.Dock.Top);
        DockPanel.SetDock(error, Avalonia.Controls.Dock.Bottom);
        root.Children.Add(top);
        root.Children.Add(error);
        root.Children.Add(new ScrollViewer { Content = list, Margin = new Thickness(0, 8) });
        Content = root;
    }

    public static Task<bool> EditAsync(Window owner, string path, int slideId) =>
        new SlideEditDialog(path, slideId, SlideEditor.Read(path, slideId)).ShowDialog<bool>(owner);
}
