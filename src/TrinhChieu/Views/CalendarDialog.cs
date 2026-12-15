using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using TrinhChieu.Services;

namespace TrinhChieu.Views;

/// <summary>13.6b: màn "Lịch phụng vụ". Lịch tháng tính offline từ <see cref="LiturgyDay"/>; bấm một ngày thì hiện tên ngày phụng vụ,
/// mùa, màu áo lễ, bậc lễ, năm A/B/C và ghi chú. Mỗi ô ngày có chấm màu áo lễ (chữ ghi tên màu ở khung chi tiết nên không chỉ dựa vào màu, theo 1.7).
/// Phím: ← → đổi ngày, PageUp/PageDown đổi tháng, Home về hôm nay, Esc đóng. Chưa có bài đọc và nút "Soạn lễ cho ngày này" (13.6c).</summary>
public sealed class CalendarDialog : Window
{
    static CalendarDialog? _open;

    readonly Action<DateOnly>? _onPick;   // 13.6c: nơi nhận ngày khi bấm \"Soạn lễ cho ngày này\" (null thì không hiện nút)
    DateOnly _month;          // ngày 1 của tháng đang xem
    DateOnly _selected;
    readonly TextBlock _monthTitle = new() { FontSize = 20, FontWeight = FontWeight.Bold, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
    readonly Grid _grid = new();
    readonly StackPanel _detail = new() { Spacing = 8 };

    static readonly string[] Heads = { "CN", "T2", "T3", "T4", "T5", "T6", "T7" };

    /// <summary>Màu hiển thị của màu áo lễ (khớp tên trong <see cref="LiturgyDay.Day.Color"/>).</summary>
    public static Color VestmentColor(string name) => name switch
    {
        "Tím" => Color.Parse("#7B4BB3"),
        "Đỏ" => Color.Parse("#D92D33"),
        "Hồng" => Color.Parse("#E88CB0"),
        "Xanh" => Color.Parse("#2E8B57"),
        _ => Color.Parse("#F4F1E8"),   // Trắng
    };

    /// <summary>Tên mùa để hiển thị, từ khoá mùa của <see cref="LiturgyDay.Day.Season"/>.</summary>
    public static string SeasonName(string key) => key switch
    {
        "Vong" => "Mùa Vọng",
        "GiangSinh" => "Mùa Giáng Sinh",
        "Chay" => "Mùa Chay",
        "PhucSinh" => "Mùa Phục Sinh",
        _ => "Mùa Thường Niên",
    };

    public CalendarDialog(DateOnly start, Action<DateOnly>? onPick = null)
    {
        _onPick = onPick;
        Title = Loc.T("Lịch phụng vụ");
        Width = 860; Height = 640; MinWidth = 640; MinHeight = 520;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        _selected = start;
        _month = new DateOnly(start.Year, start.Month, 1);

        var prev = new Button { Content = "◀", MinWidth = 44, MinHeight = 40 };
        var next = new Button { Content = "▶", MinWidth = 44, MinHeight = 40 };
        var today = new Button { Content = Loc.T("Hôm nay"), MinHeight = 40 };
        ToolTip.SetTip(prev, Loc.T("Tháng trước (PageUp)"));
        ToolTip.SetTip(next, Loc.T("Tháng sau (PageDown)"));
        ToolTip.SetTip(today, Loc.T("Về ngày hôm nay (Home)"));
        prev.Click += (_, _) => ShiftMonth(-1);
        next.Click += (_, _) => ShiftMonth(1);
        today.Click += (_, _) => GoToday();

        var bar = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto,Auto"), Margin = new Thickness(0, 0, 0, 8) };
        Grid.SetColumn(prev, 0); Grid.SetColumn(_monthTitle, 1); Grid.SetColumn(next, 2); Grid.SetColumn(today, 3);
        today.Margin = new Thickness(8, 0, 0, 0);
        bar.Children.Add(prev); bar.Children.Add(_monthTitle); bar.Children.Add(next); bar.Children.Add(today);

        var left = new DockPanel { Margin = new Thickness(16) };
        DockPanel.SetDock(bar, Dock.Top);
        left.Children.Add(bar);
        left.Children.Add(_grid);

        var right = new ScrollViewer { Content = _detail, Margin = new Thickness(0, 16, 16, 16), HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled };

        var root = new Grid { ColumnDefinitions = new ColumnDefinitions("3*,2*") };
        Grid.SetColumn(left, 0); Grid.SetColumn(right, 1);
        root.Children.Add(left); root.Children.Add(right);
        Content = root;

        KeyDown += OnKey;
        Closed += (_, _) => _open = null;
        Render();
    }

    /// <summary>Chỉ mở một cửa sổ; đang mở thì đưa lên trước. <paramref name="start"/> trống thì mở ở hôm nay.</summary>
    public static void Open(Window owner, DateOnly? start = null, Action<DateOnly>? onPick = null)
    {
        if (_open != null) { _open.Activate(); return; }
        _open = new CalendarDialog(start ?? DateOnly.FromDateTime(DateTime.Today), onPick);
        _open.Show(owner);
    }

    void OnKey(object? s, KeyEventArgs e)
    {
        switch (e.Key)
        {
            case Key.Escape: Close(); break;
            case Key.PageUp: ShiftMonth(-1); break;
            case Key.PageDown: ShiftMonth(1); break;
            case Key.Home: GoToday(); break;
            case Key.Left: Select(_selected.AddDays(-1)); break;
            case Key.Right: Select(_selected.AddDays(1)); break;
            case Key.Up: Select(_selected.AddDays(-7)); break;
            case Key.Down: Select(_selected.AddDays(7)); break;
            default: return;
        }
        e.Handled = true;
    }

    void ShiftMonth(int delta)
    {
        _month = _month.AddMonths(delta);
        int dim = DateTime.DaysInMonth(_month.Year, _month.Month);
        _selected = new DateOnly(_month.Year, _month.Month, Math.Min(_selected.Day, dim));
        Render();
    }

    void GoToday() => Select(DateOnly.FromDateTime(DateTime.Today));

    void Select(DateOnly d)
    {
        _selected = d;
        _month = new DateOnly(d.Year, d.Month, 1);
        Render();
    }

    void Render()
    {
        _monthTitle.Text = Loc.TF("Tháng {0} năm {1}", _month.Month, _month.Year);
        _grid.Children.Clear();
        _grid.RowDefinitions.Clear();
        _grid.ColumnDefinitions.Clear();
        for (int c = 0; c < 7; c++) _grid.ColumnDefinitions.Add(new ColumnDefinition(1, GridUnitType.Star));
        _grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
        for (int c = 0; c < 7; c++)
        {
            var h = new TextBlock { Text = Loc.T(Heads[c]), FontWeight = FontWeight.Bold, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 4), Opacity = c == 0 ? 1 : 0.75 };
            Grid.SetColumn(h, c); Grid.SetRow(h, 0);
            _grid.Children.Add(h);
        }

        int offset = (int)_month.DayOfWeek;                     // CN = 0
        int dim = DateTime.DaysInMonth(_month.Year, _month.Month);
        int rows = LiturgyDay.MonthRows(_month.Year, _month.Month);
        for (int r = 0; r < rows; r++) _grid.RowDefinitions.Add(new RowDefinition(1, GridUnitType.Star));

        var todayDate = DateOnly.FromDateTime(DateTime.Today);
        for (int day = 1; day <= dim; day++)
        {
            var date = new DateOnly(_month.Year, _month.Month, day);
            var info = LiturgyDay.Get(date);
            int idx = offset + day - 1;
            bool sel = date == _selected;

            var dot = new Border
            {
                Width = 12, Height = 12, CornerRadius = new CornerRadius(6),
                Background = new SolidColorBrush(VestmentColor(info.Color)),
                BorderBrush = new SolidColorBrush(Color.Parse("#808080")), BorderThickness = new Thickness(1),
                HorizontalAlignment = HorizontalAlignment.Left,
            };
            bool big = info.Rank.StartsWith("Lễ trọng") || info.Rank == "Tam nhật Vượt qua";
            var num = new TextBlock { Text = day.ToString(), FontSize = 16, FontWeight = (big || date.DayOfWeek == DayOfWeek.Sunday) ? FontWeight.Bold : FontWeight.Normal };
            var cell = new StackPanel { Spacing = 4, Margin = new Thickness(4) };
            cell.Children.Add(num);
            cell.Children.Add(dot);
            if (date == todayDate) cell.Children.Add(new TextBlock { Text = Loc.T("hôm nay"), FontSize = 11, Opacity = 0.8 });

            var btn = new Button
            {
                Content = cell, HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Left, VerticalContentAlignment = VerticalAlignment.Top,
                Margin = new Thickness(2), Padding = new Thickness(2), MinHeight = 56,
                BorderThickness = new Thickness(sel ? 3 : 1),
                BorderBrush = new SolidColorBrush(sel ? Color.Parse("#E0A800") : Color.Parse("#60808080")),
            };
            AutomationProperties_SetName(btn, Loc.TF("{0}, ngày {1} tháng {2}, áo lễ màu {3}", info.TitleText, day, _month.Month, info.ColorText));
            ToolTip.SetTip(btn, Loc.TF("{0} · áo lễ {1}", info.TitleText, info.ColorText));
            btn.Click += (_, _) => Select(date);
            Grid.SetColumn(btn, idx % 7); Grid.SetRow(btn, 1 + idx / 7);
            _grid.Children.Add(btn);
        }
        ShowDetail(LiturgyDay.Get(_selected));
    }

