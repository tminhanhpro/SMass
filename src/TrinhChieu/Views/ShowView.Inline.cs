using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using TrinhChieu.Services;

namespace TrinhChieu.Views;

/// <summary>13.2c: sửa chữ tại chỗ trên xem trước, tự lưu. Ở chế độ EDIT, mở trang nào thì ô sửa tự mở và con trỏ nhấp nháy sẵn trong chữ của trang đó; bấm vào chữ cũng sửa được ngay.</summary>
public partial class ShowView
{
    sealed class Field { public int Index; public string Start = "", Saved = ""; public TextBox Box = null!; }

    readonly Canvas _overlay = new() { ClipToBounds = true };
    readonly TextBlock _saveState = new() { FontSize = 13, Foreground = Brushes.White, Background = Brushes.Black, IsVisible = false };
    readonly DispatcherTimer _saveTimer = new() { Interval = TimeSpan.FromMilliseconds(400) };   // gõ xong 0,4 giây là lưu
    readonly DispatcherTimer _autoTimer = new() { Interval = TimeSpan.FromMilliseconds(250) };   // chờ chút khi bấm lướt qua nhiều trang
    (int Item, int Slide) _autoSpot = (-1, -1);                                                    // trang đã tự mở ô sửa (không mở lại sau khi người dùng bấm ra ngoài)
    readonly HashSet<string> _inlineBackedUp = new(StringComparer.OrdinalIgnoreCase);
    readonly List<Field> _fields = new();
    Control? _inline;
    string _inlinePath = "";
    int _inlineSlide;
    bool _inlineWrote;
    bool _armNext;                       // lần mở ô sửa kế tiếp là tự mở (chưa ai bấm vào chữ)
    bool _inlineArmed;                   // ô sửa đang chờ ở chế độ GO: phím chiếu (mũi tên, Space, B, W...) vẫn điều khiển slide, tới khi gõ chữ thật hoặc bấm chuột vào chữ
    string? _inlineBg;                   // ảnh nền đã bỏ chữ của slide đang sửa (null = khung sửa thường)

    void InitInline()
    {
        InitMassButton();
        if (Preview.Parent is not Panel host) return;
        Grid.SetRow(_overlay, Grid.GetRow(Preview));
        _overlay.Margin = Preview.Margin;
        _overlay.Children.Add(_saveState);
        host.Children.Add(_overlay);
        Preview.Tapped += (_, e) => { if (_inline == null) OpenInline(e.GetPosition(_overlay)); };   // bấm một lần vào chữ là sửa
        _autoTimer.Tick += (_, _) => AutoOpenInline();
        _saveTimer.Tick += (_, _) => SaveInline();
        // bấm ra ngoài hộp là xong
        AttachedToVisualTree += (_, _) => TopLevel.GetTopLevel(this)?.AddHandler(PointerPressedEvent, OnOutside, RoutingStrategies.Tunnel);
        DetachedFromVisualTree += (_, _) => { CloseInline(); TopLevel.GetTopLevel(this)?.RemoveHandler(PointerPressedEvent, OnOutside); };
    }

    /// <summary>Gọi sau mỗi lần đổi trang: đang EDIT và trang chưa mở ô sửa thì hẹn mở ô sửa.</summary>
    void ScheduleAutoInline()
    {
        // đổi trang bằng điện thoại hoặc phím chiếu trong lúc ô sửa còn chờ: bỏ ô của trang cũ rồi mở ô cho trang mới
        if (_inline != null && _spot != (_item, _sel)) CloseInline();
        if (_inline != null || _autoSpot == (_item, _sel)) return;
        _autoTimer.Stop();
        _autoTimer.Start();
    }

