using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using TrinhChieu.Services;

namespace TrinhChieu.Views;

/// <summary>12.1c: tạo hoặc sửa một cấu trúc lễ (danh sách phần theo thứ tự). Bắt đầu từ cấu trúc có sẵn hoặc từ lễ đang soạn;
/// thêm, bớt, đổi tên, đổi thứ tự phần; bấm Lưu thì ghi thành mẫu tự tạo. Dựng bằng code.
/// Trả về (tên cũ nếu đang sửa mẫu tự tạo, tên mới, các phần) hoặc null nếu huỷ.</summary>
public sealed class StructureDialog : Window
{
    public sealed record Result(string? OldName, string Name, List<string> Parts);

    readonly List<string> _parts;
    readonly StackPanel _rows = new() { Spacing = 4 };
    readonly TextBox _name = new() { Watermark = Loc.T("Tên cấu trúc, ví dụ Lễ thiếu nhi") };
    readonly TextBlock _error = new() { TextWrapping = Avalonia.Media.TextWrapping.Wrap };
    readonly string? _oldName;

    StructureDialog(string? oldName, string name, IEnumerable<string> parts, IReadOnlyList<OrderTemplate> all)
    {
        Title = oldName != null ? Loc.T("Sửa cấu trúc lễ") : Loc.T("Tạo cấu trúc lễ mới");
        Width = 520;
        Height = 640;
        MinHeight = 420;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        _oldName = oldName;
        _parts = parts.ToList();
        _name.Text = name;
        ToolTip.SetTip(_name, Loc.T("Tên hiện ở hàng Mẫu trong màn Soạn lễ"));

        // bắt đầu từ cấu trúc khác: thay danh sách phần, giữ tên đang gõ
        var from = new ComboBox { HorizontalAlignment = HorizontalAlignment.Stretch, PlaceholderText = Loc.T("Bắt đầu từ cấu trúc có sẵn…"), ItemsSource = all.Select(t => t.Name).ToList(), ItemTemplate = Loc.Items };
        from.SelectionChanged += (_, _) =>
        {
            if (from.SelectedItem is not string n || all.FirstOrDefault(t => t.Name == n) is not { } t) return;
            _parts.Clear();
            _parts.AddRange(t.Parts);
            Rebuild();
        };

        var known = new ComboBox { HorizontalAlignment = HorizontalAlignment.Stretch, PlaceholderText = Loc.T("Chọn tên phần có sẵn"), ItemsSource = OrderStore.KnownParts(), ItemTemplate = Loc.Items };
        var custom = new TextBox { Watermark = Loc.T("Hoặc gõ tên phần mới") };
        var add = Make(Loc.T("+ Thêm phần"), () =>
        {
            string n = (custom.Text ?? "").Trim();
            if (n.Length == 0) n = known.SelectedItem as string ?? "";
            if (n.Length == 0) { _error.Text = Loc.T("Chọn hoặc gõ tên phần trước"); return; }
            if (_parts.Count >= OrderStore.MaxParts) { _error.Text = Loc.TF("Tối đa {0} phần", OrderStore.MaxParts); return; }
            _parts.Add(n);
            custom.Text = "";
            _error.Text = "";
            Rebuild();
        });

        var bar = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right };
        bar.Children.Add(Make(Loc.T("Huỷ"), () => Close(null)));
        bar.Children.Add(Make(Loc.T("Lưu cấu trúc"), Save));

        var head = new StackPanel { Spacing = 8, Margin = new Thickness(18, 18, 18, 8) };
        head.Children.Add(_name);
        head.Children.Add(from);

        var addBox = new StackPanel { Spacing = 6, Margin = new Thickness(18, 8) };
        addBox.Children.Add(known);
        addBox.Children.Add(custom);
        addBox.Children.Add(add);
        addBox.Children.Add(_error);

        var foot = new StackPanel { Margin = new Thickness(18, 4, 18, 14) };
        foot.Children.Add(bar);

        var grid = new Grid { RowDefinitions = new RowDefinitions("Auto,*,Auto,Auto") };
        Grid.SetRow(head, 0);
        var scroll = new ScrollViewer { Content = _rows, Margin = new Thickness(18, 0), VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto };
        Grid.SetRow(scroll, 1);
        Grid.SetRow(addBox, 2);
        Grid.SetRow(foot, 3);
        grid.Children.Add(head);
        grid.Children.Add(scroll);
        grid.Children.Add(addBox);
        grid.Children.Add(foot);
        Content = grid;
        Rebuild();
    }

    static Button Make(string text, Action run, string? tip = null)
    {
        var b = new Button { Content = text };
        b.Classes.Add("chip");
        if (tip != null) ToolTip.SetTip(b, tip);
        b.Click += (_, _) => run();
        return b;
    }

    void Rebuild()
    {
        _rows.Children.Clear();
        for (int i = 0; i < _parts.Count; i++)
        {
            int k = i;
            var num = new TextBlock { Text = (i + 1).ToString(), Width = 24, VerticalAlignment = VerticalAlignment.Center };
            var box = new TextBox { Text = _parts[i], MaxLength = OrderStore.MaxPartName, MinWidth = 200 };
            box.LostFocus += (_, _) => _parts[k] = (box.Text ?? "").Trim();
            var kind = new TextBlock { Text = Loc.T(OrderStore.KindOf(_parts[i])), VerticalAlignment = VerticalAlignment.Center, Width = 80 };
            kind.Classes.Add("muted");
            var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
            row.Children.Add(num);
            row.Children.Add(box);
            row.Children.Add(kind);
            if (i > 0) row.Children.Add(Make("▲", () => { Sync(); Swap(k, k - 1); }, Loc.T("Đưa phần này lên một chỗ")));
            if (i < _parts.Count - 1) row.Children.Add(Make("▼", () => { Sync(); Swap(k, k + 1); }, Loc.T("Đưa phần này xuống một chỗ")));
            row.Children.Add(Make("✕", () => { Sync(); _parts.RemoveAt(k); Rebuild(); }, Loc.T("Bỏ phần này khỏi cấu trúc")));
            _rows.Children.Add(row);
        }
    }

    /// <summary>Lấy chữ đang gõ trong các ô tên (ô chưa rời tiêu điểm thì chưa ghi vào danh sách).</summary>
    void Sync()
    {
        for (int i = 0; i < _rows.Children.Count && i < _parts.Count; i++)
            if (_rows.Children[i] is StackPanel { Children: [_, TextBox t, ..] }) _parts[i] = (t.Text ?? "").Trim();
    }

    void Swap(int a, int b)
    {
        (_parts[a], _parts[b]) = (_parts[b], _parts[a]);
        Rebuild();
    }

    void Save()
    {
        try
        {
            Sync();
            var clean = OrderStore.CleanParts(_parts);
            string name = (_name.Text ?? "").Trim();
            if (name.Length == 0) { _error.Text = Loc.T("Hãy gõ tên cấu trúc"); return; }
            Close(new Result(_oldName, name, clean));
        }
        catch (ArgumentException ex) { _error.Text = ex.Message; }
    }

    /// <param name="oldName">Tên mẫu tự tạo đang sửa; null khi tạo mới hoặc khi bắt đầu từ mẫu có sẵn (mẫu có sẵn không sửa đè được, phải đặt tên mới).</param>
    public static Task<Result?> AskAsync(Window owner, string? oldName, string name, IEnumerable<string> parts, IReadOnlyList<OrderTemplate> all)
        => new StructureDialog(oldName, name, parts, all).ShowDialog<Result?>(owner);
}
