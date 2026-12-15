using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using TrinhChieu.Services;

namespace TrinhChieu.Views;

/// <summary>12.3e + 13.2: "Xem trước" trên thẻ bài. File .pptx: hiện từng slide (ảnh + chữ), sửa chữ ngay trong đó, tự lưu sau khi ngừng gõ khoảng 1 giây
/// (sao lưu file một lần trước lần lưu đầu, giữ 3 bản cũ) giống khung xem trước ở màn chiếu. File .ppt cũ được chuyển sang .pptx cạnh file gốc để sửa được.
/// Không sửa được (không có PowerPoint để chuyển, file hỏng) thì chỉ hiện lời để đọc. Đóng trả về true nếu bấm "+ Vào lễ".</summary>
public sealed class SongPreviewDialog : Window
{
    sealed class Field { public int SlideId; public int Index; public string Saved = ""; public TextBox Box = null!; }

    readonly string _path;                       // file dùng để đọc và sửa (.pptx); rỗng khi chỉ xem lời
    readonly List<Field> _fields = new();
    readonly List<Image> _images = new();
    readonly DispatcherTimer _saveTimer = new() { Interval = TimeSpan.FromMilliseconds(1000) };
    readonly DispatcherTimer _imgTimer = new() { Interval = TimeSpan.FromMilliseconds(2500) };
    readonly TextBlock _info;
    readonly Grid _root;
    readonly Control? _box;                      // ô lời chỉ đọc (chế độ chỉ xem)
    bool _backedUp, _saving;

    SongPreviewDialog(SongRow song, string path, string body, string note, List<int>? ids)
    {
        _path = ids != null ? path : "";
        Title = Loc.T("Xem trước") + " · " + song.Title;
        Width = ids != null ? 800 : 640; Height = 700; MinWidth = 420; MinHeight = 360;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        var head = new TextBlock { Text = song.Title, FontSize = 20, FontWeight = FontWeight.Bold, TextWrapping = TextWrapping.Wrap };
        _info = new TextBlock { Text = note, Opacity = 0.7, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 10) };

        Control body1;
        if (ids != null)
        {
            body1 = BuildCards(ids);
        }
        else
        {
            var text = new TextBox { Text = body, IsReadOnly = true, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, FontSize = 18 };
            _box = text;
            body1 = text;
        }

