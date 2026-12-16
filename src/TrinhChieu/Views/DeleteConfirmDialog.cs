using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using TrinhChieu.Services;

namespace TrinhChieu.Views;

/// <summary>Xác nhận xoá nhiều bài khỏi thư viện, hỏi HAI lần với hai hộp khác nhau:
/// lần 1 nói rõ sẽ xoá gì và không xoá gì; lần 2 (màu đỏ) nhắc lần cuối, không hoàn tác được. Esc hoặc nút giữ lại là huỷ.</summary>
public sealed class DeleteConfirmDialog : Window
{
    DeleteConfirmDialog(string heading, string detail, string names, string keepText, string goText, string goColor, string badge)
    {
        Title = Loc.T("Xác nhận xoá");
        Width = 600;
        SizeToContent = SizeToContent.Height;
        CanResize = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        this.Bind(BackgroundProperty, this.GetResourceObservable("BgBrush"));

        var keep = Make(keepText, "#2E7D32");
        keep.IsDefault = true;
        keep.IsCancel = true;           // Enter hoặc Esc đều giữ lại, tránh lỡ tay xoá
        keep.Click += (_, _) => Close(false);
        var go = Make(goText, goColor);
        go.Click += (_, _) => Close(true);

        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*") };
        go.Margin = new Thickness(0, 0, 7, 0);
        keep.Margin = new Thickness(7, 0, 0, 0);
        row.Children.Add(go);
        row.Children.Add(keep);
        Grid.SetColumn(keep, 1);

        var step = new Border
        {
            Background = new SolidColorBrush(Color.Parse(goColor)), CornerRadius = new CornerRadius(8), Padding = new Thickness(12, 4),
            HorizontalAlignment = HorizontalAlignment.Center,
            Child = new TextBlock { Text = badge, Foreground = Brushes.White, FontWeight = FontWeight.Bold, FontSize = 14 }
        };

        var panel = new StackPanel { Margin = new Thickness(26), Spacing = 14 };
        panel.Children.Add(step);
        panel.Children.Add(Text(heading, 26, FontWeight.Bold, true));
        panel.Children.Add(Text(detail, 17, FontWeight.Normal, false));
        if (names.Length > 0)
        {
            var box = new Border { CornerRadius = new CornerRadius(8), BorderThickness = new Thickness(1), Padding = new Thickness(12, 8), Child = Text(names, 14, FontWeight.Normal, false, true) };
            box.Bind(Border.BackgroundProperty, box.GetResourceObservable("PanelBrush"));
            box.Bind(Border.BorderBrushProperty, box.GetResourceObservable("BorderBrush"));
            panel.Children.Add(box);
        }
        panel.Children.Add(row);
        Content = panel;
        Opened += (_, _) => keep.Focus();
    }

    static TextBlock Text(string t, double size, FontWeight w, bool center, bool muted = false)
    {
        var tb = new TextBlock { Text = t, FontSize = size, FontWeight = w, TextWrapping = TextWrapping.Wrap, TextAlignment = center ? TextAlignment.Center : TextAlignment.Left };
        tb.Bind(TextBlock.ForegroundProperty, tb.GetResourceObservable(muted ? "MutedBrush" : "TextBrush"));
        return tb;
    }

    static Button Make(string t, string bg) => new()
    {
        Content = t, FontSize = 17, FontWeight = FontWeight.Bold,
        Background = new SolidColorBrush(Color.Parse(bg)), Foreground = Brushes.White,
        HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Center,
        Padding = new Thickness(14, 13), Cursor = new Cursor(StandardCursorType.Hand)
    };

    /// <param name="titles">Tên các bài sẽ xoá (hiện vài bài đầu).</param>
    /// <param name="all">true = xoá toàn bộ thư viện (lời nhắc mạnh hơn).</param>
    public static async Task<bool> AskAsync(Window owner, IReadOnlyList<string> titles, bool all)
    {
        int n = titles.Count;
        string sample = string.Join("\n", titles.Take(8).Select(t => "• " + t)) + (n > 8 ? "\n" + Loc.TF("… và {0} bài nữa", n - 8) : "");

        // Lần 1: nói rõ sẽ xoá gì, không xoá gì
        string h1 = all ? Loc.TF("Xoá TẤT CẢ {0} bài khỏi thư viện?", n) : Loc.TF("Xoá {0} bài đã chọn khỏi thư viện?", n);
        string d1 = Loc.T("Các bài này sẽ biến mất khỏi danh sách trong app, kèm mùa, phần lễ và ngày hát đã ghi.")
            + "\n\n" + Loc.T("File .pptx trên máy KHÔNG bị xoá. Muốn có lại bài, bấm \"Nhập file / thư mục\".");
        if (!await new DeleteConfirmDialog(h1, d1, sample, Loc.T("HUỶ, GIỮ LẠI"), Loc.T("TIẾP TỤC"), "#B26A00", Loc.T("BƯỚC 1 / 2")).ShowDialog<bool>(owner)) return false;

        // Lần 2: nhắc lần cuối
        string h2 = all ? Loc.TF("⚠ LẦN CUỐI: xoá sạch {0} bài?", n) : Loc.TF("⚠ LẦN CUỐI: xoá {0} bài?", n);
        string d2 = all
            ? Loc.T("Thư viện sẽ TRỐNG hoàn toàn. Việc này không hoàn tác được.")
            : Loc.T("Việc này không hoàn tác được. Nếu chưa chắc, hãy bấm GIỮ LẠI.");
        string go = all ? Loc.TF("XOÁ SẠCH {0} BÀI", n) : Loc.TF("XOÁ {0} BÀI", n);
        return await new DeleteConfirmDialog(h2, d2, "", Loc.T("GIỮ LẠI"), go, "#C62828", Loc.T("BƯỚC 2 / 2 · XÁC NHẬN CUỐI")).ShowDialog<bool>(owner);
    }
}
