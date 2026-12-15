using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using TrinhChieu.Services;

namespace TrinhChieu.Views;

/// <summary>13.6e: nhập "Lễ riêng của giáo xứ" (ví dụ lễ bổn mạng): ngày và tháng cố định mỗi năm, tên, bậc, màu áo lễ.
/// Lưu vào settings.json; lễ riêng không đè Tam nhật, Tuần Thánh, bát nhật, Chúa nhật Vọng/Chay/Phục Sinh và các lễ của Lịch chung
/// (Chúa nhật chỉ nhường lễ riêng bậc Lễ trọng hoặc Lễ kính). Bấm "Lưu" mới ghi; Esc hoặc "Huỷ" thì không đổi gì.</summary>
public sealed class CustomDaysDialog : Window
{
    sealed class Row
    {
        public TextBox Day = new() { Width = 56, Watermark = Loc.T("Ngày"), MaxLength = 2 };
        public TextBox Month = new() { Width = 56, Watermark = Loc.T("Tháng"), MaxLength = 2 };
        public TextBox Name = new() { MinWidth = 220, Watermark = Loc.T("Tên lễ, ví dụ Lễ bổn mạng giáo xứ") };
        public ComboBox Rank = new() { ItemsSource = LiturgyDay.CustomRanks, ItemTemplate = Loc.Items, MinWidth = 120 };
        public ComboBox Color = new() { ItemsSource = LiturgyDay.CustomColors, ItemTemplate = Loc.Items, MinWidth = 90 };
        public Control Panel = null!;
    }

    readonly List<Row> _rows = new();
    readonly StackPanel _list = new() { Spacing = 8 };
    readonly TextBlock _msg = new() { TextWrapping = TextWrapping.Wrap, Foreground = new SolidColorBrush(Color.Parse("#E5534B")) };
    bool _saved;

    public bool Saved => _saved;

    public CustomDaysDialog()
    {
        Title = Loc.T("Lễ riêng của giáo xứ");
        Width = 760; Height = 520; MinWidth = 620;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        foreach (var c in ThemeService.Settings.CustomDays) AddRow(c);

        var intro = new TextBlock
        {
            Text = Loc.T("Lễ riêng lặp lại mỗi năm vào cùng ngày tháng (ví dụ lễ bổn mạng). Chủ dự án nhập theo lịch chính thức của giáo phận."),
            TextWrapping = TextWrapping.Wrap, Opacity = 0.8,
        };
        var add = new Button { Content = Loc.T("+ Thêm lễ"), MinHeight = 40 };
        add.Click += (_, _) => { AddRow(new CustomDayEntry { Month = DateTime.Today.Month, Day = DateTime.Today.Day }); };
        var save = new Button { Content = Loc.T("Lưu"), MinHeight = 40, MinWidth = 90 };
        save.Click += (_, _) => Save();
        var cancel = new Button { Content = Loc.T("Huỷ"), MinHeight = 40, MinWidth = 90 };
        cancel.Click += (_, _) => Close();

        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right };
        buttons.Children.Add(save); buttons.Children.Add(cancel);

        var bottom = new StackPanel { Spacing = 8, Margin = new Thickness(0, 8, 0, 0) };
        bottom.Children.Add(_msg);
        bottom.Children.Add(buttons);
        DockPanel.SetDock(bottom, Dock.Bottom);

        var top = new StackPanel { Spacing = 8, Margin = new Thickness(0, 0, 0, 8) };
        top.Children.Add(intro);
        top.Children.Add(add);
        DockPanel.SetDock(top, Dock.Top);

        var dock = new DockPanel { Margin = new Thickness(16) };
        dock.Children.Add(top);
        dock.Children.Add(bottom);
        dock.Children.Add(new ScrollViewer { Content = _list });
        Content = dock;

        KeyDown += (_, e) => { if (e.Key == Key.Escape) { Close(); e.Handled = true; } };
    }

    void AddRow(CustomDayEntry c)
    {
        var r = new Row();
        r.Day.Text = c.Day > 0 ? c.Day.ToString() : "";
        r.Month.Text = c.Month > 0 ? c.Month.ToString() : "";
        r.Name.Text = c.Name;
        r.Rank.SelectedItem = LiturgyDay.CustomRanks.Contains(c.Rank) ? c.Rank : LiturgyDay.CustomRanks[1];
        r.Color.SelectedItem = LiturgyDay.CustomColors.Contains(c.Color) ? c.Color : LiturgyDay.CustomColors[0];
        Avalonia.Automation.AutomationProperties.SetName(r.Day, Loc.T("Ngày của lễ riêng"));
        Avalonia.Automation.AutomationProperties.SetName(r.Month, Loc.T("Tháng của lễ riêng"));
        Avalonia.Automation.AutomationProperties.SetName(r.Name, Loc.T("Tên lễ riêng"));
        Avalonia.Automation.AutomationProperties.SetName(r.Rank, Loc.T("Bậc lễ"));
        Avalonia.Automation.AutomationProperties.SetName(r.Color, Loc.T("Màu áo lễ"));

        var del = new Button { Content = Loc.T("Xoá"), MinHeight = 40 };
        ToolTip.SetTip(del, Loc.T("Xoá lễ này khỏi danh sách (chỉ có hiệu lực sau khi bấm Lưu)"));
        del.Click += (_, _) => { _rows.Remove(r); _list.Children.Remove(r.Panel); };

        var line = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
        line.Children.Add(r.Day); line.Children.Add(new TextBlock { Text = "/", VerticalAlignment = VerticalAlignment.Center });
        line.Children.Add(r.Month); line.Children.Add(r.Name); line.Children.Add(r.Rank); line.Children.Add(r.Color); line.Children.Add(del);
        r.Panel = line;
        _rows.Add(r);
        _list.Children.Add(line);
    }

    void Save()
    {
        var res = new List<CustomDayEntry>();
        int n = 0;
        foreach (var r in _rows)
        {
            n++;
            if (!int.TryParse(r.Day.Text?.Trim(), out int d) || !int.TryParse(r.Month.Text?.Trim(), out int m))
            { _msg.Text = Loc.TF("Dòng {0}: ngày và tháng phải là số.", n); return; }
            var e = new CustomDayEntry
            {
                Day = d, Month = m, Name = (r.Name.Text ?? "").Trim(),
                Rank = r.Rank.SelectedItem as string ?? "", Color = r.Color.SelectedItem as string ?? "",
            };
            string? err = LiturgyDay.ValidateCustom(new LiturgyDay.Custom(e.Month, e.Day, e.Name, e.Rank, e.Color));
            if (err != null) { _msg.Text = Loc.TF("Dòng {0}: {1}", n, err); return; }
            if (res.Any(x => x.Month == e.Month && x.Day == e.Day)) { _msg.Text = Loc.TF("Dòng {0}: ngày {1}/{2} đã có lễ riêng khác.", n, e.Day, e.Month); return; }
            res.Add(e);
        }
        try { ThemeService.SetCustomDays(res); _saved = true; Close(); }
        catch (Exception ex) { Logger.Error("Lưu lễ riêng của giáo xứ lỗi", ex); _msg.Text = Loc.T("Không lưu được: ") + ex.Message; }
    }
}
