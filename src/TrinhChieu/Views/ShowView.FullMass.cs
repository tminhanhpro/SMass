using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Platform.Storage;
using TrinhChieu.Services;

namespace TrinhChieu.Views;

/// <summary>File tổng lễ trên màn chiếu: nút định vị, thay file từng phần, chiếu liền mạch.</summary>
public partial class ShowView
{
    OrderSlot? FullSlot(int i) => _order != null && i >= 0 && i < _order.Slots.Count && i < _firstExtra && _order.Slots[i].Full.Length > 0 ? _order.Slots[i] : null;

    /// <summary>Sang phần kế (dir = 1) hoặc phần trước (-1), bỏ qua phần chưa có bài.</summary>
    bool CrossPart(int dir)
    {
        if (_item >= _firstExtra) return false;
        for (int j = _item + dir; j >= 0 && j < Math.Min(_parts.Length, _firstExtra); j += dir)
        {
            if (_order != null && !_deck.ContainsKey(j)) continue;
            LoadItem(j, dir > 0 ? 0 : int.MaxValue);
            BuildOrder();
            return true;
        }
        return false;
    }

    Control FullRow(Button part, int i, OrderSlot slot)
    {
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto,Auto"), Children = { part } };
        var swap = new Button { Content = "⇄" };
        swap.Classes.Add("chip");
        ToolTip.SetTip(swap, Loc.T("Thay phần này bằng file khác (file tổng lễ giữ nguyên)"));
        swap.Click += async (_, _) => await SwapAsync(i, false);
        Grid.SetColumn(swap, 1);
        row.Children.Add(swap);
        if (slot.Path != slot.Cut)
        {
            var back = new Button { Content = "↻" };
            back.Classes.Add("chip");
            ToolTip.SetTip(back, Loc.T("Dùng lại nội dung trong file tổng lễ"));
            back.Click += async (_, _) => await SwapAsync(i, true);
            Grid.SetColumn(back, 2);
            row.Children.Add(back);
        }
        return row;
    }

    async Task SwapAsync(int i, bool restore)
    {
        try
        {
            if (MainWindow.Current is not { } w || TopLevel.GetTopLevel(this) is not { } top) return;
            if (_go) { w.Toast("Đang GO. Hãy chuyển sang EDIT rồi mới thay file", 6); return; }
            string path = "", title = "";
            long songId = 0;
            if (!restore)
            {
                // hỏi lấy file thay thế từ đâu: máy tính hay thư viện
                Window owner = top as Window ?? w;
                int src = await ChoiceDialog.AskAsync(owner, Loc.T("Thay phần này bằng file khác"), Loc.T("Lấy file thay thế từ đâu? (file tổng lễ giữ nguyên)"),
                    Loc.T("Từ máy tính (PC)"), Loc.T("Từ thư viện"), Loc.T("Huỷ"));
                if (src == 0)
                {
                    var picked = await top.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
                    {
                        Title = Loc.T("Chọn file thay cho phần này"),
                        FileTypeFilter = new[] { new FilePickerFileType("PowerPoint") { Patterns = new[] { "*.pptx", "*.ppt", "*.pps", "*.ppsx" } } },
                    });
                    if (picked.Count == 0 || picked[0].TryGetLocalPath() is not { } p) return;
                    path = p; title = Path.GetFileNameWithoutExtension(p);
                }
                else if (src == 1)
                {
                    var active = w.CurrentOrder.Slots.Where(x => !x.Off).ToList();
                    if (i >= active.Count) return;
                    var made = await PickDialog.AskAsync(owner, active[i]);
                    if (made == null) return;
                    path = made.Path; title = made.Title; songId = made.SongId;
                }
                else return;
            }
            w.EditOrder(o =>
            {
                var act = o.Slots.Where(x => !x.Off).ToList();
                if (i >= act.Count || act[i].Full.Length == 0) return;
                var s = act[i];
                if (restore) OrderStore.Assign(s, 0, Path.GetFileNameWithoutExtension(s.Full) + " · " + s.Part, s.Cut);
                else OrderStore.Assign(s, songId, title, path);
            });
            await w.ReloadOrderAsync();
            if (i < _parts.Length) { LoadItem(i, 0); BuildOrder(); }
        }
        catch (Exception ex) { Logger.Error("Thay file phần lễ lỗi", ex); MainWindow.Current?.Toast("Không thay được: " + ex.Message); }
    }

    Button LocateButton()
    {
        var b = new Button { Content = Loc.T("📍 Định vị phần lễ"), HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Center };
        b.Classes.Add("chip");
        b.Click += async (_, _) =>
        {
            try
            {
                if (MainWindow.Current is not { } w || TopLevel.GetTopLevel(this) is not Window top) return;
                if (_go) { w.Toast("Đang GO. Hãy chuyển sang EDIT rồi mới định vị", 6); return; }
                string? path = w.CurrentOrder.Slots.FirstOrDefault(s => s.Full.Length > 0)?.Full;
                if (path == null)
                {
                    var picked = await top.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
                    {
                        Title = Loc.T("Chọn file tổng lễ"),
                        FileTypeFilter = new[] { new FilePickerFileType("PowerPoint") { Patterns = new[] { "*.pptx", "*.ppt", "*.pps", "*.ppsx" } } },
                    });
                    if (picked.Count == 0) return;
                    path = picked[0].TryGetLocalPath();
                }
                if (path != null) await FullMassDialog.OpenAsync(top, path);
            }
            catch (Exception ex) { Logger.Error("Định vị phần lễ lỗi", ex); MainWindow.Current?.Toast("Không định vị được: " + ex.Message); }
        };
        return b;
    }

    /// <summary>Thêm file: hỏi phần lễ hay tổng lễ (hỏi một lần, sau đó nhớ). true = đã xử lý hoặc đã huỷ.</summary>
    async Task<bool> HandledAsFullMassAsync(string path)
    {
        if (TopLevel.GetTopLevel(this) is not Window top) return false;
        string deck = await EnsurePptxAsync(path);
        if (!DeckKind.IsOpenXml(deck)) return false;
        var ids = DeckPick.Read(deck).Select(s => s.Id).ToList();
        var info = FullMass.Load(FullMass.Dir, deck, ids);
        if (info == null)
        {
            var full = await FullMassDialog.AskAsync(top, "File này là phần lễ hay tổng lễ (từ nhập lễ đến kết lễ)?", "Tổng lễ", "Phần lễ");
            if (full == null) return true;
            if (full == false) { FullMass.Save(FullMass.Dir, new FullMass.Info { Path = deck, SlideIds = ids }); return false; }
        }
        else if (info.Marks.Count == 0) return false;
        await FullMassDialog.OpenAsync(top, path);
        return true;
    }
}