        var add = new Button { Content = Loc.T("+ Vào lễ") };
        add.Classes.Add("chip"); add.Classes.Add("active");
        add.Click += (_, _) => Close(true);
        var close = new Button { Content = Loc.T("Đóng") };
        close.Classes.Add("chip");
        close.Click += (_, _) => Close(false);
        var bar = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 10, 0, 0) };
        bar.Children.Add(add);
        bar.Children.Add(close);

        var top = new StackPanel(); top.Children.Add(head); top.Children.Add(_info);
        _root = new Grid { RowDefinitions = new RowDefinitions("Auto,*,Auto"), Margin = new Thickness(16) };
        Grid.SetRow(top, 0); Grid.SetRow(body1, 1); Grid.SetRow(bar, 2);
        _root.Children.Add(top); _root.Children.Add(body1); _root.Children.Add(bar);
        Content = _root;

        _saveTimer.Tick += (_, _) => SaveAll();
        _imgTimer.Tick += async (_, _) => await LoadImagesAsync();
        // Esc đóng hộp, trừ lúc đang gõ trong ô chữ (Esc ở đó không nên làm mất chỗ đang sửa)
        KeyDown += (_, e) => { if (e.Key == Key.Escape && FocusManager?.GetFocusedElement() is not TextBox) Close(false); };
    }

    /// <summary>Mỗi slide một thẻ: ảnh slide ở trên, các đoạn chữ của slide ở dưới để sửa.</summary>
    Control BuildCards(List<int> ids)
    {
        var list = new StackPanel { Spacing = 10, Margin = new Thickness(0, 0, 12, 0) };
        for (int i = 0; i < ids.Count; i++)
        {
            int id = ids[i];
            var st = new StackPanel { Spacing = 6 };
            var cap = new TextBlock { Text = Loc.TF("SLIDE {0}/{1}", i + 1, ids.Count) };
            cap.Classes.Add("caps");
            st.Children.Add(cap);
            var img = new Image { Stretch = Stretch.Fill };
            _images.Add(img);
            var layer = new Canvas();
            var (w, h) = (700d, 700d / SlideEditor.Aspect(_path));
            var stage = new Panel { Width = w, Height = h, Background = Brushes.Black };
            stage.Children.Add(img); stage.Children.Add(layer);
            st.Children.Add(stage);

            List<SlideEditor.Line> lines;
            try { lines = SlideEditor.Read(_path, id); }
            catch (Exception ex) { Logger.Error("Đọc chữ slide trong xem trước lỗi", ex); lines = new(); }
            foreach (var line in lines)
            {
                var box = new TextBox { Text = line.Text, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, FontSize = 16, IsReadOnly = line.OldFont };
                if (line.OldFont) ToolTip.SetTip(box, Loc.T("Font cũ (VNI/TCVN3): hãy sửa trong PowerPoint"));
                var f = new Field { SlideId = id, Index = line.Index, Saved = line.Text, Box = box };
                box.TextChanged += (_, _) =>
                {
                    if (Clean(f) == f.Saved) return;
                    _info.Text = Loc.T("Đang lưu…");
                    _saveTimer.Stop(); _saveTimer.Start();
                };
                box.LostFocus += (_, _) => SaveAll();
                _fields.Add(f);
                st.Children.Add(box);
            }
            if (lines.Count == 0)
            {
                var none = new TextBlock { Text = Loc.T("Slide này không có chữ để sửa (có thể toàn hình)."), Opacity = 0.6, FontSize = 13 };
                st.Children.Add(none);
            }
            stage.Tapped += async (_, e) => { if (e.Source is not Visual src || Avalonia.VisualTree.VisualExtensions.FindAncestorOfType<TextBox>(src, true) == null) { var p = e.GetPosition(stage); await EditOnSlideAsync(id, p.X / w, p.Y / h, img, layer, st, w, h); } };
            _opens.Add(async () => { if (layer.Children.Count > 0) return; var c = EditCache.Center(_path, id); await EditOnSlideAsync(id, c.X, c.Y, img, layer, st, w, h); });
            var card = new Border { Child = st };
            card.Classes.Add("panel");
            list.Children.Add(card);
        }
        return new ScrollViewer { Content = list };
    }

    readonly List<Func<Task>> _opens = new();
    readonly HashSet<Image> _onSlide = new();

    /// <summary>Đặt ô gõ trong suốt đúng chỗ chữ trên ảnh slide; không làm được thì giữ ô chữ ở dưới.</summary>
    async Task EditOnSlideAsync(int id, double fx, double fy, Image img, Canvas layer, StackPanel card, double w, double h)
    {
        try
        {
            SaveAll();
            var view = await EditCache.GetAsync(_path, id, fx, fy);
            if (view == null) return;
            var lines = SlideEditor.Read(_path, id);
            var used = new HashSet<int>();
            var pairs = view.Paras.Where(p => p.Text.Trim().Length > 0).Select(p => (P: p, L: lines.FirstOrDefault(l => !used.Contains(l.Index) && EditCache.Same(l.Text, p.Text)))).ToList();
            foreach (var x in pairs) if (x.L != null) used.Add(x.L.Index);
            if (pairs.Count == 0 || pairs.Any(x => x.L == null || x.L.OldFont)) { Logger.Error("Xem trước: không ghép được chữ với hình, dùng ô chữ thường (slide " + id + ")", null); return; }
            SaveAll();
            foreach (var old in card.Children.OfType<TextBox>().ToList()) card.Children.Remove(old);
            _fields.RemoveAll(f => f.SlideId == id);
            layer.Children.Clear();
            img.Source = new Bitmap(view.Background);
            _onSlide.Add(img);
            foreach (var (p, line) in pairs)
            {
                var brush = new SolidColorBrush(Color.FromRgb((byte)p.Rgb, (byte)(p.Rgb >> 8), (byte)(p.Rgb >> 16)));
                var box = new TextBox
                {
                    Text = line!.Text, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, FontFamily = new FontFamily(p.Font),
                    FontSize = Math.Max(6, p.SizePt * h / view.SlideHeightPt), FontWeight = p.Bold ? FontWeight.Bold : FontWeight.Normal,
                    FontStyle = p.Italic ? FontStyle.Italic : FontStyle.Normal, Foreground = brush, CaretBrush = brush,
                    TextAlignment = p.Align == 2 ? TextAlignment.Center : p.Align == 3 ? TextAlignment.Right : TextAlignment.Left,
                    Width = p.W * w, MinWidth = 0, MinHeight = 0, Padding = new Thickness(0),
                    Background = Brushes.Transparent, BorderThickness = new Thickness(0),
                };
                box.Classes.Add("onslide");   // trong suốt, chỉ viền mảnh (Styles.axaml)
                foreach (var k in new[] { "TextControlForeground", "TextControlForegroundPointerOver", "TextControlForegroundFocused" }) box.Resources[k] = brush;
                var f = new Field { SlideId = id, Index = line.Index, Saved = line.Text, Box = box };
                box.TextChanged += (_, _) => { if (Clean(f) != f.Saved) { _info.Text = Loc.T("Đang lưu…"); _saveTimer.Stop(); _saveTimer.Start(); } };
                box.LostFocus += (_, _) => SaveAll();
                _fields.Add(f);
                Canvas.SetLeft(box, p.X * w); Canvas.SetTop(box, p.Y * h);
                layer.Children.Add(box);
            }
        }
        catch (Exception ex) { Logger.Error("Sửa trên hình trong xem trước lỗi", ex); }
    }

    static string Clean(Field f) => (f.Box.Text ?? "").Replace("\r", "");

    /// <summary>Lưu mọi ô đã đổi vào file (sao lưu một lần trước lần lưu đầu tiên của phiên này).</summary>
    void SaveAll()
    {
        _saveTimer.Stop();
        if (_saving || _path.Length == 0) return;
        var groups = _fields.Where(f => !f.Box.IsReadOnly && Clean(f) != f.Saved).GroupBy(f => f.SlideId).ToList();
        if (groups.Count == 0) return;
        _saving = true;
        try
        {
            if (!_backedUp) { BackupService.Backup(_path); _backedUp = true; }
            foreach (var g in groups)
            {
                var changes = g.ToDictionary(f => f.Index, f => Clean(f));
                SlideEditor.Write(_path, g.Key, changes);
                foreach (var f in g) f.Saved = changes[f.Index];
            }
            GuideDialog.Mark(GuideDialog.StepEditText);
            _info.Text = Loc.TF("Đã lưu lúc {0:HH:mm:ss}", DateTime.Now);
            
        }
        catch (Exception ex)
        {
            Logger.Error("Lưu chữ trong xem trước thư viện lỗi", ex);
            _info.Text = Loc.T("Chưa lưu được: ") + ex.Message + FileLockInfo.Describe(_path);
        }
        finally { _saving = false; }
    }

    protected override void OnClosing(WindowClosingEventArgs e)
    {
        SaveAll();
        base.OnClosing(e);
    }

    /// <summary>Nạp (hoặc nạp lại sau khi sửa) ảnh từng slide; cần PowerPoint, không có thì chỉ còn phần chữ.</summary>
    async Task LoadImagesAsync()
    {
        _imgTimer.Stop();
        if (_saveTimer.IsEnabled || _saving) { _imgTimer.Start(); return; }   // còn đang gõ: chờ
        try
        {
            string path = _path;
            if (path.Length == 0) return;
            var images = await Thumbs.SlidesAsync(path);
            for (int i = 0; i < _images.Count && i < images.Length; i++) { if (!_onSlide.Contains(_images[i])) _images[i].Source = new Bitmap(images[i]); }
            foreach (var open in _opens) await open();
        }
        catch (Exception ex) { Logger.Error("Nạp ảnh xem trước lỗi", ex); }
    }

    /// <summary>Chế độ chỉ xem lời của file .ppt chưa chuyển được: hiện ảnh các trang thay cho ô chữ đen.</summary>
    async Task LoadLegacyImagesAsync(string path)
    {
        try
        {
            _info.Text = Loc.T("Đang nhờ PowerPoint tạo ảnh các trang...");
            var images = await Thumbs.SlidesAsync(path);
            if (images.Length == 0) { _info.Text = Loc.T("Không tạo được ảnh. Máy cần có PowerPoint."); return; }
            var list = new StackPanel { Spacing = 8 };
            foreach (var i in images) list.Children.Add(new Image { Source = new Bitmap(i) });
            var scroll = new ScrollViewer { Content = list };
            Grid.SetRow(scroll, 1);
            _root.Children.Remove(_box!); _root.Children.Add(scroll);
            _info.Text = Loc.TF("{0} trang.", images.Length);
        }
        catch (Exception ex) { Logger.Error("Xem trước bằng ảnh lỗi", ex); _info.Text = Loc.T("Không tạo được ảnh xem trước."); }
    }

    /// <summary>Mở hộp. Trả về true nếu người dùng bấm "+ Vào lễ".</summary>
    public static async Task<bool> ShowAsync(Window owner, SongRow song)
    {
        string path = song.Files.Length > 0 ? song.Files[0].Path : "";
        if (path.Length == 0 || !File.Exists(path))
            return await new SongPreviewDialog(song, "", "", Loc.T("Bài này không còn file trên máy."), null).ShowDialog<bool>(owner);

        // .ppt/.pps cũ: chuyển sang .pptx để sửa được
        string work = DeckConvert.Needs(path) ? await DeckConvert.EnsurePptxAsync(path, (m, sec) => MainWindow.Current?.Toast(m, sec)) : path;
        List<int>? ids = null;
        if (DeckKind.IsOpenXml(work))
        {
            try
            {
                var found = await Task.Run(() => SlideEditor.SlideIds(work));
                if (found.Count > 0) ids = found;
            }
            catch (Exception ex) { Logger.Error("Đọc danh sách slide để sửa lỗi: " + work, ex); }
        }
        if (ids != null)
        {
            var dlg = new SongPreviewDialog(song, work, "", Loc.T("Sửa chữ ngay trong từng slide, tự lưu sau khi ngừng gõ (file được sao lưu một lần trước khi sửa, giữ 3 bản cũ)."), ids);
            _ = dlg.LoadImagesAsync();
            return await dlg.ShowDialog<bool>(owner);
        }

        var r = await Task.Run(() => DeckText.Extract(path));
        string note = r.Status switch
        {
            "ok" => Loc.T("Lời đọc từ file (chỉ để xem; sửa chữ ở màn chiếu bằng nhấn đúp trên xem trước)."),
            "empty" => Loc.T("File không có chữ (có thể toàn hình)."),
            "ppt" => Loc.T("File .ppt hoặc .pps cũ chưa chuyển được sang .pptx nên chỉ xem được. Cần có PowerPoint để chuyển."),
            _ => Loc.T("Không đọc được file (hỏng hoặc không phải .pptx, .ppsx)."),
        };
        var view = new SongPreviewDialog(song, "", r.Body, note, null);
        if (!DeckKind.IsOpenXml(path)) _ = view.LoadLegacyImagesAsync(path);
        return await view.ShowDialog<bool>(owner);
    }
}