    /// <summary>Mở ô sửa ở khối chữ lớn nhất của trang hiện tại.</summary>
    void AutoOpenInline()
    {
        _autoTimer.Stop();
        if (_inline != null || _confirmEnd || _rehearsing || !IsEffectivelyVisible || _sel < 0) return;   // tập dượt: không mở ô sửa (tránh lỡ tay ghi vào file thật)
        if (_opening) { _autoTimer.Start(); return; }   // còn đang nạp ảnh sau lần sửa trước: chờ xong rồi mở
        if (_autoSpot == (_item, _sel)) return;
        if (!_deckPath.TryGetValue(_item, out var path) || !path.EndsWith(".pptx", StringComparison.OrdinalIgnoreCase)
            || !_deckIds.TryGetValue(_item, out var ids) || _sel >= ids.Length) return;
        // đang gõ ở ô khác (tên lễ, chữ chạy...) thì không giành con trỏ
        if (TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement() is TextBox) return;
        double fx = 0.5, fy = 0.5;
        try
        {
            var big = SlideEditor.Boxes(path, ids[_sel]).Where(b => b != null).OrderByDescending(b => b!.W * b.H).FirstOrDefault();
            if (big != null) { fx = big.X + big.W / 2; fy = big.Y + big.H / 2; }
        }
        catch (Exception ex) { Logger.Error("Tìm khối chữ để tự mở ô sửa lỗi", ex); }
        _autoSpot = (_item, _sel);
        _armNext = true;
        OpenInline(default, (fx, fy));
    }

    /// <summary>Đang gõ mà muốn sang trang kế/trước: lưu rồi đổi trang, ô sửa của trang mới tự mở.</summary>
    void NavInline(int delta)
    {
        if (_inline == null || !SaveInline()) return;
        int t = Math.Clamp(_sel + delta, 0, _slides.Length - 1);
        if (t == _sel) { CloseInline(); CrossPart(delta); return; }
        CloseInline();
        _sel = t;
        RefreshAll();
        if (t < _thumbs.Count) _thumbs[t].BringIntoView();
    }

    void OnOutside(object? s, PointerPressedEventArgs e)
    {
        if (_inline == null || e.Source is not Visual v || v == _inline || _inline.IsVisualAncestorOf(v)) return;
        CloseInline();
    }

    bool _opening;                       // đang chuẩn bị ô sửa hoặc đang xuất ảnh mới
    Control? _ghost;                     // ô chữ giữ lại trong lúc chờ ảnh mới, để không bị nháy
    (int Item, int Slide) _spot;
    bool _inlineStale;                   // file đã đổi từ nơi khác trước khi sửa: phải nạp lại cả bài

    /// <summary>PowerPoint đã đóng file thì kết thúc phiên sửa; còn mở thì báo và trả false.</summary>
    async Task<bool> ReleaseEditSessionAsync(string path)
    {
        if (WorkCopy.WorkPathFor(path) is not { } work) return true;
        if (await PowerPointService.Instance.IsOpenAsync(work) || WorkCopy.IsLocked(work))
        {
            MainWindow.Current?.Toast("File đang mở trong PowerPoint. Hãy lưu và đóng file trong PowerPoint trước", 10);
            return false;
        }
        var r = await Task.Run(() => WorkCopy.Release(path));
        if (!r.Ok) MainWindow.Current?.Toast(r.Message, 15);
        return r.Ok;
    }

