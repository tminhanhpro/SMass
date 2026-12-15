using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using TrinhChieu.Services;

namespace TrinhChieu.Views;

/// <summary>12.14c: tên lễ sửa ngay trên thanh trên, nút Lưu lễ (có ● khi chưa lưu) và Lễ mới. Lễ đang soạn là lễ ở màn Thư viện.</summary>
public partial class ShowView
{
    bool _barBusy;

    public void RefreshOrderBar()
    {
        try
        {
            _barBusy = true;
            var w = MainWindow.Current;
            if (w == null) return;
            if (!OrderNameBox.IsFocused) OrderNameBox.Text = w.OrderNameNow;
            bool unsaved = w.OrderUnsaved;
            OrderSaveBtn.Content = Loc.T(unsaved ? "● Lưu lễ" : "Lưu lễ");
            ToolTip.SetTip(OrderSaveBtn, Loc.T(unsaved ? "Lễ có thay đổi chưa lưu" : "Lễ đã lưu"));
        }
        catch (Exception ex) { Logger.Error("Cập nhật thanh lễ lỗi", ex); }
        finally { _barBusy = false; }
    }

    void OnOrderNameCommit(object? s, RoutedEventArgs e)
    {
        if (_barBusy) return;
        try
        {
            MainWindow.Current?.SetOrderName(OrderNameBox.Text ?? "");
            RefreshOrderBar();
        }
        catch (Exception ex) { Logger.Error("Đổi tên lễ lỗi", ex); }
    }

    void OnOrderNameKey(object? s, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        e.Handled = true;
        OnOrderNameCommit(null, new RoutedEventArgs());
        Focus();   // trả bàn phím về màn chiếu để phím tới/lui dùng lại được
    }

    void OnOrderSave(object? s, RoutedEventArgs e)
    {
        try
        {
            OnOrderNameCommit(null, e);
            MainWindow.Current?.SaveOrder();
            _newArmed = false;
            RefreshOrderBar();
        }
        catch (Exception ex) { Logger.Error("Lưu lễ từ thanh trên lỗi", ex); }
    }

    bool _newArmed;

    void OnOrderNew(object? s, RoutedEventArgs e)
    {
        try
        {
            if (MainWindow.Current is not { } w) return;
            // Lễ có thay đổi chưa lưu: bấm lần đầu chỉ nhắc, bấm lần nữa mới bỏ bản đang soạn (tránh mất lễ vì chạm nhầm)
            if (w.OrderUnsaved && !_newArmed)
            {
                _newArmed = true;
                w.Toast("Lễ đang soạn chưa lưu. Bấm Lưu lễ trước, hoặc bấm Lễ mới lần nữa để bỏ và làm lễ mới.", 7);
                return;
            }
            _newArmed = false;
            w.NewOrder();
            RefreshOrderBar();
        }
        catch (Exception ex) { Logger.Error("Lễ mới từ thanh trên lỗi", ex); }
    }

    /// <summary>12.14d: nút "Mở lễ" liệt kê các lễ đã lưu (tối đa 30 lễ đầu).</summary>
    void OnOrderOpen(object? s, RoutedEventArgs e)
    {
        try
        {
            if (MainWindow.Current is not { } w || s is not Control anchor) return;
            var names = w.SavedOrderNames();
            if (names.Count == 0) { w.Toast("Chưa có lễ nào được lưu. Soạn lễ rồi bấm Lưu lễ."); return; }
            if (w.OrderUnsaved) w.Toast("Lễ đang soạn chưa lưu; mở lễ khác sẽ thay lễ này", 5);
            var menu = new MenuFlyout();
            foreach (var n in names.Take(30))
            {
                string name = n;
                var item = new MenuItem { Header = name };
                item.Click += (_, _) =>
                {
                    try { w.OpenOrder(name); }
                    catch (Exception ex) { Logger.Error("Mở lễ từ thanh trên lỗi", ex); w.Toast(Loc.T("Không mở được lễ: ") + ex.Message); }
                };
                menu.Items.Add(item);
            }
            if (names.Count > 30) menu.Items.Add(new MenuItem { Header = Loc.TF("… còn {0} lễ, mở ở màn Thư viện", names.Count - 30), IsEnabled = false });
            menu.ShowAt(anchor);
        }
        catch (Exception ex) { Logger.Error("Hiện danh sách lễ lỗi", ex); }
    }

