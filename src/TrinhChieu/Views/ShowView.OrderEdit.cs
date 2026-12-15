using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using TrinhChieu.Services;

namespace TrinhChieu.Views;

/// <summary>Sửa thứ tự lễ ngay trên thẻ ở màn chiếu: kéo thả, xoá, thêm, lưu bộ lễ.</summary>
public partial class ShowView
{
    const string OrderDrag = "show-order-slot";
    bool _orderEditing, _orderDirty;

    async void OnOrderEdit(object? s, RoutedEventArgs e)
    {
        try
        {
            if (MainWindow.Current is not { } w) return;
            if (!_orderEditing && _go) { w.Toast("Đang GO. Hãy chuyển sang EDIT rồi mới sửa thứ tự lễ", 6); return; }
            _orderEditing = !_orderEditing;
            OrderEditBtn.Content = Loc.T(_orderEditing ? "✔ Xong, nạp lại lễ" : "✎ Sửa thứ tự lễ");
            if (_orderEditing) _orderDirty = false;
            else if (_orderDirty) await w.ReloadOrderAsync();
            BuildOrder();
        }
        catch (Exception ex) { Logger.Error("Sửa thứ tự lễ lỗi", ex); MainWindow.Current?.Toast(Loc.T("Không sửa được: ") + ex.Message); }
    }

    void ChangeOrder(Action<ServiceOrder> change)
    {
        MainWindow.Current?.EditOrder(change);
        _orderDirty = true;
        BuildOrderEditor();
        RefreshOrderBar();
    }

    /// <summary>Khung cảnh báo đỏ: chỉ làm khi bấm Đồng ý.</summary>
    void RebuildOrderUi() { if (_orderEditing) BuildOrderEditor(); else BuildOrder(); }