    async void OpenInline(Point at, (double X, double Y)? frac = null)
    {
        bool armed = _armNext;   // tự mở (chưa bấm chuột vào chữ) thì ở GO vẫn giữ phím chiếu
        _armNext = false;
        if (_inline != null || _opening || !_deckPath.TryGetValue(_item, out var path)
            || !path.EndsWith(".pptx", StringComparison.OrdinalIgnoreCase) || !_deckIds.ContainsKey(_item)) return;
        _opening = true;
        try
        {
            int item = _item, sel = _sel;
            if (!await ReleaseEditSessionAsync(path)) return;
            if (_deckStamp.TryGetValue(item, out var loaded) && loaded != StampOf(path))
                await LoadDeckAsync(path, sel);   // vừa sửa trong PowerPoint xong: nạp bản mới rồi mới sửa tiếp
            if (item != _item || !_deckIds.TryGetValue(item, out var ids) || _sel < 0 || _sel >= ids.Length) return;
            sel = _sel;
            int id = ids[sel];

            double aspect = SlideEditor.Aspect(path), W = _overlay.Bounds.Width, H = _overlay.Bounds.Height;
            // slide nằm giữa khung 16:9, khung này lại nằm giữa vùng xem trước
            double scale = Math.Min(W / 960, H / 540);
            double sw = Math.Min(960, 540 * aspect) * scale, sh = Math.Min(540, 960 / aspect) * scale;
            double ox = (W - sw) / 2, oy = (H - sh) / 2;
            double fx = (at.X - ox) / sw, fy = (at.Y - oy) / sh;
            if (frac is { } fr) { fx = fr.X; fy = fr.Y; }
            if (fx < 0 || fx > 1 || fy < 0 || fy > 1) return;

            Show(Loc.T("Đang mở ô sửa…"));
            var view = await EditCache.GetAsync(path, id, fx, fy);
            _saveState.IsVisible = false;
            if (item != _item || sel != _sel) return;

            _inlinePath = path; _inlineSlide = id; _inlineWrote = false; _spot = (item, sel);
            _inlineStale = _deckStamp.TryGetValue(item, out var st) && st != StampOf(path);
            _fields.Clear();
            var panel = view == null ? null : BuildOnSlide(view, SlideEditor.Read(path, id), ox, oy, sw, sh, W, H);
            bool onSlide = panel != null;
            // Tự mở thì chỉ sửa ngay trên slide; khung ô đen dự phòng chỉ hiện khi người dùng tự bấm vào chữ
            if (!onSlide && armed) Logger.Error($"Slide {sel + 1} không sửa được ngay trên hình: {(view == null ? "PowerPoint không trả về khối chữ" : "chữ PowerPoint khác chữ trong file")} ({path})");
            if (!armed) panel ??= BuildPanel(path, id, fx, fy, ox, oy, sw, sh);
            if (panel == null) return;

            // GO: ô sửa chỉ chờ sẵn, màn chiếu vẫn chạy. Chữ đầu tiên gõ vào mới chuyển sang EDIT (đứng hình), xem Wire.
            _inlineBg = onSlide ? view!.Background : null;
            if (onSlide) Preview.ImagePath = _inlineBg;
            _inlineArmed = armed;
            _inline = panel;
            _autoSpot = (_item, _sel);
            _overlay.Children.Add(panel);
            Dispatcher.UIThread.Post(() =>
            {
                if (_fields.FirstOrDefault()?.Box is not { } box) return;
                box.Focus();
                box.CaretIndex = (box.Text ?? "").Length;   // con trỏ nhấp nháy ngay cuối chữ, gõ được liền
            });
        }
        catch (Exception ex)
        {
            Logger.Error("Mở ô sửa chữ lỗi", ex);
            MainWindow.Current?.Toast(Loc.T("Không sửa được: ") + ex.Message);
        }
        finally { _opening = false; if (_inline == null) _saveState.IsVisible = false; }
    }

    /// <summary>Ô gõ trong suốt, cùng font, cỡ, màu, canh lề và đúng chỗ của chữ trên slide.
    /// null = không ghép được với chữ trong file (hoặc font cũ) thì dùng khung sửa thường.</summary>
    Control? BuildOnSlide(EditView view, List<SlideEditor.Line> lines, double ox, double oy, double sw, double sh, double W, double H)
    {
        var used = new HashSet<int>();
        var pairs = new List<(SlideEditor.Line Line, ParaInfo Para)>();
        foreach (var p in view.Paras)
        {
            if (p.Text.Trim().Length == 0) continue;   // đoạn trống không có chữ để sửa
            var line = lines.FirstOrDefault(l => !used.Contains(l.Index) && EditCache.Same(l.Text, p.Text));
            if (line == null || line.OldFont) return null;
            used.Add(line.Index);
            pairs.Add((line, p));
        }
        var canvas = new Canvas { Width = W, Height = H };
        foreach (var (line, p) in pairs)
        {
            var color = Color.FromRgb((byte)p.Rgb, (byte)(p.Rgb >> 8), (byte)(p.Rgb >> 16));   // PowerPoint trả màu kiểu BGR
            var box = new TextBox
            {
                Text = line.Text, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap,
                FontFamily = new FontFamily(p.Font), FontSize = Math.Max(6, p.SizePt * sh / view.SlideHeightPt),
                FontWeight = p.Bold ? FontWeight.Bold : FontWeight.Normal, FontStyle = p.Italic ? FontStyle.Italic : FontStyle.Normal,
                TextAlignment = p.Align == 2 ? TextAlignment.Center : p.Align == 3 ? TextAlignment.Right : TextAlignment.Left,
                Foreground = new SolidColorBrush(color), CaretBrush = new SolidColorBrush(color),
                Width = p.W * sw, MinWidth = 0, MinHeight = 0, Padding = new Thickness(0),
            };
            box.Classes.Add("onslide");
            // Fluent đổi màu chữ khi rê chuột hoặc đang gõ: ghim lại đúng màu chữ của slide
            box.Resources["TextControlForegroundPointerOver"] = box.Foreground;
            box.Resources["TextControlForegroundFocused"] = box.Foreground;
            Canvas.SetLeft(box, ox + p.X * sw);
            Canvas.SetTop(box, oy + p.Y * sh);
            Wire(line, box);
            canvas.Children.Add(box);
        }
        return canvas;
    }

