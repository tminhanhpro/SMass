using Avalonia.Controls;
using Avalonia.Markup.Xaml;
using Avalonia.Threading;
using TrinhChieu.Services;

namespace TrinhChieu.Views;

public partial class MainWindow : Window
{
    public static MainWindow? Current { get; private set; }

    readonly ShowView _show = new();
    /// <summary>Trang chiếu (Cài đặt dùng để áp lại các màn chiếu khi đổi Bật/Tắt).</summary>
    public ShowView ShowPage => _show;
    readonly LibraryView _lib = new();
    readonly SettingsView _settings = new();
    readonly PasteView _paste = new();
    DispatcherTimer? _toastTimer;

    public MainWindow()
    {
        InitializeComponent();
        Current = this;
        ThemeService.Changed += ApplyFont;
        Loc.Changed += OnLangChanged;
        ApplyFont();
        Navigate("show");
        if (Program.StartupNotice is { } notice)   // 3.9: vừa khôi phục thư viện ở lần mở này
            DispatcherTimer.RunOnce(() => Toast(notice, 14), TimeSpan.FromSeconds(1));
        DispatcherTimer.RunOnce(() => _ = OfferRecoverAsync(), TimeSpan.FromSeconds(2));   // 13.3
        if (!Program.SmokeMode) DispatcherTimer.RunOnce(() => _ = AutoUpdateCheckAsync(), TimeSpan.FromSeconds(20));   // 10.2
    }

    /// <summary>10.2: tự kiểm tra bản mới sau khi mở app 20 giây (tối đa mỗi 20 giờ). Chỉ báo; không tải, không cài. Đang chiếu hoặc livestream thì không kiểm và không báo.</summary>
    async Task AutoUpdateCheckAsync()
    {
        try
        {
            var st = SettingsStore.Load();
            if (!UpdateCheck.ShouldAutoCheck(st.AutoCheckUpdate, st.LastUpdateCheck, DateTime.UtcNow, ServiceState.Active)) return;
            var r = await UpdateCheck.CheckAsync();
            st = SettingsStore.Load();   // người dùng có thể đã đổi cài đặt trong lúc chờ mạng
            if (r.Kind != UpdateCheck.Kind.Error) { st.LastUpdateCheck = DateTime.UtcNow.ToString("o"); SettingsStore.Save(st); }
            if (UpdateCheck.ShouldNotify(r, st.SkippedVersion, ServiceState.Active))
                Toast(Loc.TF("Có bản mới {0} (đang dùng {1}). Xem ở Cài đặt > Giới thiệu > Kiểm tra bản mới. App không tự cài, hãy cài ngoài giờ lễ.", r.Release!.Tag, UpdateCheck.Current), 14);
        }
        catch (Exception ex) { Logger.Error("Tự kiểm tra bản mới lỗi", ex); }
    }

    /// <summary>13.3: còn bản làm việc chưa chép về file gốc (app tắt đột ngột lần trước) thì hỏi khôi phục.</summary>
    async Task OfferRecoverAsync()
    {
        try
        {
            var orphans = await Task.Run(WorkCopy.FindOrphans);
            if (orphans.Count == 0) return;
            var choice = await RecoverDialog.AskAsync(this, orphans);
            if (choice == RecoverDialog.Choice.Later) return;
            if (choice == RecoverDialog.Choice.Discard)
            {
                foreach (var o in orphans) WorkCopy.DiscardOrphan(o);
                Toast("Đã bỏ chỗ sửa dở");
                return;
            }
            int ok = 0;
            var notes = new List<string>();
            foreach (var o in orphans)
            {
                var r = await Task.Run(() => WorkCopy.Recover(o));
                if (r.Ok) ok++;
                if (!r.Ok || r.SavedAs != null) notes.Add(r.Message);
            }
            Toast(notes.Count == 0 ? Loc.TF("Đã khôi phục {0} file", ok) : string.Join("  ", notes), notes.Count == 0 ? 6 : 15);
        }
        catch (Exception ex) { Logger.Error("Hỏi khôi phục bản sửa dở lỗi", ex); }
    }

    private void InitializeComponent() => AvaloniaXamlLoader.Load(this);

    /// <summary>Đổi ngôn ngữ: dịch cả các màn đang ẩn (Thư viện, Cài đặt...) để vào màn nào cũng đúng ngôn ngữ.</summary>
    void OnLangChanged()
    {
        Loc.Apply(this);
        Loc.Apply(_show); Loc.Apply(_lib); Loc.Apply(_settings); Loc.Apply(_paste);
    }

    void ApplyFont() => FontSize = 14 * ThemeService.Scale;

    bool _exitConfirmed, _askingExit;

    // Người dùng bấm X hoặc Alt+F4 thì luôn hỏi; app tự đóng hoặc Windows tắt máy thì không chặn.
    protected override async void OnClosing(WindowClosingEventArgs e)
    {
        base.OnClosing(e);
        if (ShowView.MassOn && e.CloseReason != WindowCloseReason.OSShutdown)
        {
            e.Cancel = true;
            Toast("Đang Lễ: không thoát được. Tắt nút \"Đang Lễ\" trước", 6);   // Toast() tự dịch
            return;
        }
        if (_exitConfirmed || e.IsProgrammatic || e.CloseReason != WindowCloseReason.WindowClosing) return;
        e.Cancel = true;
        if (_askingExit) return;
        _askingExit = true;
        try
        {
            if (await ExitDialog.AskAsync(this)) { _exitConfirmed = true; Close(); }
        }
        catch (Exception ex) { Logger.Error("Hộp hỏi thoát lỗi", ex); _exitConfirmed = true; Close(); }
        finally { _askingExit = false; }
    }

