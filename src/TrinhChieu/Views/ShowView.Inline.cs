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

    double _geoW, _geoH, _geoAspect = 16.0 / 9;   // cỡ khung và tỉ lệ slide lúc dựng ô sửa
    double _slideTop, _slideBottom;      // mép trên/dưới của slide trong ô sửa (dùng giữ chữ nằm gọn trong slide)

    /// <summary>Vị trí và cỡ của slide (nằm giữa khung 16:9, khung này nằm giữa vùng xem trước) trong khung rộng W, cao H.</summary>
    static (double Scale, double Ox, double Oy) FitSlide(double W, double H, double aspect)
    {
        double scale = Math.Min(W / 960, H / 540);
        double sw = Math.Min(960, 540 * aspect) * scale, sh = Math.Min(540, 960 / aspect) * scale;
        return (scale, (W - sw) / 2, (H - sh) / 2);
    }

    /// <summary>Khung xem trước đổi cỡ khi ô sửa đang mở: phóng/thu cả ô theo đúng tỉ lệ của hình slide.
    /// Mọi toạ độ và cỡ chữ trong ô đều tuyến tính theo (scale, ox, oy) nên một phép biến đổi là khớp.</summary>
    void RelayoutInline()
    {
        try
        {
            if (_inline is not { } panel || _geoW <= 0 || _geoH <= 0) return;
            double W = _overlay.Bounds.Width, H = _overlay.Bounds.Height;
            if (W <= 0 || H <= 0) return;
            var (s0, ox0, oy0) = FitSlide(_geoW, _geoH, _geoAspect);
            var (s1, ox1, oy1) = FitSlide(W, H, _geoAspect);
            if (s0 <= 0) return;
            double k = s1 / s0;
            panel.RenderTransformOrigin = new RelativePoint(0, 0, RelativeUnit.Absolute);
            panel.RenderTransform = new MatrixTransform(new Matrix(k, 0, 0, k, ox1 - k * ox0, oy1 - k * oy0));
        }
        catch (Exception ex) { Logger.Error("Co giãn ô sửa chữ theo khung lỗi", ex); }
    }

    void InitInline()
    {
        InitMassButton();
        if (Preview.Parent is not Panel host) return;
        Grid.SetRow(_overlay, Grid.GetRow(Preview));
        _overlay.Margin = Preview.Margin;
        _overlay.Children.Add(_saveState);
        host.Children.Add(_overlay);
        // thu nhỏ / phóng to cửa sổ: ô sửa chữ co giãn theo, không bị lệch khỏi hình slide
        _overlay.PropertyChanged += (_, e) => { if (e.Property == Visual.BoundsProperty) RelayoutInline(); };
        _restoreBtn.Click += async (_, _) => await RestoreSizeAsync();
        Grid.SetRow(_restoreBtn, Grid.GetRow(Preview));
        host.Children.Add(_restoreBtn);
        Preview.Tapped += (_, e) => { if (_inline == null && !_go) OpenInline(e.GetPosition(_overlay)); };   // bấm một lần vào chữ là sửa (chỉ ở EDIT; đang GO bấm nhầm vào slide không được nuốt phím chiếu)
        _autoTimer.Tick += (_, _) => AutoOpenInline();
        _saveTimer.Tick += (_, _) => SaveInline();
        // bấm ra ngoài hộp là xong
        AttachedToVisualTree += (_, _) => TopLevel.GetTopLevel(this)?.AddHandler(PointerPressedEvent, OnOutside, RoutingStrategies.Tunnel);
        DetachedFromVisualTree += (_, _) => { CloseInline(); TopLevel.GetTopLevel(this)?.RemoveHandler(PointerPressedEvent, OnOutside); };
    }

    /// <summary>Gọi sau mỗi lần đổi trang: đang EDIT và trang chưa mở ô sửa thì hẹn mở ô sửa.</summary>
    void ScheduleAutoInline()
    {
        UpdateRestoreButton();
        // đổi trang bằng điện thoại hoặc phím chiếu trong lúc ô sửa còn chờ: bỏ ô của trang cũ rồi mở ô cho trang mới
        if (_inline != null && _spot != (_item, _sel)) CloseInline();
        if (_go) { _autoTimer.Stop(); return; }   // đang GO (chiếu): không tự mở ô sửa, tránh làm chậm và chặn phím chuyển slide
        if (_inline != null || _autoSpot == (_item, _sel)) return;
        _autoTimer.Stop();
        _autoTimer.Start();
    }

    /// <summary>Mở ô sửa ở khối chữ lớn nhất của trang hiện tại.</summary>
    void AutoOpenInline()
    {
        _autoTimer.Stop();
        if (_go) return;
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
            _geoW = W; _geoH = H; _geoAspect = aspect;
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

            _inlinePath = path; _inlineSlide = id; _inlineWrote = false; _spot = (item, sel); _warn = "";
            _inlineStale = _deckStamp.TryGetValue(item, out var st) && st != StampOf(path);
            _fields.Clear();
            _slideTop = oy; _slideBottom = oy + sh;
            var panel = view == null ? null : BuildOnSlide(view, SlideEditor.Read(path, id), ox, oy, sw, sh, W, H);
            bool onSlide = panel != null;
            // Tự mở thì chỉ sửa ngay trên slide; khung ô đen dự phòng chỉ hiện khi người dùng tự bấm vào chữ
            if (!onSlide)
            {
                string why = $"Slide {sel + 1} không sửa được ngay trên hình: {(view == null ? "PowerPoint không trả về khối chữ" : "chữ PowerPoint khác chữ trong file hoặc font cũ")} ({path})";
                if (armed) Logger.Error(why); else Logger.Info(why);
            }
            if (panel == null)
            {
                if (!armed) MainWindow.Current?.Toast("Slide này không sửa được ngay trên hình. Hãy dùng nút \"Sửa trong PowerPoint\"", 8);
                return;
            }

            // GO: ô sửa chỉ chờ sẵn, màn chiếu vẫn chạy. Chữ đầu tiên gõ vào mới chuyển sang EDIT (đứng hình), xem Wire.
            _inlineBg = onSlide ? view!.Background : null;
            if (onSlide) Preview.ImagePath = _inlineBg;
            _inlineArmed = armed;
            _inline = panel;
            _autoSpot = (_item, _sel);
            _overlay.Children.Add(panel);
            RelayoutInline();   // khung có thể đã đổi cỡ trong lúc chờ nạp ô sửa
            // chế độ sửa: chữ không được tụt xuống dưới mép slide (bị thanh của app che mất)
            if (onSlide && panel is Canvas cv) Dispatcher.UIThread.Post(() => KeepInside(cv, _slideTop, _slideBottom), DispatcherPriority.Loaded);
            if (!armed) CheckFitAsync(path, id, item);   // slide vừa mở đã tràn khung thì hỏi cách xử lý ngay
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
        var pairs = new List<(SlideEditor.Line? Line, ParaInfo Para)>();
        foreach (var p in view.Paras)
        {
            if (p.Text.Trim().Length == 0) continue;   // đoạn trống không có chữ để sửa
            string loose = EditCache.Loose(p.Text);
            var line = lines.FirstOrDefault(l => !used.Contains(l.Index) && EditCache.Same(l.Text, p.Text))
                       ?? (loose.Length > 0 ? lines.FirstOrDefault(l => !used.Contains(l.Index) && EditCache.Loose(l.Text) == loose) : null);
            if (line != null) used.Add(line.Index);
            pairs.Add((line, p));   // line == null: không ghép được với chữ trong file, vẫn vẽ lại (chỉ đọc) để slide trông đúng
        }
        if (pairs.Count == 0) return null;
        // đoạn không ghép được theo chữ (PowerPoint đọc hơi khác file): nếu số đoạn còn lại hai bên bằng nhau thì ghép theo thứ tự
        var restLines = lines.Where(l => !used.Contains(l.Index) && l.Text.Trim().Length > 0).ToList();
        var restPairs = Enumerable.Range(0, pairs.Count).Where(i => pairs[i].Line == null).ToList();
        if (restLines.Count == restPairs.Count)
            for (int i = 0; i < restPairs.Count; i++) pairs[restPairs[i]] = (restLines[i], pairs[restPairs[i]].Para);
        var canvas = new Canvas { Width = W, Height = H };
        foreach (var (line, p) in pairs)
        {
            var color = Color.FromRgb((byte)p.Rgb, (byte)(p.Rgb >> 8), (byte)(p.Rgb >> 16));   // PowerPoint trả màu kiểu BGR
            var box = new TextBox
            {
                Text = line?.Text ?? p.Text, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, IsReadOnly = line == null || line.OldFont,
                FontFamily = new FontFamily(p.Font), FontSize = Math.Max(6, p.SizePt * sh / view.SlideHeightPt),
                FontWeight = p.Bold ? FontWeight.Bold : FontWeight.Normal, FontStyle = p.Italic ? FontStyle.Italic : FontStyle.Normal,
                TextAlignment = p.Align == 2 ? TextAlignment.Center : p.Align == 3 ? TextAlignment.Right : TextAlignment.Left,
                Foreground = new SolidColorBrush(color), CaretBrush = new SolidColorBrush(color),
                Width = p.W * sw, MinWidth = 0, MinHeight = 0, Padding = new Thickness(0),
            };
            if (p.LinePt > 0) box.LineHeight = p.LinePt * sh / view.SlideHeightPt;   // đúng khoảng cách dòng của PowerPoint: chữ không bị tụt xuống
            box.Classes.Add("onslide");
            // Fluent đổi màu chữ khi rê chuột hoặc đang gõ: ghim lại đúng màu chữ của slide
            box.Resources["TextControlForegroundPointerOver"] = box.Foreground;
            box.Resources["TextControlForegroundFocused"] = box.Foreground;
            Canvas.SetLeft(box, ox + p.X * sw);
            Canvas.SetTop(box, oy + p.Y * sh);
            if (line is { OldFont: false }) Wire(line, box);
            else ToolTip.SetTip(box, Loc.T("Đoạn chữ này không ghép được với file: hãy sửa trong PowerPoint"));
            canvas.Children.Add(box);
        }
        AddFrame(canvas, new Rect(ox, oy, sw, sh));
        return canvas;
    }

    /// <summary>Ô gõ nào có đáy thấp hơn mép dưới slide thì nhấc lên cho nằm gọn trong slide.
    /// Ô cao hơn cả slide thì thu nhỏ chữ (chỉ trên màn hình khi đang sửa) cho thấy hết chữ.</summary>
    static void KeepInside(Canvas cv, double top, double bottom)
    {
        const double Edge = 6;   // chừa lề dưới để thanh của app không che chữ
        double room = bottom - top - Edge;
        foreach (var box in cv.Children.OfType<TextBox>())
        {
            double h = box.Bounds.Height, t = Canvas.GetTop(box);
            if (h <= 0 || double.IsNaN(t) || room <= 0) continue;
            if (h > room)
            {
                double k = Math.Max(0.4, room / h * 0.95);
                box.FontSize = Math.Max(6, box.FontSize * k);
                if (!double.IsNaN(box.LineHeight)) box.LineHeight *= k;
                box.Measure(new Size(box.Width, double.PositiveInfinity));
                h = box.DesiredSize.Height;
            }
            if (t + h > bottom - Edge) Canvas.SetTop(box, Math.Max(top, bottom - Edge - h));
        }
    }

    /// <summary>MỘT khung vàng duy nhất bao tất cả chữ của slide; khung tự co giãn theo chữ.
    /// Kéo VIỀN khung lên/xuống để dời chữ cho khớp hình; bấm đúp vào viền = trả về chỗ cũ. Không đổi file slide.</summary>
    void AddFrame(Canvas canvas, Rect slide)
    {
        const double Pad = 10, Grab = 8;
        var boxes = canvas.Children.OfType<TextBox>().ToList();
        var frame = new Border
        {
            BorderBrush = Brushes.Transparent, BorderThickness = new Thickness(Grab), Cursor = new Cursor(StandardCursorType.SizeNorthSouth),
            Child = new Border { BorderBrush = new SolidColorBrush(Color.Parse("#FFFFC400")), BorderThickness = new Thickness(2), CornerRadius = new CornerRadius(8), IsHitTestVisible = false },
        };
        canvas.Children.Insert(0, frame);   // nằm dưới các ô chữ: bấm vào chữ vẫn đặt con trỏ như cũ

        void Fit()
        {
            var shown = boxes.Where(b => b.Bounds.Height > 0).ToList();
            if (shown.Count == 0) return;
            double l = Math.Max(slide.Left + 2, shown.Min(b => Canvas.GetLeft(b)) - Pad);
            double t = Math.Max(slide.Top + 2, shown.Min(b => Canvas.GetTop(b)) - Pad);
            double r = Math.Min(slide.Right - 2, shown.Max(b => Canvas.GetLeft(b) + b.Bounds.Width) + Pad);
            double bt = Math.Min(slide.Bottom - 2, shown.Max(b => Canvas.GetTop(b) + b.Bounds.Height) + Pad);
            Canvas.SetLeft(frame, l);
            Canvas.SetTop(frame, t);
            frame.Width = Math.Max(0, r - l);
            frame.Height = Math.Max(0, bt - t);
        }
        foreach (var box in boxes)
            box.PropertyChanged += (_, e) => { if (e.Property == Visual.BoundsProperty) Fit(); };

        bool dragging = false;
        double startY = 0, moved = 0, startMoved = 0;
        void Move(double to)
        {
            foreach (var b in boxes) Canvas.SetTop(b, Canvas.GetTop(b) + to - moved);
            moved = to;
        }
        frame.PointerPressed += (_, e) =>
        {
            if (!e.GetCurrentPoint(frame).Properties.IsLeftButtonPressed) return;
            _inlineArmed = false;
            e.Handled = true;
            if (e.ClickCount >= 2) { Move(0); return; }
            dragging = true;
            startY = e.GetPosition(canvas).Y;
            startMoved = moved;
            e.Pointer.Capture(frame);
        };
        frame.PointerMoved += (_, e) => { if (dragging) Move(startMoved + e.GetPosition(canvas).Y - startY); };
        frame.PointerReleased += (_, e) => { dragging = false; e.Pointer.Capture(null); };
        frame.PointerCaptureLost += (_, _) => dragging = false;
    }

    void Wire(SlideEditor.Line line, TextBox box)
    {
        var f = new Field { Index = line.Index, Start = line.Text, Saved = line.Text, Box = box };
        box.TextChanged += (_, _) =>
        {
            if (_inline is Canvas cvIn) Dispatcher.UIThread.Post(() => { if (_inline == cvIn) KeepInside(cvIn, _slideTop, _slideBottom); }, DispatcherPriority.Background);   // gõ dài ra: chữ không tụt xuống dưới mép slide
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

    string _saveMsg = "", _warn = "";   // _warn: cảnh báo chữ tràn khung / chữ nhỏ cho slide đang sửa (rỗng = ổn)

    void Show(string text) { _saveMsg = text; RenderState(); }

    /// <summary>Dòng trạng thái ở góc ô sửa: đen khi bình thường, ĐỎ kèm lời cảnh báo khi chữ tràn khung hoặc quá nhỏ.</summary>
    void RenderState()
    {
        _saveState.Text = _warn.Length > 0 ? _saveMsg + "   " + _warn : _saveMsg;
        _saveState.Background = _warn.Length > 0 ? new SolidColorBrush(Color.Parse("#C62828")) : Brushes.Black;
        _saveState.FontWeight = _warn.Length > 0 ? FontWeight.Bold : FontWeight.Normal;
        _saveState.IsVisible = true;
    }

    /// <summary>Sau mỗi lần tự lưu: dùng đúng bộ kiểm tra của "Kiểm tra trước lễ" (SlideTextCheck, chỉ là ước lượng) cho slide đang sửa.</summary>
    async void CheckFitAsync(string path, int slideId, int item)
    {
        try
        {
            int no = _deckIds.TryGetValue(item, out var ids) ? Array.IndexOf(ids, slideId) + 1 : 0;
            if (no <= 0 || !path.EndsWith(".pptx", StringComparison.OrdinalIgnoreCase)) return;
            var r = await Task.Run(() => SlideTextCheck.Check(path));
            if (_inline == null || _inlinePath != path || _inlineSlide != slideId) return;   // đã đóng ô hoặc đổi trang trong lúc kiểm
            var issue = r.Issues.FirstOrDefault(i => i.Slide == no);
            var parts = new List<string>();
            if (issue is { Overflow: true }) parts.Add(Loc.T("chữ đã tràn khung"));
            if (issue is { TooSmall: true }) parts.Add(Loc.TF("chữ nhỏ ({0} pt)", issue.SmallestPt.ToString("0")));
            _warn = parts.Count == 0 ? "" : "⚠ " + string.Join(", ", parts) + Loc.T(": hãy rút ngắn chữ hoặc tách sang trang mới");
            RenderState();
            if (issue is { Overflow: true }) await OfferFitAsync(path, slideId, item, no);
        }
        catch (Exception ex) { Logger.Error("Kiểm tra chữ vừa khung khi sửa lỗi", ex); }
    }

    readonly HashSet<string> _fitAsked = new();   // slide + nội dung đã hỏi, để không hỏi lại khi người dùng chọn "Để nguyên"
    bool _fitBusy;

    /// <summary>Chữ tràn khung: ngoài dòng cảnh báo đỏ còn hiện hộp chọn "chữ nhỏ lại" hoặc "sang slide mới". Đang GO (chiếu) thì không bật hộp để khỏi làm gián đoạn.</summary>
    async Task OfferFitAsync(string path, int slideId, int item, int no)
    {
        if (_go || _inlineArmed || _fitBusy || _inline == null) return;
        if (TopLevel.GetTopLevel(this) is not Window top) return;
        string key = path + "|" + slideId + "|" + string.Join("\n", _fields.Select(Clean));
        if (!_fitAsked.Add(key)) return;
        _fitBusy = true;
        try
        {
            int pick = await ChoiceDialog.AskAsync(top, Loc.T("Chữ tràn khung"),
                Loc.TF("Slide {0} có chữ tràn ra ngoài khung. Bạn muốn xử lý thế nào?", no),
                Loc.T("Chữ nhỏ lại: app tự thu cỡ chữ cho vừa khung"),
                Loc.T("Sang slide mới: đưa phần tràn sang slide liền sau"),
                Loc.T("Để nguyên"));
            if (pick == 0 || pick == 1) await ApplyFitAsync(path, slideId, item, pick == 0);
        }
        finally { _fitBusy = false; }
    }

    /// <summary>Thu nhỏ chữ hoặc tách sang slide mới (ghi thẳng vào file đang sửa, có sao lưu), rồi nạp lại để thấy ngay kết quả.</summary>
    async Task ApplyFitAsync(string path, int slideId, int item, bool shrink)
    {
        try
        {
            if (!SaveInline()) return;   // chữ đang gõ dở lưu xong rồi mới xử lý
            if (!_inlineBackedUp.Contains(path)) { BackupService.Backup(path); _inlineBackedUp.Add(path); }
            Show(Loc.T("Đang xử lý chữ tràn…"));
            var r = await Task.Run(() => shrink ? SlideTextCheck.ShrinkToFit(path, slideId) : SlideTextCheck.SplitToNewSlides(path, slideId));
            if (!r.Ok) { Show(r.Message); MainWindow.Current?.Toast(r.Message, 10); return; }

            // bỏ ô sửa cũ (nội dung đã lưu rồi), xoá số đo cũ của file, nạp lại file để có ảnh slide mới
            if (_inline is { } panel) _overlay.Children.Remove(panel);
            _inline = null; _warn = ""; _inlineArmed = false; _inlineBg = null; _inlineWrote = false;
            _fields.Clear();
            _saveState.IsVisible = false;
            EditCache.Forget(path);
            if (item == _item) await LoadDeckAsync(path, _sel);
            MainWindow.Current?.Toast(r.Message, 10);
        }
        catch (Exception ex)
        {
            Logger.Error("Xử lý chữ tràn lỗi", ex);
            MainWindow.Current?.Toast(Loc.T("Không xử lý được: ") + ex.Message);
        }
    }

    readonly Button _restoreBtn = new()
    {
        Content = "↩ Khôi phục cỡ chữ ban đầu", IsVisible = false, FontWeight = FontWeight.Bold, Margin = new Thickness(10),
        HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Right, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Top,
        Background = new SolidColorBrush(Color.Parse("#FFFFC400")), Foreground = Brushes.Black,
    };

    /// <summary>Nút chỉ hiện (ở EDIT) trên slide đã từng được chọn "Chữ nhỏ lại".</summary>
    void UpdateRestoreButton()
    {
        _restoreBtn.Content = Loc.T("↩ Khôi phục cỡ chữ ban đầu");
        _restoreBtn.IsVisible = !_go && !_rehearsing && _sel >= 0 && _deckPath.TryGetValue(_item, out var path)
            && _deckIds.TryGetValue(_item, out var ids) && _sel < ids.Length && SlideTextCheck.HasOriginalSize(path, ids[_sel]);
    }

    async Task RestoreSizeAsync()
    {
        try
        {
            if (_go || !_deckPath.TryGetValue(_item, out var path) || !_deckIds.TryGetValue(_item, out var ids) || _sel < 0 || _sel >= ids.Length) return;
            int item = _item, id = ids[_sel];
            if (_inline != null) CloseInline();
            if (!await ReleaseEditSessionAsync(path)) return;
            if (!_inlineBackedUp.Contains(path)) { BackupService.Backup(path); _inlineBackedUp.Add(path); }
            var r = await Task.Run(() => SlideTextCheck.RestoreSize(path, id));
            if (r.Ok)
            {
                EditCache.Forget(path);
                _autoSpot = (-1, -1);
                if (item == _item) await LoadDeckAsync(path, _sel);
            }
            UpdateRestoreButton();
            MainWindow.Current?.Toast(r.Message, 8);
        }
        catch (Exception ex)
        {
            Logger.Error("Khôi phục cỡ chữ lỗi", ex);
            MainWindow.Current?.Toast(Loc.T("Không xử lý được: ") + ex.Message);
        }
    }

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
            CheckFitAsync(_inlinePath, _inlineSlide, _spot.Item);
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
        _warn = "";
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
