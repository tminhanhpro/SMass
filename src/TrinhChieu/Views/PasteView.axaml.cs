using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Avalonia.Platform.Storage;
using TrinhChieu.Controls;
using TrinhChieu.Services;

namespace TrinhChieu.Views;

/// <summary>Bước 3.8 (ảnh 10, cột trái): dán lời, chọn mẫu, xem trước các slide rồi mới lưu thành file .pptx và thêm vào thư viện.
/// Bước 3.9 (ảnh 10, cột phải): sao lưu thư viện, cài đặt, điệp khúc, thứ tự lễ ra USB và khôi phục từ gói sao lưu.</summary>
public partial class PasteView : UserControl
{
    LyricSplitter.Template _template = LyricSplitter.Templates[0];
    string _previewKey = "";   // nội dung (mẫu + tên + lời) của lần xem trước gần nhất; khác với hiện tại thì phải xem trước lại trước khi lưu
    bool _busy;

    public PasteView()
    {
        InitializeComponent();
        BuildTemplateChips();
        ShowTemplateHint();
        var saved = ThemeService.Settings.BackupTo;
        if (saved.Length > 0 && Directory.Exists(saved)) _root = saved;
        RefreshBackup();
        AttachedToVisualTree += (_, _) => RefreshBackup();   // mỗi lần mở màn này thì quét lại USB
        Loc.Changed += OnLangChanged;
    }

    /// <summary>14.4: đổi ngôn ngữ thì vẽ lại nút mẫu, gợi ý mẫu, các slide xem trước và phần sao lưu.</summary>
    void OnLangChanged()
    {
        try
        {
            BuildTemplateChips();
            ShowTemplateHint();
            if (_previewKey.Length > 0) ShowPreview();
            RefreshBackup();
        }
        catch (Exception ex) { Logger.Error("Dịch màn Dán lời lỗi", ex); }
    }

    /// <summary>Tên hiện trên slide xem trước: "Câu 2 · 1/3" → "Verse 2 · 1/3". Tên gốc (tiếng Việt) vẫn dùng để ghi file.</summary>
    internal static string LabelText(string label)
    {
        foreach (var w in new[] { "Câu", "Đoạn" })
            if (label.StartsWith(w + " ", StringComparison.Ordinal)) return Loc.T(w) + label[w.Length..];
        return Loc.T(label);
    }

    private void InitializeComponent() => AvaloniaXamlLoader.Load(this);

    void BuildTemplateChips()
    {
        TemplateChips.Children.Clear();
        foreach (var t in LyricSplitter.Templates)
        {
            var b = new Button { Content = Loc.T(t.Name) };
            b.Classes.Add("chip");
            b.Classes.Set("active", t == _template);
            b.Click += (_, _) =>
            {
                _template = t;
                BuildTemplateChips();
                ShowTemplateHint();
                if (_previewKey.Length > 0) ShowPreview();   // đã xem trước rồi thì đổi mẫu là cập nhật luôn
            };
            TemplateChips.Children.Add(b);
        }
    }

    void ShowTemplateHint()
    {
        var t = _template;
        string s = Loc.T(t.TitleSlide ? "Đoạn đầu là tựa bài (slide riêng). " : "Không có slide tựa bài. ");
        s += t.RepeatRefrain ? Loc.T("Đoạn bắt đầu bằng ĐK hoặc Điệp khúc được chèn lại sau mỗi câu. ") : "";
        s += Loc.TF("Mỗi slide tối đa {0} dòng, đoạn dài hơn tự chia đều. ", t.MaxLines);
        if (t.Part.Length > 0) s += Loc.TF("Khi lưu, bài được gán phần lễ \"{0}\".", Loc.T(t.Part));
        TemplateHint.Text = s.Trim();
    }

    string Key() => _template.Name + "\u0001" + (TitleBox.Text ?? "").Trim() + "\u0001" + (LyricBox.Text ?? "");

    void SetStatus(string text, bool error = false)
    {
        StatusText.Text = text;
        StatusText.IsVisible = text.Length > 0;
    }

    void OnBack(object? s, RoutedEventArgs e) => MainWindow.Current?.Navigate("lib");

    void OnPreview(object? s, RoutedEventArgs e) => ShowPreview();