    protected override void OnClosed(EventArgs e)
    {
        SelfLive.Shutdown();   // 9.3c: dừng êm buổi phát tự động, không để FFmpeg mồ côi
        PowerPointService.ShutdownOwned();
        base.OnClosed(e);
    }

    public async Task ShowOrderAsync(ServiceOrder order)
    {
        Navigate("show");
        await _show.LoadOrderAsync(order);
    }

    public void Navigate(string page)
    {
        if (page == "show" && _reloadOnShow)
        {
            _reloadOnShow = false;
            if (_show.NeedsReload(_lib.CurrentOrder)) _ = _show.LoadOrderAsync(_lib.CurrentOrder);   // không chọn gì thì không nạp gì
        }
        if (page == "set") { _ = OpenSettingsAsync(); return; }   // 3.11: Cài đặt có thể hỏi PIN
        Host.Content = page switch { "lib" => _lib, "paste" => _paste, _ => _show };
        Loc.Apply(Host.Content as Control);   // màn vừa mở được dịch theo ngôn ngữ đang chọn
        if (page == "show") _show.RefreshOrderBar();   // 12.14c
        if (page == "lib") GuideDialog.Mark(GuideDialog.StepLibrary);
    }

    bool _askingPin;

    async Task OpenSettingsAsync()
    {
        if (_askingPin) return;
        _askingPin = true;
        try
        {
            if (!await PinDialog.AllowAsync(this, Loc.T("mở Cài đặt"))) return;
            _settings.Refresh();
            Host.Content = _settings;
        }
        catch (Exception ex) { Logger.Error("Không mở được Cài đặt", ex); }
        finally { _askingPin = false; }
    }

    // 12.14c: tên lễ và nút Lưu/Mới trên thanh trên của màn chiếu
    public string OrderNameNow => _lib.OrderNameNow;
    public bool OrderUnsaved => _lib.OrderUnsaved;
    public void SetOrderName(string name) => _lib.SetOrderName(name);
    public void RefreshAutoOrderName() => _lib.RefreshAutoName();
    public bool SaveOrder() => _lib.SaveOrderFromBar();
    public void NewOrder() => _lib.NewOrderFromBar();
    public void OpenOrder(string name) { _lib.OpenOrderByName(name); _show.RefreshOrderBar(); }
    public IReadOnlyList<string> SavedOrderNames() => _lib.SavedOrderNames();

    /// <summary>Chọn bộ lễ ở màn chiếu: thứ tự lễ đổi theo bộ lễ rồi nạp lại lên màn chiếu (bài đã chọn được giữ).</summary>
    public async Task UseOrderTemplateAsync(string name)
    {
        if (!_lib.UseTemplate(name)) { Toast("Không thấy bộ lễ này"); return; }
        _show.RefreshOrderBar();
        await _show.LoadOrderAsync(_lib.CurrentOrder);
    }
    bool _reloadOnShow;   // vừa reset một phần: quay lại màn chiếu thì nạp lại lễ để có bài mới
    public void OpenLibraryFor(string part) { _reloadOnShow = true; Navigate("lib"); _lib.FilterFor(part); }
    public ServiceOrder CurrentOrder => _lib.CurrentOrder;
    public void EditOrder(Action<ServiceOrder> change) => _lib.EditOrder(change);
    public Task ReloadOrderAsync() => _show.LoadOrderAsync(_lib.CurrentOrder);
    public void ShowMoreMenu(Control anchor) => _lib.ShowMoreMenu(anchor);

    readonly HashSet<Control> _flashing = new();

    /// <summary>12.18c "Chỉ chỗ": chuyển sang màn <paramref name="page"/> ("lib" hoặc "show") rồi nháy control tên <paramref name="name"/> vài lần để người dùng thấy chỗ cần bấm.</summary>
    public void PointAt(string page, string name)
    {
        try
        {
            Navigate(page);
            DispatcherTimer.RunOnce(() =>
            {
                try
                {
                    Control view = page == "lib" ? _lib : _show;
                    var target = view.FindControl<Control>(name);
                    if (target == null) { Toast("Không tìm thấy chỗ này trên màn hình"); return; }
                    target.BringIntoView();
                    Flash(target);
                }
                catch (Exception ex) { Logger.Error("Chỉ chỗ lỗi", ex); }
            }, TimeSpan.FromMilliseconds(250));
        }
        catch (Exception ex) { Logger.Error("Chỉ chỗ lỗi", ex); }
    }

    void Flash(Control c)
    {
        if (!_flashing.Add(c)) return;
        double orig = c.Opacity;
        int n = 0;
        var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(280) };
        t.Tick += (_, _) =>
        {
            n++;
            c.Opacity = n % 2 == 1 ? 0.2 : orig;
            if (n >= 8) { c.Opacity = orig; t.Stop(); _flashing.Remove(c); }
        };
        t.Start();
    }

    public void Toast(string msg, double seconds = 2.8)
    {
        ToastText.Text = Loc.T(msg);
        ToastBox.IsVisible = true;
        _toastTimer?.Stop();
        _toastTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(seconds) };
        _toastTimer.Tick += (_, _) => { ToastBox.IsVisible = false; _toastTimer?.Stop(); };
        _toastTimer.Start();
    }
}
