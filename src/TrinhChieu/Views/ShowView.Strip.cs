using Avalonia.Controls;
using Avalonia.Layout;
using TrinhChieu.Controls;
using TrinhChieu.Models;
using TrinhChieu.Services;

namespace TrinhChieu.Views;

/// <summary>12.15: dải trang của cả lễ, gom theo phần, số trang đánh liên tục. Chỉ khi đã đưa lễ lên màn chiếu;
/// mở file lẻ thì dải chỉ có bài đang chọn như trước. Mỗi nhóm được giữ lại, chỉ dựng lại khi bài đó đổi slide.</summary>
public partial class ShowView
{
    sealed record Group(SlideItem[] Slides, StackPanel Panel, TextBlock Head, List<Button> Buttons, List<Border> Badges, List<TextBlock> Pages);

    readonly Dictionary<int, Group> _groups = new();
    double _zoom = 1;
    bool _zoomHooked;
    int _pageBefore, _pageTotal;   // số trang đứng trước bài đang chọn, tổng số trang cả lễ

    void RefreshStripPath()
    {
        try
        {
            // 12.15c: "Kế tiếp" = slide kế của bài này; hết bài thì tên bài kế trong lễ; hết lễ thì ghi hết lễ
            string next = _sel < _slides.Length - 1 ? Loc.TF("slide {0}", _sel + 2)
                : _order != null && _item < _parts.Length - 1 ? Loc.T(_parts[_item + 1])
                : Loc.T("hết lễ");
            string path = _order != null ? Loc.TF("{0} › Slide {1}/{2} · trang {3}/{4}", Loc.T(_parts[_item]), _sel + 1, _slides.Length, _pageBefore + _sel + 1, _pageTotal) : Loc.TF("Slide {0}/{1}", _sel + 1, _slides.Length);
            StripPath.Text = Loc.TF("{0} · Kế tiếp: {1}", path, next);
            ToolTip.SetTip(StripPath, StripPath.Text);
        }
        catch (Exception ex) { Logger.Error("Cập nhật đường dẫn dải trang lỗi", ex); }
    }

    void OnStripPrev(object? s, Avalonia.Interactivity.RoutedEventArgs e) { if (_sel > 0) GoTo(_sel - 1); else CrossPart(-1); }
    void OnStripNext(object? s, Avalonia.Interactivity.RoutedEventArgs e) { if (_sel < _slides.Length - 1) GoTo(_sel + 1); else CrossPart(1); }

    /// <summary>Cỡ hình thu nhỏ theo thanh trượt; áp cho mọi nhóm đã dựng.</summary>
    void ApplyZoom()
    {
        foreach (var g in _groups.Values)
            foreach (var b in g.Buttons) { b.Width = 132 * _zoom; b.Height = 80 * _zoom; }
    }

    void BuildThumbs()
    {
        if (!_zoomHooked)
        {
            _zoomHooked = true;
            // 12.15b: nhớ cỡ hình giữa các lần mở app (giá trị hỏng hay ngoài khoảng thì dùng 1 hoặc kẹp lại)
            double saved = SettingsStore.Load().ThumbZoom;
            if (double.IsNaN(saved) || double.IsInfinity(saved)) saved = 1;
            _zoom = Math.Clamp(saved, ThumbZoom.Minimum, ThumbZoom.Maximum);
            ThumbZoom.Value = _zoom;
            var saveTimer = new Avalonia.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(700) };
            saveTimer.Tick += (_, _) =>
            {
                saveTimer.Stop();
                var cfg = SettingsStore.Load();   // đọc lại để không đè cài đặt khác vừa đổi
                if (Math.Abs(cfg.ThumbZoom - _zoom) < 0.001) return;
                cfg.ThumbZoom = Math.Round(_zoom, 2);
                SettingsStore.Save(cfg);
            };
            ThumbZoom.ValueChanged += (_, e) => { _zoom = e.NewValue; ApplyZoom(); saveTimer.Stop(); saveTimer.Start(); };
        }
        _thumbs.Clear();
        _thumbBadges.Clear();
        _pageBefore = 0;
        int page = 0;
        var panels = new List<Control>();
        var items = _order == null ? new[] { _item } : Enumerable.Range(0, _parts.Length).Where(k => k == _item || _deck.ContainsKey(k)).ToArray();
        foreach (int k in items)
        {
            var slides = k == _item ? _slides : _deck[k];
            if (!_groups.TryGetValue(k, out var g) || !ReferenceEquals(g.Slides, slides)) _groups[k] = g = MakeGroup(k, slides);
            g.Head.Text = Loc.T(_parts[k]).ToUpperInvariant();
            g.Head.IsVisible = _order != null;
            if (k == _item) _pageBefore = page;
            for (int i = 0; i < slides.Length; i++)
            {
                g.Pages[i].Text = (++page).ToString();
                g.Pages[i].IsVisible = _order != null;
                g.Badges[i].IsVisible = IsRefrain(k, i);
                g.Buttons[i].Classes.Set("active", k == _item && i == _sel);
            }
            if (k == _item)
            {
                _thumbs.AddRange(g.Buttons);
                _thumbBadges.AddRange(g.Badges);
            }
            panels.Add(g.Panel);
        }
        _pageTotal = page;
        RefreshStripPath();
        // chỉ gắn lại khi danh sách nhóm đổi, để vị trí cuộn không bị nhảy
        if (!ThumbList.Children.SequenceEqual(panels))
        {
            ThumbList.Children.Clear();
            foreach (var p in panels) ThumbList.Children.Add(p);
        }
    }

    Group MakeGroup(int item, SlideItem[] slides)
    {
        var head = new TextBlock { FontSize = 11 };
        head.Classes.Add("caps");
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        var panel = new StackPanel { Spacing = 2, Margin = new Avalonia.Thickness(0, 0, 8, 0) };
        panel.Children.Add(head);
        panel.Children.Add(row);
        var group = new Group(slides, panel, head, new(), new(), new());
        for (int i = 0; i < slides.Length; i++)
        {
            int idx = i;
            var b = new Button { Width = 132 * _zoom, Height = 80 * _zoom };
            b.Classes.Add("thumb");
            var badge = new Border { Child = new TextBlock { Text = Loc.T("ĐK") } };
            badge.Classes.Add("dk");
            var number = new TextBlock { FontSize = 10, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom, IsHitTestVisible = false };
            var grid = new Grid();
            grid.Children.Add(new SlidePreview { Text = Loc.T(slides[i].Label), ImagePath = slides[i].Image, TextSize = 110, IsHitTestVisible = false });
            grid.Children.Add(badge);
            grid.Children.Add(number);
            b.Content = grid;
            b.Click += (_, _) =>
            {
                if (item == _item) { Select(idx); return; }
                if (_loadingOrder) return;
                LoadItem(item, idx);
                BuildOrder();
            };
            group.Buttons.Add(b);
            group.Badges.Add(badge);
            group.Pages.Add(number);
            row.Children.Add(b);
        }
        return group;
    }
}