    /// <summary>Chia lời theo mẫu và vẽ các slide ở cột phải. Trả về kết quả (null nếu chưa có lời).</summary>
    LyricSplitter.Result? ShowPreview()
    {
        var res = LyricSplitter.Split(LyricBox.Text, _template, TitleBox.Text);
        PreviewPanel.Children.Clear();
        if (res.Slides.Count == 0)
        {
            _previewKey = "";
            PreviewCaption.Text = Loc.T("XEM TRƯỚC");
            PreviewNote.Text = Loc.T("Chưa có lời để chia. Dán lời vào ô bên trái (dòng trống là sang slide mới).");
            return null;
        }
        _previewKey = Key();
        PreviewCaption.Text = Loc.TF("XEM TRƯỚC · {0} SLIDE", res.Slides.Count);
        string note = Loc.T("Kiểm tra từng slide. Sai chỗ nào thì sửa lời (thêm hoặc bớt dòng trống) rồi bấm \"Xem trước\" lại. Hài lòng thì bấm \"Tạo slide\".");
        if (res.Notes.Count > 0) note += "\n" + string.Join("\n", res.Notes.Select(n => "• " + n));
        PreviewNote.Text = note;
        int i = 0;
        foreach (var sl in res.Slides)
        {
            i++;
            var cap = new TextBlock { Text = $"{i}. {LabelText(sl.Label).ToUpperInvariant()}" + (sl.Refrain ? " · " + Loc.T("ĐK").ToUpperInvariant() : "") };
            cap.Classes.Add("caps");
            var stack = new StackPanel { Spacing = 4, Width = 250 };
            stack.Children.Add(cap);
            stack.Children.Add(new SlidePreview
            {
                Text = sl.Text,
                TextSize = PptxWriter.FontSize(sl.Text.Replace("\r", "").Trim('\n'), sl.Label == "Tựa bài") * 0.8,
                IsHitTestVisible = false,
            });
            var box = new Border { Margin = new Avalonia.Thickness(0, 0, 10, 10), Child = stack };
            PreviewPanel.Children.Add(box);
        }
        return res;
    }

    static string SafeFileName(string title)
    {
        var bad = Path.GetInvalidFileNameChars();
        string n = new string(title.Select(c => bad.Contains(c) ? ' ' : c).ToArray());
        n = string.Join(' ', n.Split(' ', StringSplitOptions.RemoveEmptyEntries)).Trim(' ', '.');
        if (n.Length > 80) n = n[..80].Trim();
        return n.Length == 0 ? "Bai moi" : n;
    }

    async void OnCreate(object? s, RoutedEventArgs e)
    {
        if (_busy) return;
        var mw = MainWindow.Current;
        // Bắt buộc xem trước trước khi lưu: nếu lời, tên hoặc mẫu đã đổi từ lần xem trước, hiện lại rồi bắt bấm lần nữa
        if (_previewKey != Key())
        {
            var shown = ShowPreview();
            if (shown == null) { mw?.Toast(Loc.T("Chưa có lời để tạo slide")); return; }
            SetStatus(Loc.T("Đã hiện các slide ở bên phải. Xem lại rồi bấm \"Tạo slide\" lần nữa để lưu."));
            mw?.Toast(Loc.T("Xem lại các slide rồi bấm Tạo slide lần nữa"));
            return;
        }
        var res = LyricSplitter.Split(LyricBox.Text, _template, TitleBox.Text);
        if (res.Slides.Count == 0) { mw?.Toast(Loc.T("Chưa có lời để tạo slide")); return; }
        string title = (TitleBox.Text ?? "").Trim();
        if (title.Length == 0) title = res.Title;
        if (title.Length == 0) { SetStatus(Loc.T("Nhập tên bài ở ô phía trên (mẫu này không có slide tựa nên app chưa biết tên bài).")); mw?.Toast(Loc.T("Nhập tên bài trước")); return; }

        _busy = true;
        PreviewBtn.IsEnabled = false;
        CreateBtn.IsEnabled = false;
        try
        {
            var top = TopLevel.GetTopLevel(this);
            if (top == null) return;
            var file = await top.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                Title = Loc.T("Lưu file PowerPoint của bài"),
                SuggestedFileName = SafeFileName(title) + ".pptx",
                DefaultExtension = "pptx",
                ShowOverwritePrompt = true,
                FileTypeChoices = new[] { new FilePickerFileType("PowerPoint") { Patterns = new[] { "*.pptx" } } },
            });
            string? path = file?.TryGetLocalPath();
            if (file == null) return;   // người dùng bấm Hủy
            if (path == null) { SetStatus(Loc.T("Không lưu được vào vị trí này (không phải thư mục trên máy). Chọn thư mục khác.")); return; }
            if (!path.EndsWith(".pptx", StringComparison.OrdinalIgnoreCase)) path += ".pptx";

