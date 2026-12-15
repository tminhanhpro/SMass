using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using TrinhChieu.Services;

namespace TrinhChieu.Views;

/// <summary>Chọn bài để đăng lên thư viện chung.</summary>
public sealed class UploadDialog : Window
{
    public UploadDialog()
    {
        Title = Loc.T("Đăng lên thư viện chung");
        Width = 520;
        Height = 560;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        var panel = new StackPanel { Margin = new Thickness(20), Spacing = 8 };
        Content = new ScrollViewer { Content = panel };
        var status = new TextBlock { TextWrapping = TextWrapping.Wrap };
        panel.Children.Add(status);
        var c = LibrarySync.Load();
        if (c.Code.Length == 0) { status.Text = Loc.T("Chưa đăng ký: bấm \"Đồng bộ tất cả\" để đăng ký trước."); return; }
        var find = new TextBox { Watermark = Loc.T("Lọc theo tên file") };
        var go = new Button { Content = Loc.T("Đăng bài đã chọn") };
        var boxes = LibraryDb.Instance.FileList()
            .Where(f => f.Path.EndsWith(".pptx", StringComparison.OrdinalIgnoreCase) && File.Exists(f.Path))
            .Select(f => new CheckBox { Content = Path.GetFileNameWithoutExtension(f.Path), Tag = f.Path }).ToList();
        find.TextChanged += (_, _) =>
        {
            string q = TextUtil(find.Text);
            foreach (var b in boxes) b.IsVisible = TextUtil(b.Content as string).Contains(q);
        };
        go.Click += async (_, _) =>
        {
            go.IsEnabled = false;
            var lines = new List<string>();
            try
            {
                var remote = await LibrarySync.ListAsync(c);
                foreach (var b in boxes.Where(b => b.IsChecked == true).ToList())
                {
                    status.Text = Loc.TF("Đang đăng: {0}", b.Content);
                    lines.Add($"{b.Content}: {await LibrarySync.UploadAsync(c, (string)b.Tag!, remote)}");
                    b.IsChecked = false;
                }
                status.Text = lines.Count == 0 ? Loc.T("Chưa chọn bài nào") : string.Join("\n", lines);
            }
            catch (Exception ex) { Logger.Error("Đăng bài lỗi", ex); status.Text = string.Join("\n", lines) + Loc.T("\nDừng: ") + ex.Message; }
            finally { go.IsEnabled = true; }
        };
        panel.Children.Add(find);
        panel.Children.Add(go);
        foreach (var b in boxes) panel.Children.Add(b);
    }

    static string TextUtil(string? s) => (s ?? "").Normalize().ToLowerInvariant();
}