    /// <summary>Khung sửa thường: dùng khi hộp chữ xoay, là bảng, font cũ hoặc không hỏi được PowerPoint.</summary>
    Control? BuildPanel(string path, int id, double fx, double fy, double ox, double oy, double sw, double sh)
    {
        var lines = SlideEditor.Read(path, id);
        var boxes = SlideEditor.Boxes(path, id);
        var hit = boxes.Where(b => b != null && b.Contains(fx, fy)).OrderBy(b => b!.W * b.H).FirstOrDefault();
        var pick = lines.Where((_, i) => hit != null && boxes[i] == hit).ToList();
        if (hit == null)
        {
            if (!boxes.Contains(null)) return null;   // chỗ không có chữ
            pick = lines;
            hit = new TextBox01(0, 0, 1, 1);
        }
        var list = new StackPanel { Spacing = 2 };
        foreach (var line in pick)
        {
            var box = new TextBox { Text = line.Text, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, FontSize = 16, IsReadOnly = line.OldFont };
            if (line.OldFont) ToolTip.SetTip(box, Loc.T("Font cũ (VNI/TCVN3): hãy sửa trong PowerPoint"));
            Wire(line, box);
            list.Children.Add(box);
        }
        if (_fields.Count == 0) return null;
        var panel = new ScrollViewer { Content = list, Width = Math.Max(hit.W * sw, 160), MaxHeight = Math.Max(hit.H * sh, 120) };
        Canvas.SetLeft(panel, ox + hit.X * sw);
        Canvas.SetTop(panel, oy + hit.Y * sh);
        return panel;
    }

    void Wire(SlideEditor.Line line, TextBox box)
    {
        var f = new Field { Index = line.Index, Start = line.Text, Saved = line.Text, Box = box };
        box.TextChanged += (_, _) =>
        {
            if (Clean(f) == f.Saved) return;
            if (_go) EnterEditByTyping();   // vừa gõ chữ: nút EDIT bật, màn chiếu đứng hình
            Show(Loc.T("Đang lưu…"));
            _saveTimer.Stop(); _saveTimer.Start();
        };
        box.AddHandler(PointerPressedEvent, (_, _) => _inlineArmed = false, RoutingStrategies.Tunnel);   // bấm chuột vào chữ = muốn sửa: mọi phím là gõ chữ
        box.LostFocus += (_, _) => SaveInline();
        box.AddHandler(KeyDownEvent, (_, e) =>
        {
            if (e.Key == Key.Escape) { e.Handled = true; box.Text = f.Start; CloseInline(); }
            else if (e.Key == Key.PageDown || (e.Key == Key.Right && e.KeyModifiers == KeyModifiers.Alt)) { e.Handled = true; NavInline(1); }
            else if (e.Key == Key.PageUp || (e.Key == Key.Left && e.KeyModifiers == KeyModifiers.Alt)) { e.Handled = true; NavInline(-1); }
            else if (e.Key == Key.Enter && e.KeyModifiers.HasFlag(KeyModifiers.Control)) { e.Handled = true; CloseInline(); }
        }, RoutingStrategies.Tunnel);
        _fields.Add(f);
    }

    /// <summary>Đang GO mà gõ chữ vào ô sửa: chuyển sang EDIT, màn chiếu giữ nguyên slide đang chiếu (đứng hình).</summary>
    void EnterEditByTyping()
    {
        _inlineArmed = false;
        SetMode(false);
        MainWindow.Current?.Toast("EDIT: màn chiếu đứng hình. Sửa xong bấm GO để đưa bản mới lên", 6);
    }