    void Warn(string text, Action yes)
    {
        RebuildOrderUi();
        var ok = new Button { Content = Loc.T("Đồng ý"), Background = Brushes.White, Foreground = Brushes.DarkRed };
        var no = new Button { Content = Loc.T("Huỷ"), Background = Brushes.White, Foreground = Brushes.Black };
        ok.Click += (_, _) =>
        {
            try { RebuildOrderUi(); yes(); }   // ẩn khung cảnh báo ngay khi đã đồng ý
            catch (Exception ex) { Logger.Error("Sửa thứ tự lễ lỗi", ex); MainWindow.Current?.Toast(Loc.T("Không làm được: ") + ex.Message); RebuildOrderUi(); }
        };
        no.Click += (_, _) => RebuildOrderUi();
        var box = new StackPanel { Spacing = 8 };
        box.Children.Add(new TextBlock { Text = "⚠ " + text, TextWrapping = TextWrapping.Wrap, Foreground = Brushes.White, FontWeight = FontWeight.Bold });
        box.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { ok, no } });
        var card = new Border { Background = Brushes.Firebrick, CornerRadius = new CornerRadius(8), Padding = new Thickness(10), Child = box };
        OrderList.Children.Insert(0, card);
        card.BringIntoView();
    }

    /// <summary>Reset ngay ở danh sách thường: bỏ bài khỏi phần (hoặc mọi phần) rồi nạp lại lễ.</summary>
    void ResetFromList(int? shownIndex)
    {
        if (MainWindow.Current is not { } w) return;
        if (_go) { w.Toast("Đang GO. Hãy chuyển sang EDIT rồi mới reset", 6); return; }
        var live = w.CurrentOrder.Slots.Where(x => !x.Off).ToList();
        string what = shownIndex is { } k && k < live.Count
            ? Loc.TF("BỎ file đang có ở số {0}. {1}? (phần vẫn giữ trong thứ tự lễ)", k + 1, Loc.T(live[k].Part))
            : Loc.T("BỎ HẾT bài ở mọi phần của thứ tự lễ? (các phần vẫn giữ nguyên)");
        Warn(what, () =>
        {
            if (_order != null)   // cả bản đang hiển thị trên màn chiếu, để chắc chắn bài cũ không quay lại
            {
                if (shownIndex is { } si) { if (si < _order.Slots.Count) OrderStore.Assign(_order.Slots[si], 0, "", ""); }
                else foreach (var x in _order.Slots) OrderStore.Assign(x, 0, "", "");
            }
            string part = shownIndex is { } p && p < _parts.Length ? _parts[p] : "";
            w.EditOrder(o =>
            {
                var act = o.Slots.Where(x => !x.Off).ToList();
                if (shownIndex is { } i) { if (i < act.Count) OrderStore.Assign(act[i], 0, "", ""); }
                else foreach (var x in o.Slots) OrderStore.Assign(x, 0, "", "");
            });
            ClearLoaded(shownIndex, w.CurrentOrder);   // trống ngay, không nạp lại gì
            if (part.Length > 0) w.OpenLibraryFor(part);   // quay lại: chỉ nạp lại nếu có chọn bài mới
        });
    }

    void BuildOrderEditor()
    {
        if (MainWindow.Current is not { } w) return;
        OrderList.Children.Clear();
        var slots = w.CurrentOrder.Slots;
        for (int i = 0; i < slots.Count; i++)
        {
            int idx = i;
            var slot = slots[i];
            var text = new TextBlock { Text = $"⠿ {i + 1}. {Loc.T(slot.Part)}" + (slot.Empty ? "" : "\n" + slot.Title), TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center };
            var del = new Button { Content = "✕", Foreground = Brushes.Red, FontWeight = FontWeight.Bold };
            del.Click += (_, _) => Warn(Loc.TF("XOÁ số {0}. {1} khỏi thứ tự lễ?", idx + 1, Loc.T(slot.Part)), () => ChangeOrder(o => o.Slots.Remove(slot)));
            var reset = new Button { Content = "↻", FontWeight = FontWeight.Bold, IsEnabled = !slot.Empty };
            ToolTip.SetTip(reset, Loc.T("Reset phần này: bỏ file đang có để nhập bài mới"));
            reset.Click += (_, _) => Warn(Loc.TF("BỎ file đang có ở số {0}. {1}? (phần vẫn giữ trong thứ tự lễ)", idx + 1, Loc.T(slot.Part)), () => ChangeOrder(o => OrderStore.Assign(slot, 0, "", "")));
            var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto,Auto"), Children = { text, reset, del } };
            Grid.SetColumn(reset, 1); Grid.SetColumn(del, 2);
            var row = new Border { Child = grid, Padding = new Thickness(8), BorderThickness = new Thickness(2), BorderBrush = Brushes.Gray, CornerRadius = new CornerRadius(8), Background = Brushes.Transparent, Cursor = new Cursor(StandardCursorType.Hand) };
            row.PointerPressed += async (_, e) =>
            {
                if (!e.GetCurrentPoint(row).Properties.IsLeftButtonPressed) return;
                var data = new DataObject();
                data.Set(OrderDrag, slot);
                await DragDrop.DoDragDrop(e, data, DragDropEffects.Move);
            };
            DragDrop.SetAllowDrop(row, true);
            row.AddHandler(DragDrop.DragOverEvent, (object? _, DragEventArgs e) =>
            {
                if (!e.Data.Contains(OrderDrag)) return;
                e.DragEffects = DragDropEffects.Move; e.Handled = true;
                row.BorderBrush = Brushes.Red; row.Background = new SolidColorBrush(Color.Parse("#55FF0000"));
            });
            row.AddHandler(DragDrop.DragLeaveEvent, (object? _, DragEventArgs _) => { row.BorderBrush = Brushes.Gray; row.Background = Brushes.Transparent; });
            row.AddHandler(DragDrop.DropEvent, (object? _, DragEventArgs e) =>
            {
                if (e.Data.Get(OrderDrag) is not OrderSlot from) return;
                e.Handled = true;
                if (from == slot) { BuildOrderEditor(); return; }
                Warn(Loc.TF("CHUYỂN \"{0}\" sang vị trí số {1}?", Loc.T(from.Part), idx + 1), () => ChangeOrder(o => { o.Slots.Remove(from); o.Slots.Insert(Math.Min(idx, o.Slots.Count), from); }));
            });
            OrderList.Children.Add(row);
        }

        var part = new ComboBox { ItemsSource = OrderStore.KnownParts(), ItemTemplate = Loc.Items, SelectedIndex = 0, HorizontalAlignment = HorizontalAlignment.Stretch };
        var add = new Button { Content = Loc.T("+ Thêm thứ tự") };
        add.Classes.Add("chip");
        add.Click += (_, _) => ChangeOrder(o => o.Slots.Add(new OrderSlot { Part = part.SelectedItem as string ?? "Khác" }));

        var sets = new ComboBox { ItemsSource = OrderStore.Instance.Templates().Select(t => t.Name).ToList(), ItemTemplate = Loc.Items, PlaceholderText = Loc.T("Bộ lễ có sẵn"), HorizontalAlignment = HorizontalAlignment.Stretch };
        sets.SelectedItem = w.CurrentOrder.Template;
        var save = new Button { Content = Loc.T("Lưu vào bộ lễ này") };
        save.Classes.Add("chip");
        save.Click += (_, _) =>
        {
            if (sets.SelectedItem is not string name) { w.Toast("Hãy chọn một bộ lễ"); return; }
            Warn(Loc.TF("GHI ĐÈ bộ lễ \"{0}\" bằng thứ tự đang sửa?", name), () => SaveSet(name, false));
        };
        var newName = new TextBox { Watermark = Loc.T("Tên bộ lễ mới") };
        var saveNew = new Button { Content = Loc.T("Lưu tên mới") };
        saveNew.Classes.Add("chip");
        saveNew.Click += (_, _) =>
        {
            var name = (newName.Text ?? "").Trim();
            if (name.Length == 0) { w.Toast("Hãy gõ tên bộ lễ mới"); return; }
            if (OrderStore.Instance.Templates().Any(t => t.Name.Equals(name, StringComparison.OrdinalIgnoreCase))) { w.Toast("Tên này đã có, hãy chọn nó ở danh sách bộ lễ để ghi đè"); return; }
            try { SaveSet(name, true); }
            catch (Exception ex) { Logger.Error("Lưu bộ lễ lỗi", ex); w.Toast(Loc.T("Không lưu được: ") + ex.Message); }
        };
        var resetAll = new Button { Content = Loc.T("↻ Reset tất cả để nhập mới từ đầu") };
        resetAll.Classes.Add("chip");
        resetAll.Click += (_, _) => Warn(Loc.T("BỎ HẾT bài ở mọi phần của thứ tự lễ? (các phần vẫn giữ nguyên)"), () => ChangeOrder(o => { foreach (var x in o.Slots) OrderStore.Assign(x, 0, "", ""); }));
        foreach (Control c in new Control[] { resetAll, part, add, sets, save, newName, saveNew }) OrderList.Children.Add(c);
    }

    void SaveSet(string name, bool isNew)
    {
        ChangeOrder(o =>
        {
            var parts = o.Slots.Select(x => x.Part).ToArray();
            if (isNew) OrderStore.Instance.SaveTemplate(name, parts);
            else OrderStore.Instance.OverwriteTemplate(name, parts);
            o.Template = name;
        });
        MainWindow.Current?.Toast(Loc.T("Đã lưu bộ lễ ") + name);
    }
}