            var slides = res.Slides;
            var part = _template.Part;
            string msg = await Task.Run(() =>
            {
                bool existed = File.Exists(path);
                if (existed) BackupService.Backup(path);          // đè file cũ thì sao lưu trước (giữ 3 bản)
                PptxWriter.Write(path, slides, overwrite: existed);
                var db = LibraryDb.Instance;
                long? have = db.FindSongByPath(path);
                string inLib;
                if (have != null) inLib = Loc.T("File này đã có trong thư viện nên giữ nguyên bài cũ (lời sẽ được đọc lại tự động).");
                else
                {
                    long id = db.AddSong(title);
                    db.AddFile(id, path);
                    if (part.Length > 0) db.SetParts(id, new[] { part });
                    inLib = part.Length > 0 ? Loc.TF("Đã thêm bài \"{0}\" vào thư viện (phần lễ {1}).", title, Loc.T(part)) : Loc.TF("Đã thêm bài \"{0}\" vào thư viện (chưa có mùa, phần lễ).", title);
                }
                return Loc.TF("Đã tạo {0} slide", slides.Count) + (existed ? Loc.T(" (đè lên file cũ, bản cũ đã sao lưu)") : "") + Loc.TF("\nFile: {0}\n{1}", path, inLib);
            });
            Logger.Info("Dán lời: " + msg.Replace('\n', ' '));
            SetStatus(msg);
            mw?.Toast(Loc.TF("Đã tạo {0} slide", slides.Count));
        }
        catch (Exception ex)
        {
            Logger.Error("Tạo slide từ lời dán lỗi", ex);
            SetStatus(Loc.T("Không tạo được file: ") + ex.Message);
            mw?.Toast(Loc.T("Không tạo được file"));
        }
        finally
        {
            _busy = false;
            PreviewBtn.IsEnabled = true;
            CreateBtn.IsEnabled = true;
        }
    }

    // ---------- 3.9: sao lưu và khôi phục ----------

    string? _root;               // ổ hoặc thư mục sao lưu đang chọn
    BackupInfo? _restoreInfo;    // gói đang chờ người dùng xác nhận khôi phục
    bool _bkBusy;

    void SetBk(string text)
    {
        BackupStatus.Text = text;
        BackupStatus.IsVisible = text.Length > 0;
    }

    void SetBkBusy(bool busy)
    {
        _bkBusy = busy;
        BackupBtn.IsEnabled = !busy;
        RestoreBtn.IsEnabled = !busy;
        RestoreOkBtn.IsEnabled = !busy;
    }

    void Chip(string text, bool active, Action onClick)
    {
        var b = new Button { Content = text };
        b.Classes.Add("chip");
        b.Classes.Set("active", active);
        b.Click += (_, _) => onClick();
        DriveChips.Children.Add(b);
    }

    void PickRoot(string root)
    {
        _root = root;
        var st = ThemeService.Settings;
        st.BackupTo = root;
        SettingsStore.Save(st);
        RefreshBackup();
    }

    /// <summary>Quét lại USB, vẽ lại các nút chọn ổ và dòng "lần sao lưu gần nhất".</summary>
    void RefreshBackup()
    {
        _ = ShowFilesSizeAsync();
        var drives = LibraryBackup.UsbDrives();
        if (_root != null && !Directory.Exists(_root)) _root = null;          // USB đã rút
        if (_root == null && drives.Count == 1) _root = drives[0].Root;       // chỉ có một USB thì chọn sẵn
        DriveChips.Children.Clear();
        foreach (var d in drives)
        {
            var dd = d;
            Chip(dd.Display, string.Equals(_root, dd.Root, StringComparison.OrdinalIgnoreCase), () => PickRoot(dd.Root));
        }
        if (_root != null && !drives.Any(d => string.Equals(d.Root, _root, StringComparison.OrdinalIgnoreCase)))
            Chip(_root, true, () => { });                                      // thư mục tự chọn
        Chip(Loc.T("Quét lại"), false, RefreshBackup);
        Chip(Loc.T("Chọn thư mục khác…"), false, () => _ = PickFolderAsync());

        if (_root == null)
            DriveNote.Text = drives.Count == 0
                ? Loc.T("Chưa thấy USB. Cắm USB vào rồi bấm \"Quét lại\". Với ổ cứng ngoài, bấm \"Chọn thư mục khác\".")
                : Loc.T("Chọn ổ USB muốn lưu vào.");
        else
        {
            string free = "";
            var d = drives.FirstOrDefault(x => string.Equals(x.Root, _root, StringComparison.OrdinalIgnoreCase));
            if (d != null) free = Loc.TF(" · còn trống {0} MB", d.FreeBytes / (1024 * 1024));
            DriveNote.Text = Loc.T("Sẽ lưu vào: ") + LibraryBackup.FolderIn(_root) + free;
        }

        var last = ThemeService.Settings.LastBackup;
        if (DateTime.TryParse(last, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.RoundtripKind, out var u))
            LastBackupText.Text = Loc.TF("Lần sao lưu gần nhất: {0:dd/MM/yyyy HH:mm}", u.ToLocalTime());
        else
            LastBackupText.Text = Loc.T("Lần sao lưu gần nhất: chưa sao lưu lần nào");
    }

    async Task ShowFilesSizeAsync()
    {
        try
        {
            var (count, missing, bytes) = await Task.Run(LibraryBackup.LibraryFilesSize);
            FilesNote.Text = Loc.TF("{0} file, khoảng {1} MB", count, Math.Max(1, bytes / (1024 * 1024))) + (missing > 0 ? Loc.TF(" · {0} file không còn trên máy nên không kèm được", missing) : "");
        }
        catch (Exception ex) { Logger.Error("Không tính được dung lượng file bài", ex); }
    }

    async Task PickFolderAsync()
    {
        var top = TopLevel.GetTopLevel(this);
        if (top == null) return;
        var picked = await top.StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions { Title = Loc.T("Chọn nơi lưu gói sao lưu (USB hoặc ổ cứng ngoài)"), AllowMultiple = false });
        string? path = picked.Count > 0 ? picked[0].TryGetLocalPath() : null;
        if (path != null) PickRoot(path);
    }

    async void OnBackup(object? s, RoutedEventArgs e)
    {
        if (_bkBusy) return;
        RestoreBox.IsVisible = false;
        if (_root == null) { SetBk(Loc.T("Chưa chọn nơi lưu. Cắm USB rồi bấm \"Quét lại\", hoặc bấm \"Chọn thư mục khác\".")); return; }
        string root = _root;
        SetBkBusy(true);
        SetBk(Loc.T("Đang sao lưu, đừng rút USB..."));
        try
        {
            bool withFiles = WithFilesBox.IsChecked == true;
            var progress = new Progress<(int Done, int Total)>(p => { if (_bkBusy && p.Done < p.Total) SetBk(Loc.TF("Đang sao lưu {0}/{1}, đừng rút USB...", p.Done, p.Total)); });
            string zip = await Task.Run(() => LibraryBackup.CreateNow(root, withFiles, progress));
            var st = ThemeService.Settings;
            st.LastBackup = DateTime.UtcNow.ToString("o");
            st.BackupTo = root;
            SettingsStore.Save(st);
            long kb = Math.Max(1, new FileInfo(zip).Length / 1024);
            int songs = await Task.Run(() => LibraryDb.Instance.Count());
            SetBk(Loc.TF("Đã sao lưu {0} bài ({1} KB).\nFile: {2}\nBấm \"Safely Remove\" (Rút USB an toàn) trước khi rút USB ra.", songs, kb, zip));
            MainWindow.Current?.Toast(Loc.T("Đã sao lưu thư viện"));
        }
        catch (Exception ex)
        {
            Logger.Error("Sao lưu thư viện lỗi", ex);
            SetBk(Loc.T("Không sao lưu được: ") + LibraryBackup.FriendlyError(ex));
            MainWindow.Current?.Toast(Loc.T("Không sao lưu được"));
        }
        finally
        {
            SetBkBusy(false);
            RefreshBackup();
        }
    }

    async void OnRestore(object? s, RoutedEventArgs e)
    {
        if (_bkBusy) return;
        RestoreBox.IsVisible = false;
        _restoreInfo = null;
        var top = TopLevel.GetTopLevel(this);
        if (top == null) return;
        SetBkBusy(true);
        try
        {
            IStorageFolder? start = null;
            if (_root != null)
            {
                try
                {
                    string dir = Directory.Exists(LibraryBackup.FolderIn(_root)) ? LibraryBackup.FolderIn(_root) : _root;
                    start = await top.StorageProvider.TryGetFolderFromPathAsync(dir);
                }
                catch { /* không mở sẵn được thư mục thì để hộp chọn tự quyết */ }
            }
            var picked = await top.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = Loc.T("Chọn gói sao lưu SMass (.zip)"),
                AllowMultiple = false,
                SuggestedStartLocation = start,
                FileTypeFilter = new[] { new FilePickerFileType(Loc.T("Gói sao lưu SMass")) { Patterns = new[] { "*.zip" } } },
            });
            string? path = picked.Count > 0 ? picked[0].TryGetLocalPath() : null;
            if (path == null) return;
            SetBk(Loc.T("Đang kiểm tra gói sao lưu..."));
            var info = await Task.Run(() => LibraryBackup.InspectFile(path));
            if (!info.Ok)
            {
                SetBk(Loc.T("Không dùng được gói này:\n") + string.Join("\n", info.Problems.Select(p => "• " + p)));
                return;
            }
            _restoreInfo = info;
            SetBk("");
            RestoreSummary.Text = LibraryBackup.Describe(info);
            RestoreWarn.Text = Loc.T("Khôi phục sẽ THAY toàn bộ thư viện, cài đặt và thứ tự lễ hiện có trên máy này bằng nội dung của gói. ") +
                               Loc.T("Dữ liệu hiện tại không bị mất: app giữ lại 3 bản gần nhất trong thư mục before-restore (cạnh file library.db). ") +
                               Loc.T("Sau khi bấm, app tự đóng và mở lại. Đừng khôi phục khi đang chiếu lễ.");
            RestoreBox.IsVisible = true;
        }
        catch (Exception ex)
        {
            Logger.Error("Chọn gói khôi phục lỗi", ex);
            SetBk(Loc.T("Không đọc được gói: ") + LibraryBackup.FriendlyError(ex));
        }
        finally { SetBkBusy(false); }
    }

    void OnRestoreCancel(object? s, RoutedEventArgs e)
    {
        RestoreBox.IsVisible = false;
        _restoreInfo = null;
    }

    async void OnRestoreConfirm(object? s, RoutedEventArgs e)
    {
        var info = _restoreInfo;
        if (info == null || _bkBusy) return;
        SetBkBusy(true);
        try
        {
            if (MainWindow.Current is not { } w || !await PinDialog.AllowAsync(w, Loc.T("khôi phục và thay toàn bộ thư viện"))) return;
            await Task.Run(() => LibraryBackup.StageFile(info.ZipPath));
            RestoreBox.IsVisible = false;
            _restoreInfo = null;
            if (!Relaunch())
                SetBk(Loc.T("Đã chuẩn bị khôi phục. Hãy đóng SMass rồi mở lại: thư viện từ gói sẽ vào chỗ ngay khi mở."));
        }
        catch (Exception ex)
        {
            Logger.Error("Chuẩn bị khôi phục lỗi", ex);
            SetBk(Loc.T("Không khôi phục được: ") + LibraryBackup.FriendlyError(ex));
        }
        finally { SetBkBusy(false); }
    }

    /// <summary>Mở lại chính app rồi đóng bản đang chạy. Bản mới tự áp dụng khôi phục ở đầu Main. Chạy bằng "dotnet run" thì không tự mở lại được (trả false).</summary>
    static bool Relaunch()
    {
        try
        {
            string? exe = Environment.ProcessPath;
            if (exe == null || string.Equals(Path.GetFileNameWithoutExtension(exe), "dotnet", StringComparison.OrdinalIgnoreCase)) return false;
            Process.Start(new ProcessStartInfo(exe) { UseShellExecute = true });
            (Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.Shutdown();
            return true;
        }
        catch (Exception ex)
        {
            Logger.Error("Không tự mở lại app được", ex);
            return false;
        }
    }
}
