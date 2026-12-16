using Avalonia;
using Avalonia.Collections;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Shapes;
using Avalonia.Controls.Templates;
using Avalonia.Automation;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Avalonia.VisualTree;
using TrinhChieu.Controls;
using TrinhChieu.Models;
using TrinhChieu.Services;

namespace TrinhChieu.Views;

public partial class LibraryView : UserControl
{
    string _season = "";   // bộ lọc mùa: rỗng = tất cả (bấm lại nút đang chọn để bỏ lọc)
    string _part = "";     // bộ lọc phần lễ: rỗng = tất cả
    string _autoSeason = "";   // 3.7: mùa tự chọn theo Chúa nhật tới (rỗng nếu thư viện chưa có bài nào thuộc mùa đó)
    ServiceOrder _order = OrderStore.Instance.Current();   // 4.1: thứ tự lễ đang soạn

    public LibraryView()
    {
        InitializeComponent();
        AddHandler(KeyDownEvent, OnLibKeys, RoutingStrategies.Bubble);   // 12.10: phím L mở Lịch phụng vụ
        AddPartBox.ItemTemplate = LocItem;
        AddPartBox.ItemsSource = OrderStore.KnownParts();
        AddPartBox.SelectedIndex = 0;
        Loc.Changed += OnLangChanged;
        RefreshLang();
        OrderName.Text = _order.Name.Length > 0 ? _order.Name : DefaultOrderName();
        _lastAutoName = DefaultOrderName();
        RefreshAutoName();   // lễ cũ còn tên tự đặt của tuần trước thì đổi sang tuần này
        RefreshSaved();
        PickDefaultSeason();
        Rebuild();
        _searchTimer.Tick += async (_, _) => { _searchTimer.Stop(); _shown = PageSize; await RefreshListAsync(); };
        SearchBox.PropertyChanged += (_, e) =>
        {
            if (e.Property == TextBox.TextProperty) { _searchTimer.Stop(); _searchTimer.Start(); }
        };
        AttachedToVisualTree += async (_, _) => await IndexTextsAsync();   // mỗi lần mở màn Thư viện: đọc lời file mới hoặc file vừa sửa
        AddHandler(DragDrop.DragOverEvent, OnDragOver);
        AddHandler(DragDrop.DragLeaveEvent, OnDragLeave);
        AddHandler(DragDrop.DropEvent, OnDrop);
        // kéo "ô mới" vào vị trí trong thứ tự lễ: thả lên ô nào thì chèn ngay trước ô đó, thả ở vạch cuối thì thêm cuối
        NewPartDrag.PointerPressed += async (_, e) =>
        {
            if (!e.GetCurrentPoint(NewPartDrag).Properties.IsLeftButtonPressed) return;
            var data = new DataObject();
            data.Set(PartDrag, AddPartBox.SelectedItem as string ?? "Khác");
            await DragDrop.DoDragDrop(e, data, DragDropEffects.Copy);
        };
    }

    // ---------- 3.2: nhập file / thư mục ----------

    bool _importing;

    /// <summary>Nút "Nhập file / thư mục": chọn chọn file hoặc chọn thư mục (nhập cả thư mục con).</summary>
    void OnImportMenu(object? s, RoutedEventArgs e)
    {
        if (_importing) { MainWindow.Current?.Toast(Loc.T("Đang nhập, đợi xong rồi nhập tiếp")); return; }
        var fly = new MenuFlyout();
        var files = new MenuItem { Header = Loc.T("Chọn file .ppt, .pptx...") };
        files.Click += async (_, _) => await PickFilesAsync();
        var folder = new MenuItem { Header = Loc.T("Chọn thư mục (nhập cả thư mục con)...") };
        folder.Click += async (_, _) => await PickFolderAsync();
        fly.Items.Add(files);
        fly.Items.Add(folder);
        if (s is Control ctl) fly.ShowAt(ctl);
    }

