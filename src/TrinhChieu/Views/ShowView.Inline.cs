using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using TrinhChieu.Services;

namespace TrinhChieu.Views;

/// <summary>13.2c: nhấn đúp trên xem trước để sửa chữ tại chỗ, tự lưu.</summary>
public partial class ShowView
{
    sealed class Field { public int Index; public string Start = "", Saved = ""; public TextBox Box = null!; }

    readonly Canvas _overlay = new() { ClipToBounds = true };
    readonly TextBlock _saveState = new() { FontSize = 13, Foreground = Brushes.White, Background = Brushes.Black, IsVisible = false };
    readonly DispatcherTimer _saveTimer = new() { Interval = TimeSpan.FromSeconds(1) };
    readonly HashSet<string> _inlineBackedUp = new(StringComparer.OrdinalIgnoreCase);
    readonly List<Field> _fields = new();
    Control? _inline;
    string _inlinePath = "";
    int _inlineSlide;
    bool _inlineWrote;

    void InitInline()
    {
        if (Preview.Parent is not Panel host) return;
        Grid.SetRow(_overlay, Grid.GetRow(Preview));
        _overlay.Margin = Preview.Margin;
        _overlay.Children.Add(_saveState);
        host.Children.Add(_overlay);
        Preview.DoubleTapped += (_, e) => OpenInline(e.GetPosition(_overlay));
        _saveTimer.Tick += (_, _) => SaveInline();
        // bấm ra ngoài hộp là xong
        AttachedToVisualTree += (_, _) => TopLevel.GetTopLevel(this)?.AddHandler(PointerPressedEvent, OnOutside, RoutingStrategies.Tunnel);
        DetachedFromVisualTree += (_, _) => { CloseInline(); TopLevel.GetTopLevel(this)?.RemoveHandler(PointerPressedEvent, OnOutside); };
    }

    void OnOutside(object? s, PointerPressedEventArgs e)
    {
        if (_inline == null || e.Source is not Visual v || v == _inline || _inline.IsVisualAncestorOf(v)) return;
        CloseInline();
    }

    void OpenInline(Point at)
    {
        if (_inline != null || !_deckPath.TryGetValue(_item, out var path) || !path.EndsWith(".pptx", StringComparison.OrdinalIgnoreCase)
            || !_deckIds.TryGetValue(_item, out var ids) || _sel < 0 || _sel >= ids.Length) return;
        if (WorkCopy.IsActive(path))
        {
            MainWindow.Current?.Toast("File đang mở trong PowerPoint. Hãy lưu và đóng file trong PowerPoint trước", 10);
            return;
        }
        try
        {
            var lines = SlideEditor.Read(path, ids[_sel]);
            var boxes = SlideEditor.Boxes(path, ids[_sel]);
            double aspect = SlideEditor.Aspect(path), W = _overlay.Bounds.Width, H = _overlay.Bounds.Height;
            // slide nằm giữa khung 16:9, khung này lại nằm giữa vùng xem trước
            double scale = Math.Min(W / 960, H / 540);
            double sw = Math.Min(960, 540 * aspect) * scale, sh = Math.Min(540, 960 / aspect) * scale;
            double ox = (W - sw) / 2, oy = (H - sh) / 2;
            double fx = (at.X - ox) / sw, fy = (at.Y - oy) / sh;

            var hit = boxes.Where(b => b != null && b.Contains(fx, fy)).OrderBy(b => b!.W * b.H).FirstOrDefault();
            var pick = lines.Where((_, i) => hit != null && boxes[i] == hit).ToList();
            if (hit == null)
            {
                if (!boxes.Contains(null)) return;   // chỗ không có chữ
                pick = lines;
                hit = new TextBox01(0, 0, 1, 1);
            }

            var list = new StackPanel { Spacing = 2 };
            _fields.Clear();
            foreach (var line in pick)
            {
                var box = new TextBox { Text = line.Text, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, FontSize = 16, IsReadOnly = line.OldFont };
                if (line.OldFont) ToolTip.SetTip(box, "Font cũ (VNI/TCVN3): hãy sửa trong PowerPoint");
                var f = new Field { Index = line.Index, Start = line.Text, Saved = line.Text, Box = box };
                box.TextChanged += (_, _) =>
                {
                    if (Clean(f) == f.Saved) return;
                    Show("Đang lưu…");
                    _saveTimer.Stop(); _saveTimer.Start();
                };
                box.LostFocus += (_, _) => SaveInline();
                box.AddHandler(KeyDownEvent, (_, e) =>
                {
                    if (e.Key == Key.Escape) { e.Handled = true; box.Text = f.Start; CloseInline(); }
                    else if (e.Key == Key.Enter && e.KeyModifiers.HasFlag(KeyModifiers.Control)) { e.Handled = true; CloseInline(); }
                }, RoutingStrategies.Tunnel);
                _fields.Add(f);
                list.Children.Add(box);
            }
            if (_fields.Count == 0) return;

            SetMode(false);   // màn chiếu đứng hình khi sửa
            var panel = new ScrollViewer { Content = list, Width = Math.Max(hit.W * sw, 160), MaxHeight = Math.Max(hit.H * sh, 120) };
            Canvas.SetLeft(panel, ox + hit.X * sw);
            Canvas.SetTop(panel, oy + hit.Y * sh);
            _inlinePath = path; _inlineSlide = ids[_sel]; _inlineWrote = false;
            _inline = panel;
            _overlay.Children.Add(panel);
            _saveState.IsVisible = false;
            Dispatcher.UIThread.Post(() => _fields.FirstOrDefault()?.Box.Focus());
        }
        catch (Exception ex)
        {
            Logger.Error("Mở ô sửa chữ lỗi", ex);
            MainWindow.Current?.Toast("Không sửa được: " + ex.Message);
        }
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
            Show($"Đã lưu lúc {DateTime.Now:HH:mm:ss}");
            return true;
        }
        catch (Exception ex)
        {
            Logger.Error("Tự lưu chữ lỗi", ex);
            Show("Chưa lưu được: " + ex.Message);
            return false;
        }
    }

    async void CloseInline()
    {
        if (_inline is not { } panel || !SaveInline()) return;   // lưu lỗi thì giữ ô, không mất chữ
        _inline = null;
        _fields.Clear();
        _overlay.Children.Remove(panel);
        _saveState.IsVisible = false;
        if (!_inlineWrote || !_deckPath.TryGetValue(_item, out var path) || path != _inlinePath) return;
        try { await LoadDeckAsync(path, _sel); }
        catch (Exception ex) { Logger.Error("Nạp lại slide sau khi sửa chữ lỗi", ex); }
    }
}
