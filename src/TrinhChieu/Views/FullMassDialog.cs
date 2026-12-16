using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using TrinhChieu.Services;

namespace TrinhChieu.Views;

/// <summary>Bảng lớn định vị phần lễ: bấm một slide để đặt mốc bắt đầu.</summary>
public sealed class FullMassDialog : Window
{
    readonly Dictionary<int, string> _marks = new();   // SlideID -> phần
    readonly List<DeckPick.Slide> _slides;
    readonly List<TextBlock> _captions = new();

    FullMassDialog(List<DeckPick.Slide> slides, string[] images, IEnumerable<FullMass.Mark> marks, string note)
    {
        _slides = slides;
        foreach (var m in marks) _marks[m.SlideId] = m.Part;
        Title = Loc.T("Định vị phần lễ");
        Width = 1100; Height = 720;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        var grid = new WrapPanel();
        for (int i = 0; i < slides.Count; i++)
        {
            var slide = slides[i];
            var caption = new TextBlock { TextWrapping = TextWrapping.Wrap, Width = 200 };
            _captions.Add(caption);
            var tile = new Button { Margin = new Thickness(4), Content = new StackPanel { Children = { new Image { Source = new Bitmap(images[i]), Width = 200 }, caption } } };
            tile.Click += (_, _) => Choose(tile, slide.Id);
            grid.Children.Add(tile);
        }

        var guess = new Button { Content = Loc.T("Đoán lại") };
        guess.Click += (_, _) =>
        {
            _marks.Clear();
            foreach (var m in FullMass.Guess(_slides.Select(s => (s.Id, s.Text)).ToList())) _marks[m.SlideId] = m.Part;
            Paint();
        };
        var cancel = new Button { Content = Loc.T("Huỷ") };
        cancel.Click += (_, _) => Close(false);
        var save = new Button { Content = Loc.T("Lưu và đưa vào lễ") };
        save.Click += (_, _) => Close(true);
        var bar = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right, Children = { guess, cancel, save } };
        var help = new TextBlock { Text = note + Loc.T("Bấm vào slide đầu của mỗi phần rồi chọn tên phần. Phần kéo dài đến mốc kế tiếp."), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 8) };

        var root = new DockPanel { Margin = new Thickness(12) };
        DockPanel.SetDock(help, Dock.Top);
        DockPanel.SetDock(bar, Dock.Bottom);
        root.Children.Add(help);
        root.Children.Add(bar);
        root.Children.Add(new ScrollViewer { Content = grid });
        Content = root;
        Paint();
    }

    void Choose(Control anchor, int id)
    {
        var menu = new MenuFlyout();
        foreach (var part in OrderStore.KnownParts().Append(FullMass.Other).Append(FullMass.Hidden).Distinct())
        {
            string p = part;
            var item = new MenuItem { Header = p == FullMass.Hidden ? Loc.T("Ẩn (không chiếu) từ slide này") : Loc.T("Bắt đầu: ") + Loc.T(p) };
            item.Click += (_, _) => { _marks[id] = p; Paint(); };
            menu.Items.Add(item);
        }
        var remove = new MenuItem { Header = Loc.T("Bỏ mốc ở slide này") };
        remove.Click += (_, _) => { _marks.Remove(id); Paint(); };
        menu.Items.Insert(0, remove);
        menu.ShowAt(anchor);
    }

    void Paint()
    {
        string part = FullMass.Other;
        for (int i = 0; i < _slides.Count; i++)
        {
            bool start = _marks.TryGetValue(_slides[i].Id, out var p);
            if (start) part = p!;
            _captions[i].Text = $"{i + 1}. {(start ? "▶ " : "")}{Loc.T(part)}";
            _captions[i].FontWeight = start ? FontWeight.Bold : FontWeight.Normal;
        }
    }

    /// <summary>Hộp hỏi hai lựa chọn; đóng cửa sổ = null.</summary>
    public static Task<bool?> AskAsync(Window owner, string text, string yes, string no)
    {
        var w = new Window { Title = "SMass", SizeToContent = SizeToContent.WidthAndHeight, WindowStartupLocation = WindowStartupLocation.CenterOwner };
        var a = new Button { Content = Loc.T(yes) };
        a.Click += (_, _) => w.Close((bool?)true);
        var b = new Button { Content = Loc.T(no) };
        b.Click += (_, _) => w.Close((bool?)false);
        w.Content = new StackPanel { Margin = new Thickness(20), Spacing = 14, Children = {
            new TextBlock { Text = Loc.T(text), TextWrapping = TextWrapping.Wrap, MaxWidth = 460 },
            new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { a, b } } } };
        return w.ShowDialog<bool?>(owner);
    }

    /// <summary>Đọc file, cho định vị, hỏi xác nhận rồi thay thứ tự lễ bằng đúng các phần của file này.</summary>
    public static async Task OpenAsync(Window owner, string path)
    {
        string dir = Path.Combine(Path.GetTempPath(), "SMass", "slides", Guid.NewGuid().ToString("N"));
        try
        {
            if (MainWindow.Current is not { } main) return;
            if (DeckKind.IsLegacy(path) && File.Exists(Path.ChangeExtension(path, ".pptx"))
                && await AskAsync(owner, "Cạnh file cũ đã có file .pptx trùng tên. App sẽ dùng file .pptx đó, được không?", "Dùng file .pptx", "Huỷ") != true) return;
            string deck = await DeckConvert.EnsurePptxAsync(path, (m, sec) => main.Toast(m, sec));
            if (!DeckKind.IsOpenXml(deck)) { main.Toast("Chưa chuyển được sang .pptx (cần PowerPoint)", 8); return; }
            main.Toast("Đang đọc file tổng lễ...", 6);
            var r = await PowerPointService.Instance.ExportSlidesAsync(deck, dir);
            if (!r.Ok) { main.Toast(r.Message, 8); return; }
            var slides = await Task.Run(() => DeckPick.Read(deck));
            if (slides.Count == 0 || slides.Count != r.Images.Length) { main.Toast("Số slide đọc được không khớp, chưa định vị được", 8); return; }
            var ids = slides.Select(s => s.Id).ToList();
            var saved = FullMass.Load(FullMass.Dir, deck, ids);
            bool has = saved?.Marks.Count > 0;
            string note = has && FullMass.Changed(saved!, ids) ? Loc.T("⚠ File đã thay đổi từ lần định vị trước, hãy kiểm tra lại. ") : "";
            var marks = has ? saved!.Marks : FullMass.Guess(slides.Select(s => (s.Id, s.Text)).ToList());
            var dlg = new FullMassDialog(slides, r.Images, marks, note);
            if (!await dlg.ShowDialog<bool>(owner)) return;

            var chosen = dlg._marks.Select(m => new FullMass.Mark(m.Key, m.Value)).ToList();
            var segments = FullMass.Split(ids, chosen);
            if (segments.Count == 0) { main.Toast("Slide nào cũng đang ẩn", 6); return; }
            FullMass.Save(FullMass.Dir, new FullMass.Info { Path = deck, SlideIds = ids, Marks = chosen });
            if (main.CurrentOrder.Slots.Any(s => !s.Empty)
                && await AskAsync(owner, "Bỏ hết bài đang có trong thứ tự lễ và chỉ dùng file này?", "Đồng ý", "Huỷ") != true) return;
            var made = await Task.Run(() => FullMass.Build(deck, segments, OrderStore.Instance.TextDir));
            main.EditOrder(o => { o.Slots.Clear(); o.Slots.AddRange(made); o.Template = ""; });
            await main.ShowOrderAsync(main.CurrentOrder);
        }
        catch (Exception ex) { Logger.Error("Định vị tổng lễ lỗi", ex); MainWindow.Current?.Toast("Không định vị được: " + ex.Message, 8); }
        finally { try { if (Directory.Exists(dir)) Directory.Delete(dir, true); } catch { /* thư mục tạm, ảnh có thể còn đang dùng */ } }
    }
}