    async Task PickFilesAsync()
    {
        var top = TopOf();
        if (top == null) return;
        var picked = await top.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = Loc.T("Chọn file PowerPoint để nhập vào thư viện"),
            AllowMultiple = true,
            FileTypeFilter = new[] { new FilePickerFileType("PowerPoint") { Patterns = new[] { "*.pptx", "*.ppt", "*.ppsx", "*.pps" } } },
        });
        await ImportAsync(picked.Select(f => f.TryGetLocalPath()).OfType<string>().ToList());
    }

    async Task PickFolderAsync()
    {
        var top = TopOf();
        if (top == null) return;
        var picked = await top.StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
        {
            Title = Loc.T("Chọn thư mục chứa các bài"),
            AllowMultiple = true,
        });
        await ImportAsync(picked.Select(f => f.TryGetLocalPath()).OfType<string>().ToList());
    }

    static bool HasFiles(DragEventArgs e) => e.Data.Contains(DataFormats.Files);

    void OnDragOver(object? s, DragEventArgs e)
    {
        bool ok = HasFiles(e) && !_importing;
        e.DragEffects = ok ? DragDropEffects.Copy : DragDropEffects.None;
        DropHint.IsVisible = ok;
        e.Handled = true;
    }

    void OnDragLeave(object? s, RoutedEventArgs e) => DropHint.IsVisible = false;

    async void OnDrop(object? s, DragEventArgs e)
    {
        DropHint.IsVisible = false;
        e.Handled = true;
        if (_importing || !HasFiles(e)) return;
        var paths = (e.Data.GetFiles() ?? Enumerable.Empty<IStorageItem>()).Select(i => i.TryGetLocalPath()).OfType<string>().ToList();
        await ImportAsync(paths);
    }

    /// <summary>Quét, nhập vào cơ sở dữ liệu (chạy nền cho khỏi đứng hình) rồi hiện bản tóm tắt.</summary>
    async Task ImportAsync(List<string> inputs)
    {
        if (inputs.Count == 0 || _importing) return;
        _importing = true;
        ImportBtn.IsEnabled = false;
        ShowImportReport(Loc.T("Đang quét file..."));
        try
        {
            var scan = await Task.Run(() => ImportScanner.Collect(inputs));
            if (scan.Files.Count == 0)
            {
                ShowImportReport(Loc.T("Không thấy file .ppt hoặc .pptx nào để nhập.") + Extra(scan));
                return;
            }
            var progress = new Progress<int>(n => ImportText.Text = Loc.TF("Đang nhập {0}/{1} file...", n, scan.Files.Count));
            var rep = await Task.Run(() => LibraryDb.Instance.ImportFiles(scan.Files, progress));
            string msg = Loc.TF("Đã nhập {0} bài mới từ {1} file.", rep.Added, rep.Found);
            if (rep.Duplicate > 0) msg += Loc.TF(" Bỏ qua {0} file đã có trong thư viện.", rep.Duplicate);
            if (rep.ContentDuplicates > 0) msg += Loc.TF(" {0} file có nội dung giống hệt một file khác (vẫn nhập; bấm \"File trùng\" để xem và bỏ bớt).", rep.ContentDuplicates);
            if (rep.Failed > 0) msg += Loc.TF(" {0} file bị lỗi (xem nhật ký lỗi).", rep.Failed);
            msg += Extra(scan);
            if (rep.AddedTitles.Length > 0)
                msg += Loc.T("\nBài vừa thêm: ") + string.Join(", ", rep.AddedTitles.Take(8)) + (rep.AddedTitles.Length > 8 ? Loc.TF(" và {0} bài nữa", rep.AddedTitles.Length - 8) : "");
            var installed = InstalledFonts();
            if (installed.Count > 0 && rep.AddedPaths.Length > 0)
            {
                var miss = await Task.Run(() => rep.AddedPaths.Select(pp => FontChecker.Check(pp, installed)).Where(r => r.Checked)
                    .SelectMany(r => r.Missing).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(f => f, StringComparer.OrdinalIgnoreCase).ToList());
                if (miss.Count > 0)
                    msg += Loc.TF("\nFont chưa cài trên máy: {0}{1}. Bấm \"Kiểm tra font\" để xem file nào dùng.", string.Join(", ", miss.Take(8)), miss.Count > 8 ? Loc.TF(" và {0} font nữa", miss.Count - 8) : "") + AppFonts.HintFor(miss);
            }
            int hard = await Task.Run(() => rep.AddedPaths.Count(pp => SlideTextCheck.Check(pp).Issues.Count > 0));
            if (hard > 0) msg += Loc.TF("\n{0} file có slide chữ nhỏ hoặc có thể tràn khung. Bấm \"Kiểm tra chữ\" để xem.", hard);
            msg += Loc.TF("\nThư viện hiện có {0} bài. Lời bài hát đang được đọc nền để tìm theo lời; danh sách bài thật hiện ở bước 3.6.", LibraryDb.Instance.Count());
            ShowImportReport(msg);
            _shown = PageSize;
            await RefreshListAsync();
            _ = IndexTextsAsync();
            if (rep.Added > 0) await OpenTagReviewAsync(true);   // 3.3: gợi ý mùa, phần lễ cho các bài vừa nhập để người dùng xác nhận
        }
        catch (Exception ex)
        {
            Logger.Error("Nhập file/thư mục lỗi", ex);
            ShowImportReport(Loc.T("Không nhập được: ") + ex.Message);
        }
        finally { _importing = false; ImportBtn.IsEnabled = true; }
    }

    static string Extra(ImportScanner.Result scan)
    {
        string t = "";
        if (scan.SkippedOther > 0) t += Loc.TF(" Bỏ qua {0} file không phải .ppt/.pptx.", scan.SkippedOther);
        if (scan.Missing > 0) t += Loc.TF(" {0} đường dẫn không còn tồn tại hoặc không đọc được.", scan.Missing);
        return t;
    }

    void ShowImportReport(string text)
    {
        ImportText.Text = text;
        ImportBox.IsVisible = true;
    }

    void OnImportClose(object? s, RoutedEventArgs e) => ImportBox.IsVisible = false;

    // ---------- 3.4: file trùng, font thiếu ----------

    HashSet<string>? _installedFonts;

    /// <summary>Tên các font đã cài trên máy (không phân biệt hoa thường). Rỗng nếu không đọc được: khi đó bỏ qua việc kiểm tra font.</summary>
    HashSet<string> InstalledFonts()
    {
        if (_installedFonts != null) return _installedFonts;
        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        try { foreach (var f in FontManager.Current.SystemFonts) set.Add(f.Name); }
        catch (Exception ex) { Logger.Error("Không đọc được danh sách font của máy", ex); }
        return _installedFonts = set;
    }

    void ShowInfo(string title, string intro)
    {
        InfoTitle.Text = title;
        InfoIntro.Text = intro;
        InfoBody.Children.Clear();
        InfoBox.IsVisible = true;
    }

    void OnInfoClose(object? s, RoutedEventArgs e) => InfoBox.IsVisible = false;

    static string Mb(long bytes) => bytes >= 1024 * 1024 ? $"{bytes / 1048576.0:0.0} MB" : $"{Math.Max(1, bytes / 1024)} KB";

    async void OnDupOpen(object? s, RoutedEventArgs e)
    {
        ShowInfo(Loc.T("File trùng nội dung"), Loc.T("Đang so nội dung các file, vài giây..."));
        List<IReadOnlyList<DupFile>> groups;
        try
        {
            groups = await Task.Run(() =>
            {
                var db = LibraryDb.Instance;
                db.FillMissingHashes();
                return db.FindDuplicateGroups().ToList();
            });
        }
        catch (Exception ex)
        {
            Logger.Error("Tìm file trùng lỗi", ex);
            InfoIntro.Text = Loc.T("Không kiểm tra được: ") + ex.Message;
            return;
        }
        if (groups.Count == 0) { InfoIntro.Text = Loc.T("Không có file nào trùng nội dung."); return; }
        InfoIntro.Text = Loc.TF("{0} nhóm file có nội dung giống hệt nhau (dù khác tên hoặc khác thư mục). \"Bỏ khỏi thư viện\" chỉ bỏ khỏi danh sách của app, không xoá file trên máy.", groups.Count);
        foreach (var g in groups.Take(200))
        {
            var cap = new TextBlock { Text = Loc.TF("NỘI DUNG GIỐNG NHAU · {0} FILE · {1}", g.Count, Mb(g[0].Size)) };
            cap.Classes.Add("caps");
            var stack = new StackPanel { Spacing = 6 };
            stack.Children.Add(cap);
            foreach (var f in g)
            {
                var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
                var text = new StackPanel();
                text.Children.Add(new TextBlock { Text = f.Title, FontWeight = FontWeight.SemiBold });
                var path = new TextBlock { Text = f.Path, TextWrapping = TextWrapping.Wrap };
                path.Classes.Add("muted");
                text.Children.Add(path);
                var rm = new Button { Content = Loc.T("Bỏ khỏi thư viện") };
                rm.Classes.Add("chip");
                Grid.SetColumn(rm, 1);
                long fid = f.FileId;
                rm.Click += async (_, _) =>
                {
                    rm.IsEnabled = false;
                    try
                    {
                        if (MainWindow.Current is not { } w || !await PinDialog.AllowAsync(w, Loc.T("bỏ file khỏi thư viện"))) { rm.IsEnabled = true; return; }
                        bool gone = await Task.Run(() => LibraryDb.Instance.RemoveFromLibrary(fid));
                        MainWindow.Current?.Toast(Loc.T(gone ? "Đã bỏ bài này khỏi thư viện (file trên máy vẫn còn)" : "Đã bỏ file này khỏi bài"));
                        OnDupOpen(null, new RoutedEventArgs());   // làm mới danh sách
                        _ = RefreshListAsync();
                    }
                    catch (Exception ex) { Logger.Error("Bỏ file khỏi thư viện lỗi", ex); MainWindow.Current?.Toast(Loc.T("Không bỏ được: ") + ex.Message); rm.IsEnabled = true; }
                };
                row.Children.Add(text);
                row.Children.Add(rm);
                stack.Children.Add(row);
            }
            var box = new Border { Child = stack };
            box.Classes.Add("panel");
            InfoBody.Children.Add(box);
        }
    }

    sealed record FontScan(SortedDictionary<string, List<string>> ByFont, int Checked, int Unchecked, int Gone);

    async void OnFontOpen(object? s, RoutedEventArgs e)
    {
        var installed = InstalledFonts();
        if (installed.Count == 0) { MainWindow.Current?.Toast(Loc.T("Không đọc được danh sách font của máy nên chưa kiểm tra được")); return; }
        ShowInfo(Loc.T("Kiểm tra font"), Loc.T("Đang đọc font trong các file của thư viện..."));
        FontScan scan;
        try
        {
            scan = await Task.Run(() =>
            {
                var byFont = new SortedDictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
                int ok = 0, no = 0, gone = 0;
                foreach (var (title, path) in LibraryDb.Instance.AllFiles())
                {
                    if (!File.Exists(path)) { gone++; continue; }
                    var r = FontChecker.Check(path, installed);
                    if (!r.Checked) { no++; continue; }
                    ok++;
                    foreach (var f in r.Missing)
                    {
                        if (!byFont.TryGetValue(f, out var l)) byFont[f] = l = new();
                        l.Add(title);
                    }
                }
                return new FontScan(byFont, ok, no, gone);
            });
        }
        catch (Exception ex)
        {
            Logger.Error("Kiểm tra font cả thư viện lỗi", ex);
            InfoIntro.Text = Loc.T("Không kiểm tra được: ") + ex.Message;
            return;
        }
        string head = Loc.TF("Đã kiểm tra {0} file .pptx.", scan.Checked);
        if (scan.Unchecked > 0) head += Loc.TF(" {0} file .ppt cũ hoặc file lỗi chưa kiểm tra được.", scan.Unchecked);
        if (scan.Gone > 0) head += Loc.TF(" {0} file không còn trên máy.", scan.Gone);
        if (scan.ByFont.Count == 0) { InfoIntro.Text = head + Loc.T(" Không thiếu font nào."); return; }
        InfoIntro.Text = head + Loc.TF(" {0} font chưa cài trên máy này: nếu thiếu, chữ trong slide sẽ bị đổi font hoặc vỡ dấu. Cài font rồi bấm \"Kiểm tra font\" lại.", scan.ByFont.Count);
        foreach (var kv in scan.ByFont.OrderByDescending(k => k.Value.Count))
        {
            var name = new TextBlock { Text = Loc.TF("{0}  ·  {1} file", kv.Key, kv.Value.Count), FontWeight = FontWeight.SemiBold };
            var names = new TextBlock { Text = string.Join(", ", kv.Value.Take(6)) + (kv.Value.Count > 6 ? Loc.TF(" và {0} file nữa", kv.Value.Count - 6) : ""), TextWrapping = TextWrapping.Wrap };
            names.Classes.Add("muted");
            var stack = new StackPanel { Spacing = 2 };
            stack.Children.Add(name);
            stack.Children.Add(names);
            var box = new Border { Child = stack };
            box.Classes.Add("panel");
            InfoBody.Children.Add(box);
        }
    }

    // ---------- 3.10: chữ quá nhỏ hoặc tràn khung ----------

    async void OnTextCheckOpen(object? s, RoutedEventArgs e)
    {
        ShowInfo(Loc.T("Kiểm tra chữ"), Loc.T("Đang đo chữ trong các slide của thư viện..."));
        int ok = 0, skipped = 0;
        var bad = new List<(string Title, IReadOnlyList<SlideTextCheck.Issue> Issues)>();
        try
        {
            await Task.Run(() =>
            {
                foreach (var (title, path) in LibraryDb.Instance.AllFiles())
                {
                    var r = File.Exists(path) ? SlideTextCheck.Check(path) : null;
                    if (r is not { Checked: true }) { skipped++; continue; }
                    ok++;
                    if (r.Issues.Count > 0) bad.Add((title, r.Issues));
                }
            });
        }
        catch (Exception ex)
        {
            Logger.Error("Kiểm tra chữ cả thư viện lỗi", ex);
            InfoIntro.Text = Loc.T("Không kiểm tra được: ") + ex.Message;
            return;
        }
        InfoIntro.Text = Loc.TF("Đã kiểm tra {0} file .pptx", ok) + (skipped > 0 ? Loc.TF(", {0} file chưa kiểm tra được (.ppt cũ, mất hoặc lỗi)", skipped) : "") + ". " +
            (bad.Count == 0 ? Loc.T("Không thấy slide chữ quá nhỏ hay tràn khung.")
                : Loc.TF("{0} file nên xem lại (dưới {1} pt là khó đọc từ xa). Đây là ước lượng, hãy mở xem trước khi sửa.", bad.Count, SlideTextCheck.MinPt.ToString("0")));
        foreach (var (title, issues) in bad.Take(200))
        {
            var name = new TextBlock { Text = Loc.TF("{0}  ·  {1} slide", title, issues.Count), FontWeight = FontWeight.SemiBold };
            var text = new TextBlock { Text = string.Join("; ", issues.Take(10).Select(i => i.Text)) + (issues.Count > 10 ? "; …" : ""), TextWrapping = TextWrapping.Wrap };
            text.Classes.Add("muted");
            var stack = new StackPanel { Spacing = 2 };
            stack.Children.Add(name);
            stack.Children.Add(text);
            var box = new Border { Child = stack };
            box.Classes.Add("panel");
            InfoBody.Children.Add(box);
        }
    }

    // ---------- 3.3: gợi ý mùa, phần lễ ----------

    sealed class TagGroup
    {
        public readonly List<SongRow> Songs = new();
        public readonly HashSet<string> Seasons = new();
        public readonly HashSet<string> Parts = new();
        public bool Apply;
        public bool HasSuggestion;
    }

    readonly List<TagGroup> _tagGroups = new();

    async void OnTagOpen(object? s, RoutedEventArgs e) => await OpenTagReviewAsync(false);

    /// <summary>Gom các bài chưa có mùa lẫn phần lễ theo kết quả gợi ý giống nhau, cho người dùng bỏ chọn hoặc sửa từng nhóm rồi mới lưu.</summary>
    async Task OpenTagReviewAsync(bool afterImport)
    {
        List<TagGroup> groups;
        try
        {
            groups = await Task.Run(() =>
            {
                var songs = LibraryDb.Instance.List().Where(x => x.Seasons.Length == 0 && x.Parts.Length == 0 && x.Files.Length > 0).ToList();
                var map = new Dictionary<string, TagGroup>();
                foreach (var song in songs)
                {
                    var sg = Suggester.Suggest(song.Files[0].Path);
                    string key = sg.IsEmpty ? "" : sg.Key;
                    if (!map.TryGetValue(key, out var g))
                    {
                        map[key] = g = new TagGroup { HasSuggestion = !sg.IsEmpty, Apply = !sg.IsEmpty };
                        foreach (var x in sg.Seasons) g.Seasons.Add(x);
                        foreach (var x in sg.Parts) g.Parts.Add(x);
                    }
                    g.Songs.Add(song);
                }
                return map.Values.OrderByDescending(g => g.HasSuggestion).ThenByDescending(g => g.Songs.Count).ToList();
            });
        }
        catch (Exception ex)
        {
            Logger.Error("Không lập được gợi ý mùa và phần lễ", ex);
            MainWindow.Current?.Toast(Loc.T("Không đọc được thư viện để gợi ý: ") + ex.Message);
            return;
        }
        if (groups.Count == 0)
        {
            if (!afterImport) MainWindow.Current?.Toast(Loc.T("Mọi bài đã có mùa hoặc phần lễ"));
            return;
        }
        _tagGroups.Clear();
        _tagGroups.AddRange(groups);
        int total = groups.Sum(g => g.Songs.Count);
        int known = groups.Where(g => g.HasSuggestion).Sum(g => g.Songs.Count);
        TagIntro.Text = Loc.TF("{0} bài chưa có mùa và phần lễ; đoán được {1} bài từ tên file và tên thư mục. Đây chỉ là gợi ý: bỏ chọn nhóm sai hoặc đổi mùa, phần lễ của nhóm, rồi bấm Lưu. Nhóm để \"Bỏ qua\" vẫn chưa phân loại, mở lại bằng nút \"Gợi ý mùa / phần lễ\".", total, known);
        BuildTagUi();
        TagBox.IsVisible = true;
    }

    void BuildTagUi()
    {
        TagGroups.Children.Clear();
        foreach (var g in _tagGroups)
        {
            var apply = new ToggleButton { IsChecked = g.Apply };
            apply.Classes.Add("chip");
            void SetApplyText() => apply.Content = Loc.T(apply.IsChecked == true ? "✓ Áp dụng" : "Bỏ qua");
            SetApplyText();
            apply.Click += (_, _) =>
            {
                if (apply.IsChecked == true && g.Seasons.Count == 0 && g.Parts.Count == 0)
                {
                    apply.IsChecked = false;
                    MainWindow.Current?.Toast(Loc.T("Chọn mùa hoặc phần lễ cho nhóm này trước"));
                }
                g.Apply = apply.IsChecked == true;
                SetApplyText();
            };

            string label = g.HasSuggestion
                ? Loc.T("Gợi ý: ") + string.Join(" · ", g.Seasons.Concat(g.Parts).Select(Loc.T)) + Loc.TF("  ({0} bài)", g.Songs.Count)
                : Loc.TF("Chưa nhận ra mùa hay phần lễ  ({0} bài)", g.Songs.Count);
            var head = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*") };
            var title = new TextBlock { Text = label, FontWeight = Avalonia.Media.FontWeight.SemiBold, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center, Margin = new Thickness(10, 0, 0, 0), TextWrapping = Avalonia.Media.TextWrapping.Wrap };
            Grid.SetColumn(title, 1);
            head.Children.Add(apply);
            head.Children.Add(title);

            string names = string.Join(", ", g.Songs.Take(6).Select(x => x.Title)) + (g.Songs.Count > 6 ? Loc.TF(" và {0} bài nữa", g.Songs.Count - 6) : "");
            var namesText = new TextBlock { Text = names, TextWrapping = Avalonia.Media.TextWrapping.Wrap };
            namesText.Classes.Add("muted");

            var stack = new StackPanel { Spacing = 6 };
            stack.Children.Add(head);
            stack.Children.Add(namesText);
            stack.Children.Add(TagChips(Loc.T("MÙA"), SampleData.Seasons, g.Seasons, g, apply, SetApplyText));
            stack.Children.Add(TagChips(Loc.T("PHẦN LỄ"), SampleData.Parts, g.Parts, g, apply, SetApplyText));
            var box = new Border { Child = stack };
            box.Classes.Add("panel");
            TagGroups.Children.Add(box);
        }
    }

    Control TagChips(string caption, string[] items, HashSet<string> chosen, TagGroup g, ToggleButton apply, Action refreshApply)
    {
        var cap = new TextBlock { Text = caption };
        cap.Classes.Add("caps");
        var wrap = new WrapPanel();
        foreach (var it in items)
        {
            var t = new ToggleButton { Content = Loc.T(it), IsChecked = chosen.Contains(it) };
            t.Classes.Add("chip");
            t.Click += (_, _) =>
            {
                if (t.IsChecked == true) chosen.Add(it); else chosen.Remove(it);
                bool any = g.Seasons.Count > 0 || g.Parts.Count > 0;
                g.Apply = any;               // chọn xong tự bật Áp dụng; bỏ hết chọn thì tự về Bỏ qua
                apply.IsChecked = any;
                refreshApply();
            };
            wrap.Children.Add(t);
        }
        var sp = new StackPanel { Spacing = 2 };
        sp.Children.Add(cap);
        sp.Children.Add(wrap);
        return sp;
    }

    void OnTagClose(object? s, RoutedEventArgs e) => TagBox.IsVisible = false;

    async void OnTagSave(object? s, RoutedEventArgs e)
    {
        var items = _tagGroups
            .Where(g => g.Apply && (g.Seasons.Count > 0 || g.Parts.Count > 0))
            .SelectMany(g => g.Songs.Select(song => (song.Id, g.Seasons.ToArray(), g.Parts.ToArray())))
            .ToList();
        if (items.Count == 0) { MainWindow.Current?.Toast(Loc.T("Chưa có nhóm nào được chọn để lưu")); return; }
        TagSaveBtn.IsEnabled = false;
        try
        {
            int n = await Task.Run(() => LibraryDb.Instance.ApplyTags(items));
            TagBox.IsVisible = false;
            MainWindow.Current?.Toast(Loc.TF("Đã gán mùa và phần lễ cho {0} bài", n));
            await RefreshListAsync();
        }
        catch (Exception ex)
        {
            Logger.Error("Lưu mùa và phần lễ lỗi", ex);
            MainWindow.Current?.Toast(Loc.T("Không lưu được: ") + ex.Message);
        }
        finally { TagSaveBtn.IsEnabled = true; }
    }

    private void InitializeComponent() => AvaloniaXamlLoader.Load(this);

    /// <summary>3.7: mở màn Thư viện thì tự chọn mùa của Chúa nhật tới. Thư viện chưa có bài nào gắn mùa đó thì không lọc (tránh màn trống). Bấm lại nút mùa đang chọn để bỏ lọc.</summary>
    void PickDefaultSeason()
    {
        try
        {
            string want = LiturgyCalendar.NextSundaySeason(DateOnly.FromDateTime(DateTime.Today));
            if (want.Length > 0 && LibraryDb.Instance.List().Any(x => x.Seasons.Contains(want)))
            {
                _season = want;
                _autoSeason = want;
            }
        }
        catch (Exception ex) { Logger.Error("Chọn mùa theo Chúa nhật tới lỗi", ex); }
    }

    /// <summary>Hiện tên mùa, phần lễ (lưu tiếng Việt) theo ngôn ngữ đang chọn trong ô chọn.</summary>
    static readonly FuncDataTemplate<string> LocItem = new((v, _) => new TextBlock { Text = Loc.T(v ?? "") });

    /// <summary>14.3: nút VI/EN cạnh Menu; chữ do code gán được vẽ lại khi đổi ngôn ngữ.</summary>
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
        MassDay.Watermark = Loc.T("Chọn ngày lễ");
        SavedOrders.PlaceholderText = Loc.IsEn ? "Saved Masses" : "Lễ đã lưu";
    }

    void OnLangChanged()
    {
        try
        {
            RefreshLang();
            int pi = AddPartBox.SelectedIndex;
            AddPartBox.ItemsSource = null;
            AddPartBox.ItemsSource = OrderStore.KnownParts();
            AddPartBox.SelectedIndex = Math.Max(0, pi);
            Rebuild();
            RenderCards();
            _ = RefreshListAsync();
            if (TagBox.IsVisible) BuildTagUi();
        }
        catch (Exception ex) { Logger.Error("Dịch màn Thư viện lỗi", ex); }
    }

    void Rebuild()
    {
        BuildChips(SeasonChips, SampleData.Seasons, () => _season, v => _season = v);
        BuildChips(PartChips, SampleData.Parts, () => _part, v => _part = v);
        BuildSlots();
    }

    /// <summary>Nút lọc: bấm để chọn, bấm lại nút đang chọn để bỏ lọc. Mùa và phần lễ lọc cùng lúc (bài phải có cả hai).
    /// Nút chỉ dựng một lần rồi đổi màu tại chỗ: dựng lại ngay lúc đang bấm làm nút biến mất, bấm không trúng và màn giật.</summary>
    void BuildChips(WrapPanel panel, string[] items, Func<string> get, Action<string> set)
    {
        if (panel.Children.Count != items.Length)
        {
            panel.Children.Clear();
            foreach (var it in items)
            {
                var b = new Button { Content = Loc.T(it), Tag = it, MinWidth = 150, HorizontalContentAlignment = Avalonia.Layout.HorizontalAlignment.Left };
                b.Classes.Add("chip"); b.Classes.Add("pill");
                b.Click += (_, _) =>
                {
                    set(get() == it ? "" : it);
                    RefreshChips();
                    _shown = PageSize;
                    _ = RefreshListAsync();
                };
                panel.Children.Add(b);
            }
        }
        foreach (var b in panel.Children.OfType<Button>()) { bool on = (b.Tag as string) == get(); b.Content = (on ? "✓  " : "") + Loc.T((string)b.Tag!); b.Classes.Set("active", on); }
        var (drop, title) = panel == SeasonChips ? (SeasonBtn, Loc.T("Theo Mùa")) : (PartBtn, Loc.T("Phần lễ"));
        drop.Content = (get().Length > 0 ? title + ": " + Loc.T(get()) : title) + " ▾";
        drop.Classes.Set("active", get().Length > 0);
    }

    void RefreshChips()
    {
        BuildChips(SeasonChips, SampleData.Seasons, () => _season, v => _season = v);
        BuildChips(PartChips, SampleData.Parts, () => _part, v => _part = v);
    }

    Border MakeCard(SongCard c, SongRow song, string previewText, double previewSize = 64)
    {
        var preview = new Button();
        preview.Classes.Add("chip"); preview.Classes.Add("pill");
        preview.Content = Loc.T("Xem trước");
        preview.Click += async (_, _) =>
        {
            try { if (TopOf() is Window top && await SongPreviewDialog.ShowAsync(top, song)) ChooseSlotFor(song, preview); }
            catch (Exception ex) { Logger.Error("Xem trước bài lỗi", ex); MainWindow.Current?.Toast(Loc.T("Không xem trước được: ") + ex.Message); }
        };
        ToolTip.SetTip(preview, Loc.T("Xem lời của bài (đọc từ file)"));
        var add = new Button();
        add.Classes.Add("chip"); add.Classes.Add("pill"); add.Classes.Add("active");
        add.Content = Loc.T("+ Vào lễ");
        add.Click += (_, _) => ChooseSlotFor(song, add);
        var buttons = new WrapPanel();
        buttons.Children.Add(preview);
        buttons.Children.Add(add);

        // 12.3d: Xuất và Xoá chỉ hiện khi rê chuột (hoặc chạm) lên thẻ
        var export = new Button { Content = Loc.T("Xuất") };
        export.Classes.Add("chip"); export.Classes.Add("pill");
        ToolTip.SetTip(export, Loc.T("Chép file của bài này ra một thư mục (ví dụ USB)"));
        export.Click += (_, _) => ExportSong(song);
        var remove = new Button { Content = Loc.T("Xoá") };
        remove.Classes.Add("chip"); remove.Classes.Add("pill"); remove.Classes.Add("warn");
        ToolTip.SetTip(remove, Loc.T("Xoá bài khỏi thư viện (file .pptx trên máy không bị xoá)"));
        remove.Click += (_, _) => RemoveSongFromLibrary(song);
        var hover = new WrapPanel { Opacity = 0, IsHitTestVisible = false };   // giữ chỗ, chỉ mờ/hiện: đổi IsVisible làm thẻ co giãn theo chuột nên giật
        hover.Children.Add(export);
        hover.Children.Add(remove);

        var title = new TextBlock { Text = c.Title.ToUpperInvariant(), Margin = new Thickness(0, 4, 0, 0), TextTrimming = TextTrimming.CharacterEllipsis };
        title.Classes.Add("caps");
        var info = new TextBlock { Text = Loc.TF("{0} · {1}\nHát gần nhất: {2}", c.FirstLine, c.Part, c.LastSung), TextWrapping = TextWrapping.Wrap };
        info.Classes.Add("muted");

        var stack = new StackPanel { Spacing = 6 };
        var pic = new SlidePreview { Text = previewText, TextSize = previewSize };
        if (song.Files.Length > 0) _ = LoadThumbAsync(pic, song.Files[0].Path);
        stack.Children.Add(pic);
        stack.Children.Add(title);
        stack.Children.Add(info);
        void Retag(SongRow now)
        {
            song = now;
            for (int i = 0; i < _filtered.Count; i++) if (_filtered[i].Song.Id == now.Id) _filtered[i] = _filtered[i] with { Song = now };
            string p = now.Parts.Length > 0 ? string.Join(", ", now.Parts.Select(Loc.T)) : Loc.T("chưa có phần lễ");
            if (now.Seasons.Length > 0) p += " · " + string.Join(", ", now.Seasons.Select(Loc.T));
            info.Text = Loc.TF("{0} · {1}\nHát gần nhất: {2}", c.FirstLine, p, c.LastSung);
        }
        stack.Children.Add(TagCombo(Loc.T("Chọn mùa"), SampleData.Seasons, song.Seasons, async v =>
        {
            long id = song.Id;
            await System.Threading.Tasks.Task.Run(() => LibraryDb.Instance.SetSeasons(id, new[] { v }));
            Retag(song with { Seasons = new[] { v } });
        }));
        stack.Children.Add(TagCombo(Loc.T("Chọn phần lễ"), SampleData.Parts, song.Parts, async v =>
        {
            long id = song.Id;
            await System.Threading.Tasks.Task.Run(() => LibraryDb.Instance.SetParts(id, new[] { v }));
            Retag(song with { Parts = new[] { v } });
        }));
        stack.Children.Add(buttons);
        stack.Children.Add(hover);

        var card = new Border { Margin = new Thickness(0, 0, 10, 10), Child = stack };
        card.Classes.Add("panel"); card.Classes.Add("songcard");
        // chế độ "Chọn để xoá": ô tích ở đầu thẻ; bấm vào phần trống của thẻ cũng đổi chọn
        CheckBox? pick = null;
        void TogglePick()
        {
            if (!_picked.Remove(song.Id)) _picked.Add(song.Id);
            if (pick != null) pick.IsChecked = _picked.Contains(song.Id);
            card.Classes.Set("picked", _picked.Contains(song.Id));
            UpdateSelUi();
        }
        if (_selectMode)
        {
            pick = new CheckBox { Content = Loc.T("Chọn bài này để xoá"), IsChecked = _picked.Contains(song.Id), FontWeight = FontWeight.SemiBold };
            pick.Click += (_, _) =>
            {
                if (pick.IsChecked == true) _picked.Add(song.Id); else _picked.Remove(song.Id);
                card.Classes.Set("picked", _picked.Contains(song.Id));
                UpdateSelUi();
            };
            stack.Children.Insert(0, pick);
            card.Classes.Set("picked", _picked.Contains(song.Id));
        }
        card.PointerEntered += (_, _) => { hover.Opacity = 1; hover.IsHitTestVisible = true; };
        card.PointerExited += (_, _) => { hover.Opacity = 0; hover.IsHitTestVisible = false; };
        // 4.2: giữ chuột trên thẻ rồi kéo sang một ô soạn lễ (nút bấm trên thẻ không bị ảnh hưởng)
        ToolTip.SetTip(card, Loc.T("Kéo thả bài vào ô bên phải"));
        card.PointerPressed += async (_, e) =>
        {
            if (!e.GetCurrentPoint(card).Properties.IsLeftButtonPressed) return;
            // bấm vào ô chọn mùa/phần lễ hay nút thì không bắt đầu kéo (kéo chiếm chuột làm ô chọn không mở được)
            if (InsideControl(e.Source, card)) return;
            if (_selectMode) { TogglePick(); return; }
            var data = new DataObject();
            data.Set(SongDrag, song);
            await DragDrop.DoDragDrop(e, data, DragDropEffects.Copy);
        };
        return card;
    }

    /// <summary>Nguồn bấm nằm trong ô chọn, nút hay ô gõ của thẻ (không phải phần trống của thẻ).</summary>
    static bool InsideControl(object? source, Visual stop)
    {
        for (var v = source as Visual; v != null && v != stop; v = v.GetVisualParent())
            if (v is ComboBox or Button or TextBox or ComboBoxItem or Avalonia.Controls.Primitives.ToggleButton) return true;
        return false;
    }

    static async System.Threading.Tasks.Task LoadThumbAsync(SlidePreview pic, string path)
    {
        var img = await System.Threading.Tasks.Task.Run(() => Thumbs.FirstAsync(path));
        if (img != null) pic.ImagePath = img;
    }

    /// <summary>Ô chọn mùa/phần lễ trên thẻ. Chọn xong chỉ lưu và cập nhật chính thẻ đó: vẽ lại cả danh sách lúc ô chọn đang mở
    /// làm thẻ bị thay mới, ô chọn đóng mất, không chọn được và màn giật.</summary>
    ComboBox TagCombo(string hint, string[] all, string[] current, Func<string, Task> save)
    {
        var box = new ComboBox { PlaceholderText = hint, ItemsSource = all, ItemTemplate = LocItem, HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Stretch };
        box.SelectedItem = current.Length > 0 ? current[0] : null;
        box.SelectionChanged += async (_, _) =>
        {
            if (box.SelectedItem is not string v) return;
            try { await save(v); }
            catch (Exception ex) { Logger.Error("Gán mùa/phần lễ lỗi", ex); MainWindow.Current?.Toast(Loc.T("Không lưu được: ") + ex.Message); }
        };
        return box;
    }

    /// <summary>12.3d: xuất file của một bài ra thư mục người dùng chọn.</summary>
    async void ExportSong(SongRow song)
    {
        try
        {
            var path = FileOf(song);
            if (path.Length == 0 || !File.Exists(path)) { MainWindow.Current?.Toast(Loc.TF("Bài \"{0}\" không còn file trên máy", song.Title)); return; }
            if (TopOf() is not Window top) return;
            var picked = await top.StorageProvider.OpenFolderPickerAsync(new Avalonia.Platform.Storage.FolderPickerOpenOptions { Title = Loc.T("Chọn thư mục để xuất bài") });
            if (picked.Count == 0) return;
            var r = SongExport.Run(new[] { (song.Title, "", path) }, picked[0].Path.LocalPath);
            MainWindow.Current?.Toast(r.Copied > 0 ? Loc.TF("Đã xuất \"{0}\"", song.Title) : Loc.T(r.Failed > 0 ? "Chép file lỗi, xem nhật ký" : "Không xuất được"));
        }
        catch (Exception ex) { Logger.Error("Xuất bài lỗi", ex); MainWindow.Current?.Toast(Loc.T("Không xuất được: ") + ex.Message); }
    }

    /// <summary>12.3d: xoá bài khỏi thư viện (hỏi mã PIN nếu đã đặt). Không xoá file .pptx trên máy.</summary>
    async void RemoveSongFromLibrary(SongRow song)
    {
        try
        {
            if (TopOf() is not Window top) return;
            if (!await PinDialog.AllowAsync(top, Loc.TF("xoá bài \"{0}\" khỏi thư viện", song.Title))) return;
            LibraryDb.Instance.DeleteSong(song.Id);
            MainWindow.Current?.Toast(Loc.TF("Đã xoá \"{0}\" khỏi thư viện. File .pptx trên máy không bị xoá", song.Title));
            await RefreshListAsync();
        }
        catch (Exception ex) { Logger.Error("Xoá bài lỗi", ex); MainWindow.Current?.Toast(Loc.T("Không xoá được: ") + ex.Message); }
    }

    // ---------- 3.5 + 3.6: danh sách bài thật, tìm theo tên và lời, lọc mùa và phần lễ ----------

    const int PageSize = 60;
    readonly DispatcherTimer _searchTimer = new() { Interval = TimeSpan.FromMilliseconds(250) };
    int _searchGen;
    int _shown = PageSize;
    bool _indexing;
    string _indexNote = "";
    List<ListItem> _filtered = new();

    /// <param name="Snippet">Một dòng lời hiện trên thẻ (dòng khớp nếu đang tìm, không thì dòng đầu).</param>
    /// <param name="Preview">Chữ hiện trong khung xem trước nhỏ của thẻ (chờ ảnh slide thật ở bước sau).</param>
    sealed record ListItem(SongRow Song, string Snippet, string Preview);

    sealed record ListResult(List<ListItem> Items, int LibraryCount, int Hidden);

    void ShowSearchStatus(string text)
    {
        SearchStatus.Text = text;
        SearchStatus.IsVisible = text.Length > 0;
    }

    /// <summary>Nạp danh sách (hoặc kết quả tìm) rồi lọc theo mùa, phần lễ. Việc nặng chạy nền; gõ hoặc bấm tiếp trong lúc đang nạp thì bỏ kết quả cũ.</summary>
    async Task RefreshListAsync()
    {
        int gen = ++_searchGen;
        string q = SearchBox.Text ?? "";
        string season = _season, part = _part;
        try
        {
            var res = await Task.Run(() => LoadList(q, season, part));
            if (gen != _searchGen) return;
            _filtered = res.Items;
            RenderCards();

            bool hasQuery = TextUtil.Plain(q).Length > 0;
            var filters = new List<string>();
            if (season.Length > 0) filters.Add(Loc.T(season));
            if (part.Length > 0) filters.Add(Loc.T(part));
            string head = hasQuery ? Loc.TF("{0} bài khớp \"{1}\" (tên bài xếp trước, rồi tới lời bài)", _filtered.Count, q.Trim()) : Loc.TF("{0} bài", _filtered.Count);
            if (filters.Count > 0) head += Loc.T(" · lọc: ") + string.Join(", ", filters);
            head += ".";
            if (_autoSeason.Length > 0 && season == _autoSeason)
                head += Loc.TF(" Mùa được chọn sẵn theo Chúa nhật tới ({0}); bấm lại nút mùa để bỏ lọc.", LiturgyCalendar.Describe(LiturgyCalendar.NextSunday(DateOnly.FromDateTime(DateTime.Today))).Display);
            if (res.Hidden > 0) head += Loc.TF(" {0} bài chưa có mùa hoặc phần lễ nên không hiện khi lọc (bấm \"Gợi ý mùa / phần lễ\" để phân loại).", res.Hidden);
            if (_indexNote.Length > 0) head += " " + _indexNote;

            if (res.LibraryCount == 0)
                EmptyHint.Text = Loc.T("Thư viện đang trống. Bấm \"Nhập file / thư mục\" hoặc kéo thả file .pptx, thư mục chứa bài hát vào cửa sổ này.");
            else if (_filtered.Count == 0)
                EmptyHint.Text = hasQuery || filters.Count > 0 ? Loc.T("Không có bài nào khớp. Thử gõ ít chữ hơn hoặc bấm lại nút đang chọn để bỏ lọc.") : "";
            else EmptyHint.Text = "";
            EmptyHint.IsVisible = EmptyHint.Text.Length > 0;
            ShowSearchStatus(res.LibraryCount == 0 ? _indexNote : head);
        }
        catch (Exception ex)
        {
            Logger.Error("Nạp danh sách bài lỗi", ex);
            if (gen == _searchGen) ShowSearchStatus(Loc.T("Không nạp được danh sách bài: ") + ex.Message);
        }
    }

    static ListResult LoadList(string q, string season, string part)
    {
        var db = LibraryDb.Instance;
        int total = db.Count();
        List<ListItem> items;
        if (TextUtil.Plain(q).Length > 0)
            items = db.Search(q, 2000).Select(h => new ListItem(h.Song, h.Snippet, h.Snippet.Length > 0 ? h.Snippet : h.Song.Title)).ToList();
        else
        {
            var first = db.FirstLines();
            items = db.List().Select(song =>
            {
                string pre = first.TryGetValue(song.Id, out var f) ? f : "";
                string one = pre.Split('\n')[0];
                return new ListItem(song, one, pre.Length > 0 ? pre : song.Title);
            }).ToList();
        }
        bool noTag(ListItem i) => (season.Length > 0 && i.Song.Seasons.Length == 0) || (part.Length > 0 && i.Song.Parts.Length == 0);
        int hidden = items.Count(i => noTag(i));
        var kept = items.Where(i => (season.Length == 0 || i.Song.Seasons.Contains(season)) && (part.Length == 0 || i.Song.Parts.Contains(part))).ToList();
        return new ListResult(kept, total, hidden);
    }

    void RenderCards()
    {
        Cards.ItemsSource = _filtered.Take(_shown).Select(i =>
        {
            var s = i.Song;
            string parts = s.Parts.Length > 0 ? string.Join(", ", s.Parts.Select(Loc.T)) : Loc.T("chưa có phần lễ");
            if (s.Seasons.Length > 0) parts += " · " + string.Join(", ", s.Seasons.Select(Loc.T));
            string line = i.Snippet.Length == 0 ? Loc.T("chưa đọc được lời") : i.Snippet.Length > 60 ? i.Snippet[..60] + "…" : i.Snippet;
            return MakeCard(new SongCard(s.Title, line, parts, s.LastSung?.ToString("dd/MM/yyyy") ?? Loc.T("chưa có")), s, i.Preview, 40);
        }).ToList();
        int left = _filtered.Count - _shown;
        MoreBtn.IsVisible = left > 0;
        if (left > 0) MoreBtn.Content = Loc.TF("Hiện thêm {0} bài (còn {1})", Math.Min(PageSize, left), left);
        UpdateSelUi();
    }

    // ---------- chọn nhiều bài để xoá, hoặc xoá tất cả (mỗi việc hỏi 2 lần) ----------

    bool _selectMode;
    readonly HashSet<long> _picked = new();

    void UpdateSelUi()
    {
        SelBar.IsVisible = _selectMode;
        SelectBtn.Classes.Set("active", _selectMode);
        SelectBtn.Content = _selectMode ? Loc.T("☑  Đang chọn để xoá") : Loc.T("☑  Chọn để xoá");
        if (!_selectMode) return;
        int n = _picked.Count;
        SelCount.Text = n == 0
            ? Loc.T("Chế độ chọn để xoá: tích vào từng bài (hoặc bấm vào thẻ bài) rồi bấm \"Xoá các bài đã chọn\".")
            : Loc.TF("Đã chọn {0} bài. Bấm \"Xoá các bài đã chọn\" để xoá (sẽ hỏi 2 lần).", n);
        SelDeleteBtn.IsEnabled = n > 0;
        SelDeleteBtn.Content = n > 0 ? Loc.TF("🗑 Xoá {0} bài đã chọn", n) : Loc.T("🗑 Xoá các bài đã chọn");
    }

    void OnSelectMode(object? s, RoutedEventArgs e)
    {
        _selectMode = !_selectMode;
        _picked.Clear();
        RenderCards();
    }

    void OnSelAllShown(object? s, RoutedEventArgs e)
    {
        foreach (var i in _filtered) _picked.Add(i.Song.Id);
        RenderCards();
    }

    void OnSelNone(object? s, RoutedEventArgs e)
    {
        _picked.Clear();
        RenderCards();
    }

    async void OnDeleteSelected(object? s, RoutedEventArgs e)
    {
        try
        {
            if (_picked.Count == 0) return;
            var ids = _picked.ToList();
            var titles = LibraryDb.Instance.List().Where(x => _picked.Contains(x.Id)).Select(x => x.Title).ToList();
            await DeleteManyAsync(ids, titles, false);
        }
        catch (Exception ex) { Logger.Error("Xoá nhiều bài lỗi", ex); MainWindow.Current?.Toast(Loc.T("Không xoá được: ") + ex.Message); }
    }

    async void OnDeleteAllSongs(object? s, RoutedEventArgs e)
    {
        try
        {
            var all = await Task.Run(() => LibraryDb.Instance.List().ToList());
            if (all.Count == 0) { MainWindow.Current?.Toast(Loc.T("Thư viện đang trống, không có gì để xoá")); return; }
            await DeleteManyAsync(all.Select(x => x.Id).ToList(), all.Select(x => x.Title).ToList(), true);
        }
        catch (Exception ex) { Logger.Error("Xoá tất cả bài lỗi", ex); MainWindow.Current?.Toast(Loc.T("Không xoá được: ") + ex.Message); }
    }

    /// <summary>Hỏi PIN (nếu có), rồi hai hộp xác nhận liên tiếp, rồi mới xoá.</summary>
    async Task DeleteManyAsync(List<long> ids, List<string> titles, bool all)
    {
        if (TopOf() is not Window top) return;
        if (!await PinDialog.AllowAsync(top, all ? Loc.T("xoá tất cả bài khỏi thư viện") : Loc.TF("xoá {0} bài khỏi thư viện", ids.Count))) return;
        if (!await DeleteConfirmDialog.AskAsync(top, titles, all)) { MainWindow.Current?.Toast(Loc.T("Đã huỷ, không xoá bài nào")); return; }
        int n = await Task.Run(() => LibraryDb.Instance.DeleteSongs(ids));
        _picked.Clear();
        if (all) _selectMode = false;
        MainWindow.Current?.Toast(Loc.TF("Đã xoá {0} bài khỏi thư viện. File .pptx trên máy không bị xoá", n), 8);
        await RefreshListAsync();
    }

    void OnMore(object? s, RoutedEventArgs e)
    {
        _shown += PageSize;
        RenderCards();
    }

    /// <summary>Đọc lời bài hát của các file chưa đọc hoặc vừa đổi (nền, không đứng app), rồi nạp lại danh sách. Tìm theo tên dùng được ngay trong lúc đọc.</summary>
    async Task IndexTextsAsync()
    {
        if (_indexing) return;
        _indexing = true;
        try
        {
            var progress = new Progress<(int Done, int Total)>(p =>
            {
                if (p.Total > 0 && p.Done < p.Total) ShowSearchStatus(Loc.TF("Đang đọc lời bài hát {0}/{1} file... (tìm theo tên dùng được ngay)", p.Done, p.Total));
            });
            var rep = await Task.Run(() => LibraryDb.Instance.IndexTexts(progress));
            if (rep.Done > 0)
            {
                _indexNote = Loc.TF("Đã đọc lời {0} file.", rep.Lyrics);
                if (rep.OldPpt > 0) _indexNote += Loc.TF(" {0} file .ppt cũ chưa đọc được lời (chỉ tìm theo tên).", rep.OldPpt);
                if (rep.Failed > 0) _indexNote += Loc.TF(" {0} file không đọc được.", rep.Failed);
                Logger.Info("Đọc lời: " + _indexNote);
            }
            await RefreshListAsync();
        }
        catch (Exception ex) { Logger.Error("Đọc lời bài hát lỗi", ex); }
        finally { _indexing = false; }
    }

    // ---------- 4.1: mẫu lễ và thứ tự lễ ----------

    static string FileOf(SongRow s) => s.Files.Length > 0 ? s.Files[0].Path : "";

    const string SongDrag = "smass-song", SlotDrag = "smass-slot", PartDrag = "smass-part";

    string _lastAutoName = "";

    /// <summary>Qua ngày mới thì tên lễ tự đặt (chưa ai sửa tay) đổi theo Chúa nhật tới. Tên người dùng tự gõ thì giữ nguyên.</summary>
    public void RefreshAutoName()
    {
        string cur = OrderNameNow, fresh = DefaultOrderName();
        bool auto = cur.Length == 0 || cur == _lastAutoName || cur == fresh || IsOldAutoName(cur);
        _lastAutoName = fresh;
        if (!auto || cur == fresh) return;
        OrderName.Text = fresh;
        if (_order.Name.Length > 0 && _order.Name == cur) _order.Name = fresh;
    }

    /// <summary>Tên dạng "Chúa nhật XX 14-12-2026" do app đặt cho một ngày đã qua.</summary>
    static bool IsOldAutoName(string name)
    {
        if (name.Length < 12 || name[^11] != ' ') return false;
        if (!DateOnly.TryParseExact(name[^10..], "dd-MM-yyyy", out var d) || d >= DateOnly.FromDateTime(DateTime.Today)) return false;
        return name[..^11] == LiturgyCalendar.Describe(d).Label;
    }

    static string DefaultOrderName()
    {
        var d = LiturgyCalendar.NextSunday(DateOnly.FromDateTime(DateTime.Today));
        return $"{LiturgyCalendar.Describe(d).Label} {d:dd-MM-yyyy}";
    }

    // 7.4: đồng bộ thư viện chung; đóng hộp thì vẽ lại danh sách
    async void OnSync(object? s, RoutedEventArgs e)
    {
        try
        {
            if (TopOf() is not Window top) return;
            await new SyncDialog((s as Control)?.Tag as string == "pick").ShowDialog(top);
            await RefreshListAsync();
        }
        catch (Exception ex) { Logger.Error("Mở đồng bộ lỗi", ex); }
    }

    void OnUpload(object? s, RoutedEventArgs e)
    {
        try { if (TopOf() is Window top) new UploadDialog().ShowDialog(top); }
        catch (Exception ex) { Logger.Error("Mở đăng bài lỗi", ex); }
    }

    // ---------- 4.7: gói lễ ----------

    static Avalonia.Platform.Storage.FilePickerFileType PackageType => new(Loc.T("Gói lễ SMass")) { Patterns = new[] { "*.smassle" } };

    async void OnUnicodeCopy(object? s, Avalonia.Interactivity.RoutedEventArgs e)
    {
        try
        {
            if (TopOf() is not { } top) return;
            var picked = await top.StorageProvider.OpenFilePickerAsync(new Avalonia.Platform.Storage.FilePickerOpenOptions
            {
                Title = Loc.T("Chọn bài dùng font cũ"),
                FileTypeFilter = new[] { new Avalonia.Platform.Storage.FilePickerFileType("PowerPoint") { Patterns = new[] { "*.pptx", "*.ppsx" } } }
            });
            if (picked.Count == 0 || picked[0].Path is not { IsFile: true } uri) return;
            var (path, runs) = await System.Threading.Tasks.Task.Run(() => UnicodeCopy.Make(uri.LocalPath));
            MainWindow.Current?.Toast(path == null ? Loc.T("Không thấy chữ font cũ trong các slide") : Loc.TF("Đã đổi {0} đoạn chữ. Bản mới: {1}. Hãy mở xem lại trước khi chiếu", runs, path), 12);
        }
        catch (Exception ex) { Logger.Error("Tạo bản Unicode lỗi", ex); MainWindow.Current?.Toast(Loc.T("Không tạo được: ") + ex.Message); }
    }

    /// <summary>12.4: xuất tất cả bài trong thư viện.</summary>
    async void OnExportSongs(object? s, Avalonia.Interactivity.RoutedEventArgs e)
    {
        try
        {
            if (TopOf() is not { } top) return;
            var picked = await top.StorageProvider.OpenFolderPickerAsync(new Avalonia.Platform.Storage.FolderPickerOpenOptions { Title = Loc.T("Chọn thư mục để xuất bài hát") });
            if (picked.Count == 0 || picked[0].Path is not { IsFile: true } uri) return;
            var songs = LibraryDb.Instance.List()
                .SelectMany(song => song.Files.Select(f => (song.Title, song.Parts.FirstOrDefault() ?? "Chưa phân loại", f.Path))).ToList();
            var r = await System.Threading.Tasks.Task.Run(() => SongExport.Run(songs, uri.LocalPath));
            MainWindow.Current?.Toast(Loc.TF("Đã xuất {0} file", r.Copied) + (r.Missing > 0 ? Loc.TF(", {0} file không còn trên máy", r.Missing) : "") + (r.Failed > 0 ? Loc.TF(", {0} file chép lỗi", r.Failed) : ""), 10);
        }
        catch (Exception ex) { Logger.Error("Xuất bài hát lỗi", ex); MainWindow.Current?.Toast(Loc.T("Không xuất được: ") + ex.Message); }
    }

    void OnPackageMenu(object? s, RoutedEventArgs e)
    {
        if (s is not Control anchor) return;
        var save = new MenuItem { Header = Loc.T("Xuất gói lễ đang soạn") };
        save.Click += (_, _) => ExportPackage();
        var open = new MenuItem { Header = Loc.T("Mở gói lễ") };
        open.Click += (_, _) => ImportPackage();
        var menu = new MenuFlyout();
        menu.Items.Add(save);
        menu.Items.Add(open);
        menu.ShowAt(anchor);
    }

    async void ExportPackage()
    {
        try
        {
            if (_order.Slots.All(x => x.Empty)) { MainWindow.Current?.Toast(Loc.T("Lễ chưa có bài nào")); return; }
            if (TopOf() is not { } top) return;
            var f = await top.StorageProvider.SaveFilePickerAsync(new Avalonia.Platform.Storage.FilePickerSaveOptions
            {
                Title = Loc.T("Lưu gói lễ"),
                SuggestedFileName = "goi-le-" + DateTime.Now.ToString("yyyy-MM-dd") + ".smassle",
                FileTypeChoices = new[] { PackageType }
            });
            if (f == null) return;
            var order = _order;
            string size = ServicePackage.SizeAdvice(ServicePackage.EstimateBytes(order));   // 12.7c
            if (size.Length > 0) MainWindow.Current?.Toast(size, 14);
            var missing = await Task.Run(() => ServicePackage.Export(order, f.Path.LocalPath));
            MainWindow.Current?.Toast(missing.Count == 0 ? Loc.T("Đã xuất gói lễ") : Loc.T("Đã xuất, nhưng THIẾU FILE: ") + string.Join(", ", missing), 10);
        }
        catch (Exception ex) { Logger.Error("Xuất gói lễ lỗi", ex); MainWindow.Current?.Toast(Loc.T("Không xuất được: ") + ex.Message); }
    }

    async void ImportPackage()
    {
        try
        {
            if (TopOf() is not Window top) return;
            var picked = await top.StorageProvider.OpenFilePickerAsync(new Avalonia.Platform.Storage.FilePickerOpenOptions
            {
                Title = Loc.T("Mở gói lễ"), FileTypeFilter = new[] { PackageType }
            });
            if (picked.Count == 0) return;
            string path = picked[0].Path.LocalPath;
            var clashes = await Task.Run(() => ServicePackage.Clashes(path));
            bool keepLocal = false;
            if (clashes.Count > 0)
            {
                var answer = await ClashDialog.AskAsync(top, clashes.Select(c => c.Title));
                if (answer == null) return;
                keepLocal = answer.Value;
            }
            _order = await Task.Run(() => ServicePackage.Import(path, keepLocal, clashes));
            OrderName.Text = _order.Name;
            OrderChanged();
            RefreshSaved();
            var installed = InstalledFonts();
            if (installed.Count == 0)
                MainWindow.Current?.Toast(Loc.T("Đã mở gói lễ. Vào \"Kiểm tra font\" để xem máy này có thiếu font không"), 10);
            else
            {
                var miss = FontChecker.MissingAmong(await Task.Run(() => ServicePackage.FontsNeeded(path)), installed);
                MainWindow.Current?.Toast(miss.Count == 0
                    ? Loc.T("Đã mở gói lễ. Máy này đủ font cho các bài trong gói")
                    : Loc.TF("Đã mở gói lễ. Máy này chưa cài font: {0}{1}.", string.Join(", ", miss.Take(6)), miss.Count > 6 ? Loc.TF(" và {0} font nữa", miss.Count - 6) : "") + AppFonts.HintFor(miss), miss.Count == 0 ? 8 : 18);
            }
        }
        catch (Exception ex) { Logger.Error("Mở gói lễ lỗi", ex); MainWindow.Current?.Toast(Loc.T("Không mở được gói: ") + ex.Message, 8); }
    }

    void RefreshSaved()
    {
        try { SavedOrders.ItemsSource = OrderStore.Instance.Saved(); }
        catch (Exception ex) { Logger.Error("Không đọc được danh sách lễ", ex); }
    }

    string _overwrite = "";   // tên lễ đã nhắc trùng; bấm Lưu lần nữa mới ghi đè

    // 12.14c: thanh trên của màn chiếu dùng chung lễ đang soạn ở đây
    public string OrderNameNow => (OrderName.Text ?? "").Trim();
    public bool OrderUnsaved => OrderStore.Instance.Unsaved(_order);

    public void SetOrderName(string name)
    {
        OrderName.Text = (name ?? "").Trim();
        _overwrite = "";
    }

    public bool SaveOrderFromBar() => TrySaveOrder();

    public void NewOrderFromBar() => OnNewOrder(null, new RoutedEventArgs());

    void OnSaveOrder(object? s, RoutedEventArgs e) => TrySaveOrder();

    /// <summary>12.1d: lưu lễ đang soạn rồi mở lễ mới cùng mẫu. Lưu không được (hoặc đang chờ bấm lần nữa để ghi đè) thì giữ nguyên lễ cũ.</summary>
    void OnSaveAndNew(object? s, RoutedEventArgs e)
    {
        if (!TrySaveOrder()) return;
        OnNewOrder(null, new RoutedEventArgs());
        MainWindow.Current?.Toast(Loc.T("Đã lưu lễ trước và mở lễ mới"), 4);
    }

    /// <summary>Trả về true khi đã ghi được lễ.</summary>
    bool TrySaveOrder()
    {
        try
        {
            string name = (OrderName.Text ?? "").Trim();
            var store = OrderStore.Instance;
            if (name.Length > 0 && !name.Equals(_order.Name, StringComparison.OrdinalIgnoreCase) && store.Exists(name) && _overwrite != name)
            {
                _overwrite = name;
                MainWindow.Current?.Toast(Loc.T("Đã có lễ tên này. Bấm Lưu lần nữa để ghi đè."), 5);
                return false;
            }
            _order.Name = name;
            store.Save(_order);
            _overwrite = "";
            OrderChanged();
            RefreshSaved();
            MainWindow.Current?.Toast(Loc.T("Đã lưu lễ ") + name);
            return true;
        }
        catch (Exception ex) { Logger.Error("Lưu lễ lỗi", ex); MainWindow.Current?.Toast(Loc.T("Không lưu được: ") + ex.Message); return false; }
    }

    void OnNewOrder(object? s, RoutedEventArgs e)
    {
        var t = OrderStore.Instance.Templates().FirstOrDefault(x => x.Name == _order.Template) ?? OrderStore.BuiltIn[0];
        _order = OrderStore.Apply(t, null);
        OrderName.Text = DefaultOrderName();
        OrderChanged();
    }

    void OnOpenOrder(object? s, RoutedEventArgs e)
    {
        if (SavedOrders.SelectedItem is not string name) { MainWindow.Current?.Toast(Loc.T("Chọn một lễ đã lưu trước")); return; }
        OpenOrderByName(name);
    }

    /// <summary>Mở một lễ đã lưu để soạn (từ nút Mở ở màn Thư viện hoặc thanh trên màn chiếu).</summary>
    public void OpenOrderByName(string name)
    {
        var o = OrderStore.Instance.Load(name);
        if (o == null) { MainWindow.Current?.Toast(Loc.T("Không mở được lễ này")); return; }
        _order = o;
        OrderName.Text = o.Name;
        OrderChanged();
        int gone = o.Slots.Count(x => x.Path.Length > 0 && !File.Exists(x.Path));
        if (gone > 0) MainWindow.Current?.Toast(Loc.TF("{0} bài trong lễ này không còn file trên máy", gone), 6);
        else MainWindow.Current?.Toast(Loc.T("Đã mở lễ ") + name);
    }

    /// <summary>Tên các lễ đã lưu (mới nhất trước nếu kho trả theo thứ tự đó).</summary>
    public IReadOnlyList<string> SavedOrderNames() => OrderStore.Instance.Saved().ToList();

    async void OnDeleteOrder(object? s, RoutedEventArgs e)
    {
        try
        {
            if (SavedOrders.SelectedItem is not string name) { MainWindow.Current?.Toast(Loc.T("Chọn một lễ đã lưu trước")); return; }
            if (MainWindow.Current is not { } w || !await PinDialog.AllowAsync(w, Loc.TF("xoá lễ \"{0}\"", name))) return;
            OrderStore.Instance.Delete(name);
            RefreshSaved();
            BuildSlots();
            w.Toast(Loc.T("Đã xoá lễ ") + name);
        }
        catch (Exception ex) { Logger.Error("Xoá lễ lỗi", ex); MainWindow.Current?.Toast(Loc.T("Không xoá được lễ")); }
    }

    /// <summary>Thả bài hoặc ô khác vào ô thứ i.</summary>
    void MakeDropTarget(Grid g, int i)
    {
        DragDrop.SetAllowDrop(g, true);
        g.AddHandler(DragDrop.DragOverEvent, (object? _, DragEventArgs e) =>
        {
            if (!e.Data.Contains(SongDrag) && !e.Data.Contains(SlotDrag) && !e.Data.Contains(PartDrag)) return;
            e.DragEffects = e.Data.Contains(SongDrag) || e.Data.Contains(PartDrag) ? DragDropEffects.Copy : DragDropEffects.Move;
            e.Handled = true;
        });
        g.AddHandler(DragDrop.DropEvent, (object? _, DragEventArgs e) =>
        {
            if (e.Data.Get(SongDrag) is SongRow song) { if (TryFullMass(FileOf(song))) return; OrderStore.Assign(_order.Slots[i], song.Id, song.Title, FileOf(song)); GuideDialog.Mark(GuideDialog.StepAddSong); }
            else if (e.Data.Get(SlotDrag) is OrderSlot from) OrderStore.Move(_order, _order.Slots.IndexOf(from), i);
            else if (e.Data.Get(PartDrag) is string part) _order.Slots.Insert(Math.Clamp(i, 0, _order.Slots.Count), new OrderSlot { Part = part });   // ô mới chèn trước ô này, số các ô sau tự dồn
            else return;
            e.Handled = true;
            OrderChanged();
        });
        g.PointerPressed += async (_, e) =>
        {
            if (i >= _order.Slots.Count || !e.GetCurrentPoint(g).Properties.IsLeftButtonPressed) return;
            var data = new DataObject();
            data.Set(SlotDrag, _order.Slots[i]);
            await DragDrop.DoDragDrop(e, data, DragDropEffects.Move);
        };
    }

    async void OnAutoOrder(object? s, RoutedEventArgs e)
    {
        try
        {
            if (TopOf() is not { } top) return;
            var picked = await top.StorageProvider.OpenFilePickerAsync(new Avalonia.Platform.Storage.FilePickerOpenOptions
            {
                Title = Loc.T("Chọn các file .pptx của thánh lễ"),
                AllowMultiple = true,
                FileTypeFilter = new[] { new Avalonia.Platform.Storage.FilePickerFileType("PowerPoint") { Patterns = new[] { "*.pptx" } } }
            });
            var paths = picked.Select(f => f.Path.LocalPath).ToList();
            if (paths.Count == 0) return;
            var found = await Task.Run(() =>
            {
                LibraryDb.Instance.ImportFiles(paths);
                return paths.Select(p => (Path: p, Part: PartDetector.Detect(p), Id: LibraryDb.Instance.FindSongByPath(p))).ToList();
            });
            var unknown = new List<string>();
            int placed = 0;
            foreach (var f in found)
            {
                if (f.Part != null && f.Id is { } id && LibraryDb.Instance.Get(id) is { } song)
                {
                    PartDetector.Place(_order, f.Part, id, song.Title, f.Path);
                    placed++;
                }
                else unknown.Add(System.IO.Path.GetFileNameWithoutExtension(f.Path));
            }
            OrderChanged();
            MainWindow.Current?.Toast(Loc.TF("Đã tự xếp {0} bài. Hãy kiểm tra lại.", placed) +
                (unknown.Count > 0 ? Loc.T(" Chưa nhận ra (tự kéo vào ô): ") + string.Join(", ", unknown) : ""), 14);
        }
        catch (Exception ex)
        {
            Logger.Error("Tự xếp lễ lỗi", ex);
            MainWindow.Current?.Toast(Loc.T("Không tự xếp được: ") + ex.Message);
        }
    }

    void OnCloneOrder(object? s, RoutedEventArgs e)
    {
        try
        {
            if (OrderStore.Instance.Latest() is not { } last)
            {
                MainWindow.Current?.Toast(Loc.T("Chưa có lễ nào đã lưu để nhân bản"));
                return;
            }
            var from = last.Name;
            last.Date = "";   // lễ mới, chọn ngày lại
            last.Name = DefaultOrderName();
            if (OrderStore.Instance.Exists(last.Name)) last.Name += " (bản sao)";
            _order = last;
            OrderName.Text = last.Name;
            OrderChanged();
            MainWindow.Current?.Toast(Loc.TF("Đã nhân bản từ \"{0}\". Sửa xong bấm Lưu lễ", from));
        }
        catch (Exception ex) { Logger.Error("Nhân bản lễ lỗi", ex); MainWindow.Current?.Toast(Loc.T("Không nhân bản được: ") + ex.Message); }
    }

    async void OnShowOrder(object? s, RoutedEventArgs e)
    {
        if (_order.Slots.All(x => x.Empty || x.Off)) { MainWindow.Current?.Toast(Loc.T("Lễ chưa có bài nào đang bật")); return; }
        RecordSung();
        if (MainWindow.Current is { } win) await win.ShowOrderAsync(_order);
    }

    /// <summary>Thứ tự lễ đang soạn (để màn chiếu nạp lại sau khi đổi bộ lễ).</summary>
    public ServiceOrder CurrentOrder => _order;

    /// <summary>Chọn một bộ lễ (mẫu) cho lễ đang soạn: thứ tự các phần đổi theo bộ lễ, bài đã chọn được giữ ở ô cùng tên. false = không thấy bộ lễ.</summary>
    public bool UseTemplate(string name)
    {
        var t = OrderStore.Instance.Templates().FirstOrDefault(x => x.Name == name);
        if (t == null) return false;
        _order = OrderStore.Apply(t, _order);
        OrderChanged();
        GuideDialog.Mark(GuideDialog.StepType);
        return true;
    }

    /// <summary>"+ Vào lễ": hiện danh sách các phần của thứ tự lễ (có số thứ tự) để chọn cho bài vào phần nào. Ô gợi ý có dấu ★.</summary>
    void ChooseSlotFor(SongRow song, Control anchor)
    {
        var menu = new MenuFlyout();
        menu.Items.Add(new MenuItem { Header = Loc.TF("Cho \"{0}\" vào phần nào?", song.Title), IsEnabled = false });
        int suggest = OrderStore.SuggestSlot(_order, _part, song.Parts);
        for (int i = 0; i < _order.Slots.Count; i++)
        {
            int idx = i;
            var sl = _order.Slots[i];
            string head = $"{i + 1}. {Loc.T(sl.Part)}" + (sl.Off ? Loc.T(" (đang tắt)") : "")
                + (sl.Empty ? Loc.T("  · trống") : Loc.T("  · đang có: ") + sl.Title + Loc.T(" (sẽ thay)")) + (i == suggest ? Loc.T("  ★ gợi ý") : "");
            var item = new MenuItem { Header = head };
            item.Click += (_, _) => PutIntoSlot(song, idx);
            menu.Items.Add(item);
        }
        menu.Items.Add(new Separator());
        var more = new MenuItem { Header = Loc.T("+ Thêm phần mới ở cuối rồi cho vào") };
        more.Click += (_, _) =>
        {
            _order.Slots.Add(new OrderSlot { Part = song.Parts.FirstOrDefault() ?? "Khác" });
            PutIntoSlot(song, _order.Slots.Count - 1);
        };
        menu.Items.Add(more);
        menu.ShowAt(anchor);
    }

    void PutIntoSlot(SongRow song, int idx)
    {
        if (idx < 0 || idx >= _order.Slots.Count || TryFullMass(FileOf(song))) return;
        OrderStore.Assign(_order.Slots[idx], song.Id, song.Title, FileOf(song));
        OrderChanged();
        GuideDialog.Mark(GuideDialog.StepAddSong);
        MainWindow.Current?.Toast(Loc.TF("Đã cho \"{0}\" vào phần {1}. {2}", song.Title, idx + 1, Loc.T(_order.Slots[idx].Part)));
    }

    /// <summary>Bài đã được định vị là tổng lễ: không nhét vào một ô mà mở bảng định vị.</summary>
    bool TryFullMass(string path)
    {
        if (!FullMass.IsFull(path) || TopOf() is not Window top) return false;
        _ = FullMassDialog.OpenAsync(top, path);
        return true;
    }

    void AddToOrder(SongRow song)
    {
        if (TryFullMass(FileOf(song))) return;
        OrderStore.Add(_order, song.Id, song.Title, FileOf(song), _part, song.Parts);
        OrderChanged();
        GuideDialog.Mark(GuideDialog.StepAddSong);
    }

    void OrderChanged()
    {
        OrderStore.Instance.SaveCurrent(_order);
        BuildSlots();
    }

    void BuildSlots()
    {
        BuildOrderTemplates();
        bool unsaved = OrderStore.Instance.Unsaved(_order);   // 12.14
        SaveOrderBtn.Content = Loc.T(unsaved ? "● Lưu lễ" : "Lưu lễ");
        ToolTip.SetTip(SaveOrderBtn, Loc.T(unsaved ? "Lễ có thay đổi chưa lưu" : "Lễ đã lưu"));
        var day = MassDate.Parse(_order.Date);   // 12.10
        MassDay.SelectedDate = day?.ToDateTime(TimeOnly.MinValue);
        DayLabel.Text = day is { } dd ? LiturgyCalendar.Describe(dd).Display : "";
        DayLabel.IsVisible = day != null;
        CountdownBtn.Content = _order.CountdownTime.Length > 0 ? Loc.T("Đếm ngược: ") + _order.CountdownTime : Loc.T("Đếm ngược: tắt");
        Slots.Children.Clear();
        for (int i = 0; i < _order.Slots.Count; i++) {
            Slots.Children.Add(MakeSlot(i));
            var slot = _order.Slots[i];
            if (OrderStore.KindOf(slot.Part) == OrderStore.KindSong)
                Slots.Children.Add(SlotButton(Loc.T("🎲 Ngẫu nhiên ") + Loc.T(slot.Part), Loc.T("Tự chọn một bài đã phân loại ") + Loc.T(slot.Part), () =>
                {
                    if (PickRandom(slot)) OrderChanged();
                    else MainWindow.Current?.Toast(Loc.TF("Chưa có bài {0} nào được phân loại {1}", Loc.T(slot.Part), Loc.T(OrderSeason())));
                }));
        }
        Slots.Children.Add(MakeEndZone());
    }

    /// <summary>Vạch cuối danh sách ô: thả ô mới hoặc một ô đang có vào đây để đưa xuống cuối thứ tự lễ.</summary>
    Border MakeEndZone()
    {
        var hint = new TextBlock { Text = Loc.T("▼ Thả vào đây để đưa xuống cuối"), FontSize = 12, HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Center };
        hint.Classes.Add("muted");
        var zone = new Border { Padding = new Thickness(6), Background = Brushes.Transparent, Child = hint };
        DragDrop.SetAllowDrop(zone, true);
        zone.AddHandler(DragDrop.DragOverEvent, (object? _, DragEventArgs e) =>
        {
            if (!e.Data.Contains(SlotDrag) && !e.Data.Contains(PartDrag)) return;
            e.DragEffects = e.Data.Contains(PartDrag) ? DragDropEffects.Copy : DragDropEffects.Move;
            e.Handled = true;
        });
        zone.AddHandler(DragDrop.DropEvent, (object? _, DragEventArgs e) =>
        {
            if (e.Data.Get(SlotDrag) is OrderSlot from) OrderStore.Move(_order, _order.Slots.IndexOf(from), _order.Slots.Count);
            else if (e.Data.Get(PartDrag) is string part) _order.Slots.Add(new OrderSlot { Part = part });
            else return;
            e.Handled = true;
            OrderChanged();
        });
        return zone;
    }

    void BuildOrderTemplates()
    {
        OrderTemplates.Children.Clear();
        var all = OrderStore.Instance.Templates();
        foreach (var t in all)
        {
            var b = new Button { Content = Loc.T(t.Name), FontSize = 17 };
            b.Classes.Add("chip");
            b.Classes.Set("active", t.Name == _order.Template);
            b.Click += (_, _) => { _order = OrderStore.Apply(t, _order); OrderChanged(); GuideDialog.Mark(GuideDialog.StepType); };
            OrderTemplates.Children.Add(b);
        }
        DeleteTemplateBtn.IsVisible = all.Any(t => t.Name == _order.Template && !t.BuiltIn);
    }

    static Button SlotButton(string text, string tip, Action run)
    {
        var b = new Button { Content = text };
        b.Classes.Add("chip"); b.Classes.Add("pill");
        if (text.Length <= 2) { b.MinWidth = 40; b.Padding = new Thickness(8, 9); b.HorizontalContentAlignment = Avalonia.Layout.HorizontalAlignment.Center; }
        if (text == "✕") b.Classes.Add("warn");
        ToolTip.SetTip(b, tip);
        b.Click += (_, _) => run();
        return b;
    }

    Grid MakeSlot(int i)
    {
        var slot = _order.Slots[i];
        string kind = OrderStore.KindOf(slot.Part);   // 12.1b: ghi loại phần khi không phải bài hát
        var name = new TextBlock { Text = $"{i + 1}. " + Loc.T(slot.Part).ToUpperInvariant() + (kind == OrderStore.KindSong ? "" : " · " + Loc.T(kind).ToUpperInvariant()) + (slot.Off ? Loc.T(" · ĐANG TẮT") : "") };
        name.Classes.Add("caps");
        var content = new TextBlock { Text = slot.Empty ? Loc.T("Ô trống") : slot.Title, TextWrapping = TextWrapping.Wrap };
        if (slot.Empty) content.Classes.Add("muted");

        // khung nét đứt nổi bật: nét dày màu nhấn sáng, nền ô khác nền thẻ (rõ cả giao diện sáng lẫn tối)
        var dashed = new Rectangle
        {
            StrokeThickness = 2,
            StrokeDashArray = new AvaloniaList<double> { 3.5, 2.5 },
            StrokeLineCap = PenLineCap.Round,
            RadiusX = 10,
            RadiusY = 10,
            IsHitTestVisible = false,
        };
        dashed.Bind(Shape.StrokeProperty, this.GetResourceObservable("SlotDashBrush"));
        dashed.Bind(Shape.FillProperty, this.GetResourceObservable("SlotFillBrush"));

        if (slot.Off) { name.Opacity = 0.5; content.Opacity = 0.5; }

        var buttons = new WrapPanel();
        buttons.Children.Add(SlotButton(Loc.T(slot.Off ? "Bật" : "Tắt"), Loc.T(slot.Off ? "Bật lại phần này để đưa lên màn chiếu" : "Tắt phần này: vẫn giữ bài nhưng không đưa lên màn chiếu"),
            () => { slot.Off = !slot.Off; OrderChanged(); }));
        buttons.Children.Add(SlotButton(Loc.T("Soạn chữ"), Loc.T("Gõ hoặc dán chữ thẳng vào phần này, không cần lưu vào thư viện"), () => TypeIntoSlot(slot)));
        buttons.Children.Add(SlotButton(Loc.T("Video"), Loc.T("Chèn một video (.mp4) vào phần này; video được nhúng vào một slide và phát bằng PowerPoint"), () => VideoIntoSlot(slot)));
        buttons.Children.Add(SlotButton(Loc.T("Kinh"), Loc.T("Chọn một kinh trong thư viện Kinh để đưa vào phần này"), () => PrayerIntoSlot(slot)));
        buttons.Children.Add(SlotButton(Loc.T("Sách"), Loc.T("Chọn một bài trong sách hát cho phần này"), () => BookIntoSlot(slot)));
        buttons.Children.Add(SlotButton(Loc.T("Chọn câu"), Loc.T("Tìm bài, chọn từng câu muốn chiếu và lặp điệp khúc"), () => PickIntoSlot(slot)));
        if (i > 0) buttons.Children.Add(SlotButton(Loc.T("▲"), Loc.T("Đưa bài này lên một ô trong thứ tự lễ"), () => { OrderStore.Move(_order, i, i - 1); OrderChanged(); }));
        if (i < _order.Slots.Count - 1) buttons.Children.Add(SlotButton(Loc.T("▼"), Loc.T("Đưa bài này xuống một ô trong thứ tự lễ"), () => { OrderStore.Move(_order, i, i + 1); OrderChanged(); }));
                buttons.Children.Add(SlotButton(Loc.T("✕"), Loc.T("Bỏ ô này khỏi thứ tự lễ, không xoá bài trong thư viện"), () => { _order.Slots.Remove(slot); OrderChanged(); }));
        buttons.Children.Add(SlotButton(Loc.T("↻"), Loc.T("Reset phần này: bỏ file hoặc các file đang có để nhập bài mới"), () => { OrderStore.Assign(slot, 0, "", ""); OrderChanged(); }));

        var inner = new StackPanel { Margin = new Thickness(12, 9, 12, 2), Spacing = 2 };
        inner.Children.Add(name);
        inner.Children.Add(content);
        inner.Children.Add(buttons);
        var g = new Grid { Background = Brushes.Transparent };
        g.Children.Add(dashed);
        g.Children.Add(inner);
        MakeDropTarget(g, i);
        return g;
    }

    /// <summary>12.6: soạn chữ trực tiếp vào một phần lễ.</summary>
    async void TypeIntoSlot(OrderSlot slot)
    {
        try
        {
            if (TopOf() is not Window top) return;
            var made = await TextSlideDialog.AskAsync(top, slot);
            if (made == null || !_order.Slots.Contains(slot)) return;
            OrderStore.Assign(slot, 0, made.Title, made.Path);
            OrderChanged();
        }
        catch (Exception ex) { Logger.Error("Soạn chữ vào lễ lỗi", ex); MainWindow.Current?.Toast(Loc.T("Không soạn được: ") + ex.Message); }
    }

    /// <summary>12.7a: chèn video vào một phần lễ bằng cách nhúng vào file .pptx một slide (không thêm thư viện phát).</summary>
    async void VideoIntoSlot(OrderSlot slot)
    {
        try
        {
            if (TopOf() is not Window top) return;
            var picked = await top.StorageProvider.OpenFilePickerAsync(new Avalonia.Platform.Storage.FilePickerOpenOptions
            {
                Title = Loc.T("Chọn video để chèn vào ") + Loc.T(slot.Part) + Loc.T(" (nên dùng .mp4)"),
                FileTypeFilter = new[] { new Avalonia.Platform.Storage.FilePickerFileType("Video") { Patterns = new[] { "*.mp4", "*.m4v", "*.mov", "*.wmv", "*.avi" } } }
            });
            if (picked.Count == 0) return;
            string video = picked[0].Path.LocalPath;
            var info = new FileInfo(video);
            string advice = VideoSlide.Advice(info.Name, info.Exists ? info.Length : 0);
            MainWindow.Current?.Toast(Loc.T("Đang đưa video vào file lễ…") + (advice.Length > 0 ? " " + advice : ""), advice.Length > 0 ? 12 : 6);
            string name = VideoSlide.NameOf(video);
            bool playOnNext = SettingsStore.Load().VideoPlayOnNext;   // 12.7d
            string path = await Task.Run(() => VideoSlide.Create(OrderStore.Instance.TextDir, video, name, playOnNext));
            if (!_order.Slots.Contains(slot)) return;
            OrderStore.Assign(slot, 0, name, path);
            OrderChanged();
            MainWindow.Current?.Toast(Loc.T("Đã chèn video. Hãy chiếu thử cả đoạn trên máy nhà thờ trước giờ lễ."), 10);
        }
        catch (Exception ex) { Logger.Error("Chèn video vào lễ lỗi", ex); MainWindow.Current?.Toast(Loc.T("Không chèn được video: ") + ex.Message, 10); }
    }

    /// <summary>12.2b: chọn kinh từ thư viện Kinh cho một phần lễ.</summary>
    async void PrayerIntoSlot(OrderSlot slot)
    {
        try
        {
            if (TopOf() is not Window top) return;
            var targets = _order.Slots.Where(x => OrderStore.KindOf(x.Part) == OrderStore.KindText).ToList();
            if (!targets.Contains(slot)) targets.Insert(0, slot);
            var picked = await PrayerDialog.AskWithTargetAsync(top, slot, targets);
            if (picked == null) return;
            var (made, target) = picked.Value;
            if (!_order.Slots.Contains(target)) return;
            OrderStore.Assign(target, 0, made.Title, made.Path);
            OrderChanged();
            GuideDialog.Mark(GuideDialog.StepAddPrayer);
        }
        catch (Exception ex) { Logger.Error("Đưa kinh vào lễ lỗi", ex); MainWindow.Current?.Toast(Loc.T("Không thêm được kinh: ") + ex.Message); }
    }

    /// <summary>12.3b: chọn bài từ sách hát cho một phần lễ.</summary>
    async void BookIntoSlot(OrderSlot slot)
    {
        try
        {
            if (TopOf() is not Window top) return;
            var made = await SongBookDialog.AskAsync(top, slot);
            if (made == null || !_order.Slots.Contains(slot)) return;
            OrderStore.Assign(slot, made.SongId, made.Title, made.Path);
            OrderChanged();
            GuideDialog.Mark(GuideDialog.StepAddSong);
        }
        catch (Exception ex) { Logger.Error("Đưa bài từ sách vào lễ lỗi", ex); MainWindow.Current?.Toast(Loc.T("Không thêm được bài: ") + ex.Message); }
    }

    /// <summary>12.5b: chọn bài và từng câu cho một phần lễ.</summary>
    async void PickIntoSlot(OrderSlot slot)
    {
        try
        {
            if (TopOf() is not Window top) return;
            var made = await PickDialog.AskAsync(top, slot);
            if (made == null || !_order.Slots.Contains(slot)) return;
            OrderStore.Assign(slot, made.SongId, made.Title, made.Path);
            OrderChanged();
            GuideDialog.Mark(GuideDialog.StepAddSong);
        }
        catch (Exception ex) { Logger.Error("Chọn câu cho lễ lỗi", ex); MainWindow.Current?.Toast(Loc.T("Không thêm được bài: ") + ex.Message); }
    }

    async void OnSongBooks(object? s, RoutedEventArgs e)
    {
        try { if (TopOf() is Window top) await SongBookDialog.AskAsync(top, null); }
        catch (Exception ex) { Logger.Error("Mở sách hát lỗi", ex); MainWindow.Current?.Toast(Loc.T("Không mở được sách hát: ") + ex.Message); }
    }

    void OnGuide(object? s, RoutedEventArgs e)
    {
        try { if (TopOf() is Window top) GuideDialog.Open(top); }
        catch (Exception ex) { Logger.Error("Mở hướng dẫn nhanh lỗi", ex); MainWindow.Current?.Toast(Loc.T("Không mở được: ") + ex.Message); }
    }

    /// <summary>Cửa sổ chính khi màn Thư viện không đang hiện (gọi từ thanh trên của màn chiếu, 12.14d).</summary>
    TopLevel? TopOf() => TopLevel.GetTopLevel(this) ?? MainWindow.Current;

    /// <summary>12.14: menu "⋯" gom các việc ít dùng. Các nút cũ vẫn giữ nguyên.</summary>
    void OnMoreMenu(object? s, RoutedEventArgs e)
    {
        if (s is Control anchor) ShowMoreMenu(anchor);
    }

    /// <summary>Hiện menu "⋯" dưới nút <paramref name="anchor"/>; dùng cả từ thanh trên màn chiếu.</summary>
    public void ShowMoreMenu(Control anchor)
    {
        var menu = new MenuFlyout();
        void Add(string header, Action act)
        {
            var item = new MenuItem { Header = Loc.T(header) };
            item.Click += (_, _) =>
            {
                try { act(); }
                catch (Exception ex) { Logger.Error("Menu ⋯ lỗi: " + header, ex); MainWindow.Current?.Toast(Loc.T("Không làm được: ") + ex.Message); }
            };
            menu.Items.Add(item);
        }
        Add("Kiểm tra buổi lễ", async () =>
        {
            if (TopOf() is Window top) await PreCheckDialog.ShowAsync(top);
        });
        Add("Lịch phụng vụ", OpenCalendar);
        Add("Hướng dẫn nhanh", () => OnGuide(null, new RoutedEventArgs()));
        Add("Hướng dẫn một trang (để in)", () => MainWindow.Current?.Toast(OnePageGuide.Open().Message, 10));
        Add("Giao diện chiếu", () => OnSlideStyle(null, new RoutedEventArgs()));
        menu.Items.Add(new Separator());
        Add("Xuất gói lễ đang soạn", () => ExportPackage());
        Add("Mở gói lễ", () => ImportPackage());
        menu.Items.Add(new Separator());
        Add("Sao lưu thư viện ra USB", () => MainWindow.Current?.Navigate("paste"));
        Add("Nhập thư viện từ bản sao lưu", () => MainWindow.Current?.Navigate("paste"));
        menu.ShowAt(anchor);
    }

    async void OnSlideStyle(object? s, RoutedEventArgs e)
    {
        try { if (TopOf() is Window top) await SlideStyleDialog.ShowFor(top); }
        catch (Exception ex) { Logger.Error("Mở giao diện chiếu lỗi", ex); MainWindow.Current?.Toast(Loc.T("Không mở được: ") + ex.Message); }
    }

    async void OnPrayers(object? s, RoutedEventArgs e)
    {
        try { if (TopOf() is Window top) await PrayerDialog.AskAsync(top, null); }
        catch (Exception ex) { Logger.Error("Mở thư viện Kinh lỗi", ex); MainWindow.Current?.Toast(Loc.T("Không mở được thư viện Kinh: ") + ex.Message); }
    }

    /// <summary>12.9: thêm màn hình chính vào đầu lễ. Huỷ thì không thêm gì.</summary>
    async void OnAddScreen(object? s, RoutedEventArgs e)
    {
        try
        {
            if (TopOf() is not Window top) return;
            var slot = new OrderSlot { Part = TextSlides.Screen };
            var made = await TextSlideDialog.AskAsync(top, slot, "Thánh lễ");
            if (made == null) return;
            OrderStore.Assign(slot, 0, made.Title, made.Path);
            _order.Slots.Insert(0, slot);
            OrderChanged();
        }
        catch (Exception ex) { Logger.Error("Thêm màn hình chính lỗi", ex); MainWindow.Current?.Toast(Loc.T("Không thêm được: ") + ex.Message); }
    }

    /// <summary>Mở Lịch phụng vụ ở ngày lễ đang chọn (không có thì hôm nay); nút "Soạn lễ cho ngày này" trong lịch gọi <see cref="PickMassDay"/>.</summary>
    void OpenCalendar()
    {
        if (TopOf() is Window top) CalendarDialog.Open(top, MassDate.Parse(_order.Date), PickMassDay);
    }

    /// <summary>12.10: phím L (không kèm Ctrl, Shift, Alt) mở Lịch phụng vụ để chọn ngày lễ và lấy Đáp ca, Alleluia của ngày đó.
    /// Bỏ qua khi đang gõ chữ (ô tìm, tên lễ, ô ngày) hoặc khi ô đang gõ đã xử lý phím này.</summary>
    void OnLibKeys(object? s, KeyEventArgs e)
    {
        if (e.Handled || e.Key != Key.L || e.KeyModifiers != KeyModifiers.None) return;
        if (TopOf()?.FocusManager?.GetFocusedElement() is TextBox or CalendarDatePicker) return;
        e.Handled = true;
        try { OpenCalendar(); }
        catch (Exception ex) { Logger.Error("Mở lịch bằng phím L lỗi", ex); MainWindow.Current?.Toast(Loc.T("Không mở được lịch: ") + ex.Message); }
    }

    /// <summary>13.6c, 13.6g: \"Soạn lễ cho ngày này\" ở màn Lịch: đặt ngày lễ (như chọn ở ô Chọn ngày lễ) rồi điền bài đọc đã nhập tay của ngày đó
    /// vào các ô còn trống (Đáp ca, Alleluia...). Ô đã có bài không bị đè.</summary>
    void PickMassDay(DateOnly d)
    {
        MassDay.SelectedDate = d.ToDateTime(TimeOnly.MinValue);
        try
        {
            if (_order.Slots.Any(x => x.Full.Length > 0)) { MainWindow.Current?.Toast("Đang dùng file tổng lễ nên không điền bài đọc"); return; }
            var done = ReadingFill.Fill(_order, d, ReadingStore.Instance, OrderStore.Instance.TextDir);
            if (done.Count > 0)
            {
                OrderChanged();
                MainWindow.Current?.Toast(Loc.T("Đã điền sẵn từ bài đọc của ngày: ") + string.Join(", ", done));
            }
        }
        catch (Exception ex) { Logger.Error("Điền bài đọc vào lễ lỗi", ex); MainWindow.Current?.Toast(Loc.T("Không điền được bài đọc: ") + ex.Message); }
    }

    /// <summary>12.10: chọn ngày lễ thì hiện tên ngày phụng vụ, đặt tên lễ (nếu chưa tự đặt) và lọc đúng mùa.</summary>
    async void OnMassDate(object? s, SelectionChangedEventArgs e)
    {
        try
        {
            string now = MassDay.SelectedDate is { } t ? MassDate.Store(DateOnly.FromDateTime(t)) : "";
            if (now == _order.Date) return;   // do app tự điền lại, không phải người dùng chọn
            var before = MassDate.Parse(_order.Date);
            string name = (OrderName.Text ?? "").Trim();
            bool autoName = name.Length == 0 || name == DefaultOrderName() || (before is { } b && name == MassDate.OrderName(b));
            _order.Date = now;
            var day = MassDate.Parse(now);
            if (day is { } d && autoName) OrderName.Text = MassDate.OrderName(d);
            OrderChanged();
            if (day != null) GuideDialog.Mark(GuideDialog.StepDate);
            if (day is not { } chosen) return;
            string season = LiturgyCalendar.LibrarySeason(LiturgyCalendar.Describe(chosen).Season);
            if (season.Length == 0 || season == _season || !LibraryDb.Instance.List().Any(x => x.Seasons.Contains(season))) return;
            _season = season;
            _autoSeason = "";
            RefreshChips();
            _shown = PageSize;
            await RefreshListAsync();
        }
        catch (Exception ex) { Logger.Error("Chọn ngày lễ lỗi", ex); }
    }

    /// <summary>12.10: ngày lễ đã tới thì ghi các bài trong lễ là "đã hát" ngày đó.</summary>
    void RecordSung()
    {
        try
        {
            if (MassDate.Sung(_order, DateOnly.FromDateTime(DateTime.Today)) is not { } sung) return;
            foreach (var id in sung.Songs)
            {
                try { LibraryDb.Instance.AddSungDate(id, sung.Day); }
                catch (Exception ex) { Logger.Error("Không ghi được ngày hát của bài " + id, ex); }   // bài đã bị bỏ khỏi thư viện
            }
        }
        catch (Exception ex) { Logger.Error("Ghi ngày hát lỗi", ex); }
    }

    /// <summary>12.8: giờ lễ và lời nhắc đi theo thứ tự lễ.</summary>
    async void OnCountdownSetup(object? s, RoutedEventArgs e)
    {
        try
        {
            if (TopOf() is not Window top) return;
            var r = await CountdownDialog.AskAsync(top, _order.CountdownTime, _order.CountdownNote);
            if (r == null) return;
            (_order.CountdownTime, _order.CountdownNote) = (r.Time, r.Note);
            OrderChanged();
        }
        catch (Exception ex) { Logger.Error("Đặt đếm ngược lỗi", ex); }
    }

    void OnAddSlot(object? s, RoutedEventArgs e)
    {
        _order.Slots.Add(new OrderSlot { Part = AddPartBox.SelectedItem as string ?? "Khác" });
        OrderChanged();
    }

    /// <summary>Lọc sẵn theo phần lễ và mùa của ngày lễ để chọn bài cho phần vừa reset.</summary>
    public void FilterFor(string part)
    {
        _part = SampleData.Parts.Contains(part) ? part : "";
        var season = OrderSeason();
        _season = SampleData.Seasons.Contains(season) ? season : "";
        RefreshChips();
        _shown = PageSize;
        _ = RefreshListAsync();
    }

    void OnClearSeason(object? s, RoutedEventArgs e) => ClearFilter(() => _season = "");
    void OnClearPart(object? s, RoutedEventArgs e) => ClearFilter(() => _part = "");

    void ClearFilter(Action clear)
    {
        clear();
        RefreshChips();
        _shown = PageSize;
        _ = RefreshListAsync();
    }

    bool _armReset;

    /// <summary>Reset tất cả: bấm lần 1 hiện cảnh báo đỏ, bấm lần 2 trong 5 giây mới xoá.</summary>
    void OnResetAll(object? s, RoutedEventArgs e)
    {
        if (!_armReset)
        {
            _armReset = true;
            ResetAllBtn.Content = Loc.T("⚠ BẤM LẦN NỮA để xoá hết bài");
            ResetAllBtn.Background = Brushes.Firebrick; ResetAllBtn.Foreground = Brushes.White;
            Avalonia.Threading.DispatcherTimer.RunOnce(() =>
            {
                if (!_armReset) return;
                _armReset = false;
                ResetAllBtn.Content = Loc.T("↻ Reset tất cả");
                ResetAllBtn.ClearValue(BackgroundProperty); ResetAllBtn.ClearValue(ForegroundProperty);
            }, TimeSpan.FromSeconds(5));
            return;
        }
        _armReset = false;
        ResetAllBtn.Content = Loc.T("↻ Reset tất cả");
        ResetAllBtn.ClearValue(BackgroundProperty); ResetAllBtn.ClearValue(ForegroundProperty);
        foreach (var slot in _order.Slots) OrderStore.Assign(slot, 0, "", "");
        OrderChanged();
        MainWindow.Current?.Toast(Loc.T("Đã bỏ hết bài, nhập mới từ đầu"));
    }

    string OrderSeason() => MassDate.Parse(_order.Date) is { } d
        ? LiturgyCalendar.LibrarySeason(LiturgyCalendar.Describe(d).Season)
        : LiturgyCalendar.NextSundaySeason(DateOnly.FromDateTime(DateTime.Today));

    /// <summary>Sửa thứ tự lễ từ màn chiếu rồi lưu bản đang soạn.</summary>
    public void EditOrder(Action<ServiceOrder> change) { change(_order); OrderChanged(); }

    bool PickRandom(OrderSlot slot)
    {
        var used = _order.Slots.Select(x => x.Title).ToHashSet();
        string season = OrderSeason();   // chỉ lấy bài đúng mùa của ngày lễ
        var all = LibraryDb.Instance.List().Where(x => x.Parts.Contains(slot.Part) && x.Seasons.Contains(season) && x.Files.Length > 0).ToList();
        var fresh = all.Where(x => !used.Contains(x.Title)).ToList();
        if (fresh.Count > 0) all = fresh;
        if (all.Count == 0) return false;
        var song = all[Random.Shared.Next(all.Count)];
        OrderStore.Assign(slot, song.Id, song.Title, FileOf(song));
        return true;
    }

    void OnRandomAll(object? s, RoutedEventArgs e)
    {
        if (_order.Slots.Any(x => x.Full.Length > 0)) { MainWindow.Current?.Toast("Đang dùng file tổng lễ nên khoá Ngẫu nhiên"); return; }
        int n = _order.Slots.Count(x => x.Empty && !x.Off && OrderStore.KindOf(x.Part) == OrderStore.KindSong && PickRandom(x));
        if (n > 0) OrderChanged();
        MainWindow.Current?.Toast(n > 0 ? Loc.TF("Đã chọn ngẫu nhiên {0} bài {1}", n, Loc.T(OrderSeason())) : Loc.T("Không có ô trống nào có bài đúng ") + Loc.T(OrderSeason()));
    }

    void OnSaveCurrentTemplate(object? s, RoutedEventArgs e)
    {
        try
        {
            if (_order.Template.Length == 0) { MainWindow.Current?.Toast(Loc.T("Chưa chọn bộ lễ. Hãy gõ tên mới rồi bấm Lưu tên mới")); return; }
            OrderStore.Instance.OverwriteTemplate(_order.Template, _order.Slots.Select(x => x.Part));
            OrderChanged();
            MainWindow.Current?.Toast(Loc.T("Đã lưu vào bộ lễ ") + _order.Template);
        }
        catch (Exception ex) { MainWindow.Current?.Toast(Loc.T("Không lưu được bộ lễ: ") + ex.Message); }
    }

    void OnSaveTemplate(object? s, RoutedEventArgs e)
    {
        try
        {
            string name = (TemplateName.Text ?? "").Trim();
            if (name.Length == 0) { MainWindow.Current?.Toast(Loc.T("Hãy gõ tên bộ lễ vào ô \"Tên bộ lễ mới\" rồi bấm Lưu thành bộ lễ")); return; }
            OrderStore.Instance.SaveTemplate(name, _order.Slots.Select(x => x.Part));
            _order.Template = name;
            TemplateName.Text = "";
            OrderChanged();
            MainWindow.Current?.Toast(Loc.T("Đã lưu bộ lễ ") + name + Loc.T(". Lần sau chỉ cần chọn bộ lễ này là có thứ tự lễ"));
        }
        catch (Exception ex) { MainWindow.Current?.Toast(Loc.T("Không lưu được bộ lễ: ") + ex.Message); }
    }

    /// <summary>12.1c: hộp tạo/sửa cấu trúc. Đang chọn mẫu tự tạo thì sửa chính nó; đang chọn mẫu có sẵn thì lấy các phần của nó làm điểm bắt đầu, phải đặt tên mới.
    /// Lưu xong thì lễ đang soạn đổi sang cấu trúc đó (bài đã chọn được giữ như khi bấm đổi mẫu).</summary>
    async void OnEditStructure(object? s, RoutedEventArgs e)
    {
        try
        {
            if (TopOf() is not Window top) return;
            var all = OrderStore.Instance.Templates();
            var cur = all.FirstOrDefault(t => t.Name == _order.Template);
            bool mine = cur is { BuiltIn: false };
            var parts = cur?.Parts ?? _order.Slots.Select(x => x.Part).ToArray();
            var r = await StructureDialog.AskAsync(top, mine ? cur!.Name : null, mine ? cur!.Name : "", parts, all);
            if (r == null) return;
            OrderStore.Instance.SaveStructure(r.OldName, r.Name, r.Parts);
            var saved = OrderStore.Instance.Templates().First(t => t.Name == r.Name);
            _order = OrderStore.Apply(saved, _order);
            OrderChanged();
            MainWindow.Current?.Toast(Loc.T("Đã lưu cấu trúc ") + r.Name);
        }
        catch (ArgumentException ex) { MainWindow.Current?.Toast(Loc.T("Không lưu được cấu trúc: ") + ex.Message); }
        catch (Exception ex) { Logger.Error("Sửa cấu trúc lỗi", ex); MainWindow.Current?.Toast(Loc.T("Không lưu được cấu trúc: ") + ex.Message); }
    }

    async void OnDeleteTemplate(object? s, RoutedEventArgs e)
    {
        try
        {
            if (MainWindow.Current is not { } w || !await PinDialog.AllowAsync(w, Loc.T("xoá mẫu lễ"))) return;
            if (OrderStore.Instance.DeleteTemplate(_order.Template)) { _order.Template = ""; OrderChanged(); }
        }
        catch (Exception ex) { Logger.Error("Xoá mẫu lỗi", ex); MainWindow.Current?.Toast(Loc.T("Không xoá được mẫu")); }
    }

    void OnBack(object? s, RoutedEventArgs e) => MainWindow.Current?.Navigate("show");

    void OnPasteOpen(object? s, RoutedEventArgs e) => MainWindow.Current?.Navigate("paste");
}