    /// <summary>Phím chiếu còn có tác dụng khi ô sửa chỉ đang chờ ở GO (chưa gõ chữ, chưa bấm chuột vào chữ).</summary>
    static bool IsGoShortcut(KeyEventArgs e)
    {
        if (e.KeyModifiers != KeyModifiers.None) return false;
        if (e.Key == RefrainKeys.Refrain) return true;
        bool digit = (e.Key >= Key.D0 && e.Key <= Key.D9) || (e.Key >= Key.NumPad0 && e.Key <= Key.NumPad9);
        return digit || e.Key is Key.Right or Key.Left or Key.Up or Key.Down or Key.PageDown or Key.PageUp or Key.Home or Key.End
            or Key.Space or Key.Enter or Key.Back or Key.N or Key.P or Key.B or Key.W or Key.E or Key.OemPeriod or Key.OemComma or Key.Escape;
    }

    /// <summary>Đã chuyển sang trang khác trong lúc chờ ảnh mới thì bỏ ô chữ cũ ngay.</summary>
    void DropGhost()
    {
        if (_ghost == null || _spot == (_item, _sel)) return;
        _overlay.Children.Remove(_ghost);
        _ghost = null;
    }

    static string Clean(Field f) => (f.Box.Text ?? "").Replace("\r", "");

    void Show(string text) { _saveState.Text = text; _saveState.IsVisible = true; }

    bool SaveInline()
    {
        _saveTimer.Stop();
        var changes = _fields.Where(f => !f.Box.IsReadOnly && Clean(f) != f.Saved).ToDictionary(f => f.Index, Clean);
        if (changes.Count == 0) return true;
        try
        {
            // mỗi file chỉ sao lưu một lần cho mỗi lần chạy app, để không đẩy mất bản cũ
            if (!_inlineBackedUp.Contains(_inlinePath)) { BackupService.Backup(_inlinePath); _inlineBackedUp.Add(_inlinePath); }
            SlideEditor.Write(_inlinePath, _inlineSlide, changes);
            foreach (var f in _fields) if (changes.TryGetValue(f.Index, out var t)) f.Saved = t;
            _inlineWrote = true;
            GuideDialog.Mark(GuideDialog.StepEditText);
            Show(Loc.TF("Đã lưu lúc {0:HH:mm:ss}", DateTime.Now));
            return true;
        }
        catch (Exception ex)
        {
            Logger.Error("Tự lưu chữ lỗi", ex);
            Show(Loc.T("Chưa lưu được: ") + ex.Message);
            return false;
        }
    }

    async void CloseInline()
    {
        if (_inline is not { } panel || !SaveInline()) return;   // lưu lỗi thì giữ ô, không mất chữ
        _inline = null;
        _inlineArmed = false;
        _inlineBg = null;
        _fields.Clear();
        _saveState.IsVisible = false;
        var (item, sel) = _spot;
        if (!_inlineWrote || !_deckPath.TryGetValue(item, out var path) || path != _inlinePath)
        {
            _overlay.Children.Remove(panel);
            if (_spot == (_item, _sel)) Preview.ImagePath = _slides[_sel].Image;
            return;
        }
        _ghost = panel;
        panel.IsHitTestVisible = false;
        _opening = true;
        try
        {
            bool done = false;
            if (!_inlineStale && _deckDir.TryGetValue(item, out var dir) && _deck.TryGetValue(item, out var deck) && sel < deck.Length)
            {
                var stamp = StampOf(path);
                var png = System.IO.Path.Combine(dir, $"slide-{sel + 1:000}-{Guid.NewGuid():N}.png");
                if (await PowerPointService.Instance.ExportSlideAsync(path, _inlineSlide, png)
                    && _deck.TryGetValue(item, out var now) && ReferenceEquals(now, deck))
                {
                    deck[sel] = deck[sel] with { Image = png };
                    _deckStamp[item] = stamp;
                    done = true;
                    if (item == _item) { _overlay.Children.Remove(panel); _ghost = null; BuildThumbs(); RefreshAll(); }
                }
            }
            if (!done && item == _item) await LoadDeckAsync(path, _sel);
        }
        catch (Exception ex) { Logger.Error("Nạp lại slide sau khi sửa chữ lỗi", ex); }
        finally
        {
            _opening = false;
            if (_ghost != null) { _overlay.Children.Remove(_ghost); _ghost = null; }
            if (item == _item && _sel < _slides.Length) Preview.ImagePath = _slides[_sel].Image;
        }
    }
}