    static void AutomationProperties_SetName(Control c, string name) => Avalonia.Automation.AutomationProperties.SetName(c, name);

    void ShowDetail(LiturgyDay.Day d)
    {
        _detail.Children.Clear();
        string[] dow = { "Chúa nhật", "Thứ Hai", "Thứ Ba", "Thứ Tư", "Thứ Năm", "Thứ Sáu", "Thứ Bảy" };
        _detail.Children.Add(new TextBlock { Text = $"{Loc.T(dow[(int)d.Date.DayOfWeek])}, {d.Date.Day}/{d.Date.Month}/{d.Date.Year}", Opacity = 0.8, FontSize = 15 });
        _detail.Children.Add(new TextBlock { Text = d.TitleText, FontSize = 22, FontWeight = FontWeight.Bold, TextWrapping = TextWrapping.Wrap });

        var chip = new Border
        {
            Width = 22, Height = 22, CornerRadius = new CornerRadius(11), VerticalAlignment = VerticalAlignment.Center,
            Background = new SolidColorBrush(VestmentColor(d.Color)),
            BorderBrush = new SolidColorBrush(Color.Parse("#808080")), BorderThickness = new Thickness(1),
        };
        var colorRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        colorRow.Children.Add(chip);
        colorRow.Children.Add(new TextBlock { Text = Loc.TF("Áo lễ màu {0}", d.ColorText), FontSize = 17, VerticalAlignment = VerticalAlignment.Center });
        _detail.Children.Add(colorRow);

        void Line(string label, string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return;
            var p = new StackPanel { Spacing = 0 };
            p.Children.Add(new TextBlock { Text = label, FontSize = 12, Opacity = 0.7 });
            p.Children.Add(new TextBlock { Text = value, FontSize = 16, TextWrapping = TextWrapping.Wrap });
            _detail.Children.Add(p);
        }
        Line(Loc.T("Mùa"), Loc.T(SeasonName(d.Season)));
        Line(Loc.T("Bậc lễ"), d.RankText);
        Line(Loc.T("Năm phụng vụ"), d.CycleText);
        Line(Loc.T("Ghi chú"), d.NoteText);
        if (_onPick != null)
        {
            var pick = new Button { Content = Loc.T("Soạn lễ cho ngày này"), MinHeight = 44, Margin = new Thickness(0, 8, 0, 0), HorizontalAlignment = HorizontalAlignment.Stretch };
            ToolTip.SetTip(pick, Loc.T("Đặt ngày này làm ngày lễ đang soạn: app điền tên lễ và lọc đúng mùa"));
            var date = d.Date;
            pick.Click += (_, _) =>
            {
                try { _onPick(date); Close(); }
                catch (Exception ex) { Logger.Error("Soạn lễ cho ngày này lỗi", ex); MainWindow.Current?.Toast(Loc.T("Không đặt được ngày lễ: ") + ex.Message); }
            };
            _detail.Children.Add(pick);
        }
        // 13.6 bước (1) và 13.6h: bài đọc của ngày đang chọn (nhập tay, hoặc tải về kèm tên nguồn)
        try
        {
            var got = ReadingStore.Instance.For(d.Date);
            if (got.Count > 0)
                Line(Loc.T(got.Any(r => r.Source != null) ? "Bài đọc của ngày" : "Bài đọc đã nhập"),
                    string.Join("\n", got.Select(r => (r.Ref.Length > 0 ? Loc.TF("{0}: {1}", Loc.T(r.Part), r.Ref) : Loc.TF("{0}: (có chữ, chưa ghi tham chiếu)", Loc.T(r.Part))) + (r.Source != null ? Loc.TF(" · nguồn: {0}", r.Source) : ""))));
        }
        catch (Exception ex) { Logger.Error("Đọc bài đọc nhập tay lỗi", ex); }
        var read = new Button { Content = Loc.T("Bài đọc ngày này…"), MinHeight = 40, Margin = new Thickness(0, 4, 0, 0), HorizontalAlignment = HorizontalAlignment.Stretch };
        ToolTip.SetTip(read, Loc.T("Nhập tay bài đọc, Đáp ca, Alleluia và Tin Mừng của ngày đang chọn"));
        var rdate = d.Date;
        read.Click += (_, _) =>
        {
            try
            {
                var dlg = new ReadingsDialog(rdate);
                dlg.Closed += (_, _) => { if (dlg.Saved) Render(); };
                _ = dlg.ShowDialog(this);
            }
            catch (Exception ex) { Logger.Error("Mở bài đọc lỗi", ex); MainWindow.Current?.Toast(Loc.T("Không mở được: ") + ex.Message); }
        };
        _detail.Children.Add(read);
        var imp = new Button { Content = Loc.T("Nhập bài đọc từ file…"), MinHeight = 40, Margin = new Thickness(0, 4, 0, 0), HorizontalAlignment = HorizontalAlignment.Stretch };
        ToolTip.SetTip(imp, Loc.T("Nhập bài đọc của nhiều ngày một lần từ file chữ .txt (mã UTF-8) hoặc .pptx, cho giáo xứ soạn sẵn cả năm hoặc không có mạng ở nhà thờ"));
        imp.Click += async (_, _) =>
        {
            try
            {
                var top = TopLevel.GetTopLevel(this);
                if (top == null) return;
                var picked = await top.StorageProvider.OpenFilePickerAsync(new Avalonia.Platform.Storage.FilePickerOpenOptions
                {
                    Title = Loc.T("Chọn file bài đọc (.txt hoặc .pptx)"),
                    AllowMultiple = false,
                    FileTypeFilter = new[] { new Avalonia.Platform.Storage.FilePickerFileType(Loc.T("File bài đọc")) { Patterns = new[] { "*.txt", "*.pptx" } } },
                });
                if (picked.Count == 0) return;
                string? path = picked[0].TryGetLocalPath();
                if (path == null) { MainWindow.Current?.Toast(Loc.T("Không lấy được đường dẫn file")); return; }
                var res = ReadingImport.Parse(path.EndsWith(".pptx", StringComparison.OrdinalIgnoreCase) ? ReadingImport.ReadPptx(path) : ReadingImport.ReadFile(path));
                var dlg = new ReadingImportDialog(Path.GetFileName(path), res);
                dlg.Closed += (_, _) => { if (dlg.Imported) Render(); };
                _ = dlg.ShowDialog(this);
            }
            catch (InvalidDataException ex) { MainWindow.Current?.Toast(ex.Message); }
            catch (Exception ex) { Logger.Error("Nhập bài đọc từ file lỗi", ex); MainWindow.Current?.Toast(Loc.T("Không nhập được: ") + ex.Message); }
        };
        _detail.Children.Add(imp);
        var custom = new Button { Content = Loc.T("Lễ riêng của giáo xứ…"), MinHeight = 40, Margin = new Thickness(0, 4, 0, 0), HorizontalAlignment = HorizontalAlignment.Stretch };
        ToolTip.SetTip(custom, Loc.T("Thêm hoặc sửa các lễ riêng của giáo xứ (ví dụ lễ bổn mạng), lặp lại mỗi năm"));
        custom.Click += (_, _) =>
        {
            try
            {
                var dlg = new CustomDaysDialog();
                dlg.Closed += (_, _) => { if (dlg.Saved) Render(); };
                _ = dlg.ShowDialog(this);
            }
            catch (Exception ex) { Logger.Error("Mở lễ riêng của giáo xứ lỗi", ex); MainWindow.Current?.Toast(Loc.T("Không mở được: ") + ex.Message); }
        };
        _detail.Children.Add(custom);
        _detail.Children.Add(new TextBlock
        {
            Text = Loc.T("Lịch tính offline theo Lịch chung và lệ Việt Nam. Chưa có lễ nhớ các thánh; chủ dự án cần đối chiếu với lịch giấy của giáo phận."),
            FontSize = 12, Opacity = 0.65, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 12, 0, 0),
        });
    }
}