    /// <summary>Nút "Bộ lễ ▾" ở cột Thứ tự lễ: chọn bộ lễ để lên thứ tự lễ ngay (bài đã chọn được giữ ở ô cùng tên).</summary>
    void OnOrderSets(object? s, RoutedEventArgs e)
    {
        try
        {
            if (MainWindow.Current is not { } w || s is not Control anchor) return;
            var menu = new MenuFlyout();
            foreach (var t in OrderStore.Instance.Templates())
            {
                string name = t.Name;
                var item = new MenuItem { Header = name + (t.BuiltIn ? "" : Loc.T("  · bộ lễ của tôi")) + Loc.TF("  ({0} phần)", t.Parts.Length) };
                item.Click += async (_, _) =>
                {
                    try { await w.UseOrderTemplateAsync(name); }
                    catch (Exception ex) { Logger.Error("Chọn bộ lễ ở màn chiếu lỗi", ex); w.Toast(Loc.T("Không đổi được bộ lễ: ") + ex.Message); }
                };
                menu.Items.Add(item);
            }
            menu.Items.Add(new Separator());
            var lib = new MenuItem { Header = Loc.T("Thêm ô, kéo vào vị trí, lưu bộ lễ mới… (mở Thư viện)") };
            lib.Click += (_, _) => w.Navigate("lib");
            menu.Items.Add(lib);
            menu.ShowAt(anchor);
        }
        catch (Exception ex) { Logger.Error("Hiện danh sách bộ lễ lỗi", ex); }
    }

    /// <summary>Nút đổi ngôn ngữ (bên trái nút ⋯): bấm một lần là đổi Tiếng Việt ⇄ English, nhớ lựa chọn cho lần mở sau.</summary>
    void OnLang(object? s, RoutedEventArgs e)
    {
        try { Loc.Set(Loc.IsEn ? "vi" : "en"); }
        catch (Exception ex) { Logger.Error("Đổi ngôn ngữ lỗi", ex); }
    }

    void RefreshLang()
    {
        LangLbl.Text = Loc.IsEn ? "EN" : "VI";
        ToolTip.SetTip(LangBtn, Loc.IsEn ? "Language: English. Click to switch to Tiếng Việt" : "Ngôn ngữ: Tiếng Việt. Bấm để đổi sang English");
        AutomationProperties.SetName(LangBtn, Loc.IsEn ? "Language: English" : "Ngôn ngữ: Tiếng Việt");
    }

    /// <summary>Đổi ngôn ngữ: dựng lại những phần do code vẽ (danh sách thứ tự lễ, dải trang, nhãn, chú thích).</summary>
    void OnLangChanged()
    {
        try
        {
            RefreshLang();
            UpdateRefrainLabel();
            GoLabel.Text = Loc.T(_go ? "GO · đang chiếu" : "GO · đưa bản mới lên");
            BuildOrder();
            BuildThumbs();
            RefreshAll();
            RefreshOrderBar();
            _dayShown = default;   // vẽ lại chú thích ngày phụng vụ
            UpdateClock();
        }
        catch (Exception ex) { Logger.Error("Dịch màn chiếu lỗi", ex); }
    }

    void OnOrderMore(object? s, RoutedEventArgs e)
    {
        try { if (s is Control c) MainWindow.Current?.ShowMoreMenu(c); }
        catch (Exception ex) { Logger.Error("Menu ⋯ ở thanh trên lỗi", ex); }
    }
}
