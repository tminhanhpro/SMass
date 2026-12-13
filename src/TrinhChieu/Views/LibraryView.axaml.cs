using Avalonia;
using Avalonia.Collections;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Shapes;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using TrinhChieu.Controls;
using TrinhChieu.Models;
using TrinhChieu.Services;

namespace TrinhChieu.Views;

public partial class LibraryView : UserControl
{
    string _season = "";   // bộ lọc mùa: rỗng = tất cả (bấm lại nút đang chọn để bỏ lọc)
    string _part = "";     // bộ lọc phần lễ: rỗng = tất cả
    string _autoSeason = "";   // 3.7: mùa tự chọn theo Chúa nhật tới (rỗng nếu thư viện chưa có bài nào thuộc mùa đó)
    readonly Dictionary<string, string> _slots = new();

    public LibraryView()
    {
        InitializeComponent();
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
    }

    // ---------- 3.2: nhập file / thư mục ----------

    bool _importing;

    /// <summary>Nút "Nhập file / thư mục": chọn chọn file hoặc chọn thư mục (nhập cả thư mục con).</summary>
    void OnImportMenu(object? s, RoutedEventArgs e)
    {
        if (_importing) { MainWindow.Current?.Toast("Đang nhập, đợi xong rồi nhập tiếp"); return; }
        var fly = new MenuFlyout();
        var files = new MenuItem { Header = "Chọn file .ppt, .pptx..." };
        files.Click += async (_, _) => await PickFilesAsync();
        var folder = new MenuItem { Header = "Chọn thư mục (nhập cả thư mục con)..." };
        folder.Click += async (_, _) => await PickFolderAsync();
        fly.Items.Add(files);
        fly.Items.Add(folder);
        if (s is Control ctl) fly.ShowAt(ctl);
    }

    async Task PickFilesAsync()
    {
        var top = TopLevel.GetTopLevel(this);
        if (top == null) return;
        var picked = await top.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Chọn file PowerPoint để nhập vào thư viện",
            AllowMultiple = true,
            FileTypeFilter = new[] { new FilePickerFileType("PowerPoint") { Patterns = new[] { "*.pptx", "*.ppt" } } },
        });
        await ImportAsync(picked.Select(f => f.TryGetLocalPath()).OfType<string>().ToList());
    }

    async Task PickFolderAsync()
    {
        var top = TopLevel.GetTopLevel(this);
        if (top == null) return;
        var picked = await top.StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
        {
            Title = "Chọn thư mục chứa các bài",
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
        ShowImportReport("Đang quét file...");
        try
        {
            var scan = await Task.Run(() => ImportScanner.Collect(inputs));
            if (scan.Files.Count == 0)
            {
                ShowImportReport("Không thấy file .ppt hoặc .pptx nào để nhập." + Extra(scan));
                return;
            }
            var progress = new Progress<int>(n => ImportText.Text = $"Đang nhập {n}/{scan.Files.Count} file...");
            var rep = await Task.Run(() => LibraryDb.Instance.ImportFiles(scan.Files, progress));
            string msg = $"Đã nhập {rep.Added} bài mới từ {rep.Found} file.";
            if (rep.Duplicate > 0) msg += $" Bỏ qua {rep.Duplicate} file đã có trong thư viện.";
            if (rep.ContentDuplicates > 0) msg += $" {rep.ContentDuplicates} file có nội dung giống hệt một file khác (vẫn nhập; bấm \"File trùng\" để xem và bỏ bớt).";
            if (rep.Failed > 0) msg += $" {rep.Failed} file bị lỗi (xem nhật ký lỗi).";
            msg += Extra(scan);
            if (rep.AddedTitles.Length > 0)
                msg += "\nBài vừa thêm: " + string.Join(", ", rep.AddedTitles.Take(8)) + (rep.AddedTitles.Length > 8 ? $" và {rep.AddedTitles.Length - 8} bài nữa" : "");
            var installed = InstalledFonts();
            if (installed.Count > 0 && rep.AddedPaths.Length > 0)
            {
                var miss = await Task.Run(() => rep.AddedPaths.Select(pp => FontChecker.Check(pp, installed)).Where(r => r.Checked)
                    .SelectMany(r => r.Missing).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(f => f, StringComparer.OrdinalIgnoreCase).ToList());
                if (miss.Count > 0)
                    msg += $"\nFont chưa cài trên máy: {string.Join(", ", miss.Take(8))}{(miss.Count > 8 ? $" và {miss.Count - 8} font nữa" : "")}. Bấm \"Kiểm tra font\" để xem file nào dùng.";
            }
            msg += $"\nThư viện hiện có {LibraryDb.Instance.Count()} bài. Lời bài hát đang được đọc nền để tìm theo lời; danh sách bài thật hiện ở bước 3.6.";
            ShowImportReport(msg);
            _shown = PageSize;
            await RefreshListAsync();
            _ = IndexTextsAsync();
            if (rep.Added > 0) await OpenTagReviewAsync(true);   // 3.3: gợi ý mùa, phần lễ cho các bài vừa nhập để người dùng xác nhận
        }
        catch (Exception ex)
        {
            Logger.Error("Nhập file/thư mục lỗi", ex);
            ShowImportReport("Không nhập được: " + ex.Message);
        }
        finally { _importing = false; ImportBtn.IsEnabled = true; }
    }

    static string Extra(ImportScanner.Result scan)
    {
        string t = "";
        if (scan.SkippedOther > 0) t += $" Bỏ qua {scan.SkippedOther} file không phải .ppt/.pptx.";
        if (scan.Missing > 0) t += $" {scan.Missing} đường dẫn không còn tồn tại hoặc không đọc được.";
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
        ShowInfo("File trùng nội dung", "Đang so nội dung các file, vài giây...");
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
            InfoIntro.Text = "Không kiểm tra được: " + ex.Message;
            return;
        }
        if (groups.Count == 0) { InfoIntro.Text = "Không có file nào trùng nội dung."; return; }
        InfoIntro.Text = $"{groups.Count} nhóm file có nội dung giống hệt nhau (dù khác tên hoặc khác thư mục). \"Bỏ khỏi thư viện\" chỉ bỏ khỏi danh sách của app, không xoá file trên máy.";
        foreach (var g in groups.Take(200))
        {
            var cap = new TextBlock { Text = $"NỘI DUNG GIỐNG NHAU · {g.Count} FILE · {Mb(g[0].Size)}" };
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
                var rm = new Button { Content = "Bỏ khỏi thư viện" };
                rm.Classes.Add("chip");
                Grid.SetColumn(rm, 1);
                long fid = f.FileId;
                rm.Click += async (_, _) =>
                {
                    rm.IsEnabled = false;
                    try
                    {
                        bool gone = await Task.Run(() => LibraryDb.Instance.RemoveFromLibrary(fid));
                        MainWindow.Current?.Toast(gone ? "Đã bỏ bài này khỏi thư viện (file trên máy vẫn còn)" : "Đã bỏ file này khỏi bài");
                        OnDupOpen(null, new RoutedEventArgs());   // làm mới danh sách
                        _ = RefreshListAsync();
                    }
                    catch (Exception ex) { Logger.Error("Bỏ file khỏi thư viện lỗi", ex); MainWindow.Current?.Toast("Không bỏ được: " + ex.Message); rm.IsEnabled = true; }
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
        if (installed.Count == 0) { MainWindow.Current?.Toast("Không đọc được danh sách font của máy nên chưa kiểm tra được"); return; }
        ShowInfo("Kiểm tra font", "Đang đọc font trong các file của thư viện...");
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
            InfoIntro.Text = "Không kiểm tra được: " + ex.Message;
            return;
        }
        string head = $"Đã kiểm tra {scan.Checked} file .pptx.";
        if (scan.Unchecked > 0) head += $" {scan.Unchecked} file .ppt cũ hoặc file lỗi chưa kiểm tra được.";
        if (scan.Gone > 0) head += $" {scan.Gone} file không còn trên máy.";
        if (scan.ByFont.Count == 0) { InfoIntro.Text = head + " Không thiếu font nào."; return; }
        InfoIntro.Text = head + $" {scan.ByFont.Count} font chưa cài trên máy này: nếu thiếu, chữ trong slide sẽ bị đổi font hoặc vỡ dấu. Cài font rồi bấm \"Kiểm tra font\" lại.";
        foreach (var kv in scan.ByFont.OrderByDescending(k => k.Value.Count))
        {
            var name = new TextBlock { Text = $"{kv.Key}  ·  {kv.Value.Count} file", FontWeight = FontWeight.SemiBold };
            var names = new TextBlock { Text = string.Join(", ", kv.Value.Take(6)) + (kv.Value.Count > 6 ? $" và {kv.Value.Count - 6} file nữa" : ""), TextWrapping = TextWrapping.Wrap };
            names.Classes.Add("muted");
            var stack = new StackPanel { Spacing = 2 };
            stack.Children.Add(name);
            stack.Children.Add(names);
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
            MainWindow.Current?.Toast("Không đọc được thư viện để gợi ý: " + ex.Message);
            return;
        }
        if (groups.Count == 0)
        {
            if (!afterImport) MainWindow.Current?.Toast("Mọi bài đã có mùa hoặc phần lễ");
            return;
        }
        _tagGroups.Clear();
        _tagGroups.AddRange(groups);
        int total = groups.Sum(g => g.Songs.Count);
        int known = groups.Where(g => g.HasSuggestion).Sum(g => g.Songs.Count);
        TagIntro.Text = $"{total} bài chưa có mùa và phần lễ; đoán được {known} bài từ tên file và tên thư mục. Đây chỉ là gợi ý: bỏ chọn nhóm sai hoặc đổi mùa, phần lễ của nhóm, rồi bấm Lưu. Nhóm để \"Bỏ qua\" vẫn chưa phân loại, mở lại bằng nút \"Gợi ý mùa / phần lễ\".";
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
            void SetApplyText() => apply.Content = apply.IsChecked == true ? "✓ Áp dụng" : "Bỏ qua";
            SetApplyText();
            apply.Click += (_, _) =>
            {
                if (apply.IsChecked == true && g.Seasons.Count == 0 && g.Parts.Count == 0)
                {
                    apply.IsChecked = false;
                    MainWindow.Current?.Toast("Chọn mùa hoặc phần lễ cho nhóm này trước");
                }
                g.Apply = apply.IsChecked == true;
                SetApplyText();
            };

            string label = g.HasSuggestion
                ? "Gợi ý: " + string.Join(" · ", g.Seasons.Concat(g.Parts)) + $"  ({g.Songs.Count} bài)"
                : $"Chưa nhận ra mùa hay phần lễ  ({g.Songs.Count} bài)";
            var head = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*") };
            var title = new TextBlock { Text = label, FontWeight = Avalonia.Media.FontWeight.SemiBold, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center, Margin = new Thickness(10, 0, 0, 0), TextWrapping = Avalonia.Media.TextWrapping.Wrap };
            Grid.SetColumn(title, 1);
            head.Children.Add(apply);
            head.Children.Add(title);

            string names = string.Join(", ", g.Songs.Take(6).Select(x => x.Title)) + (g.Songs.Count > 6 ? $" và {g.Songs.Count - 6} bài nữa" : "");
            var namesText = new TextBlock { Text = names, TextWrapping = Avalonia.Media.TextWrapping.Wrap };
            namesText.Classes.Add("muted");

            var stack = new StackPanel { Spacing = 6 };
            stack.Children.Add(head);
            stack.Children.Add(namesText);
            stack.Children.Add(TagChips("MÙA", SampleData.Seasons, g.Seasons, g, apply, SetApplyText));
            stack.Children.Add(TagChips("PHẦN LỄ", SampleData.Parts, g.Parts, g, apply, SetApplyText));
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
            var t = new ToggleButton { Content = it, IsChecked = chosen.Contains(it) };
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
        if (items.Count == 0) { MainWindow.Current?.Toast("Chưa có nhóm nào được chọn để lưu"); return; }
        TagSaveBtn.IsEnabled = false;
        try
        {
            int n = await Task.Run(() => LibraryDb.Instance.ApplyTags(items));
            TagBox.IsVisible = false;
            MainWindow.Current?.Toast($"Đã gán mùa và phần lễ cho {n} bài");
            await RefreshListAsync();
        }
        catch (Exception ex)
        {
            Logger.Error("Lưu mùa và phần lễ lỗi", ex);
            MainWindow.Current?.Toast("Không lưu được: " + ex.Message);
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

    void Rebuild()
    {
        BuildChips(SeasonChips, SampleData.Seasons, _season, v => _season = v);
        BuildChips(PartChips, SampleData.Parts, _part, v => _part = v);
        BuildSlots();
    }

    /// <summary>Nút lọc: bấm để chọn, bấm lại nút đang chọn để bỏ lọc. Mùa và phần lễ lọc cùng lúc (bài phải có cả hai).</summary>
    void BuildChips(WrapPanel panel, string[] items, string current, Action<string> set)
    {
        panel.Children.Clear();
        foreach (var it in items)
        {
            var b = new Button { Content = it };
            b.Classes.Add("chip");
            b.Classes.Set("active", it == current);
            b.Click += async (_, _) =>
            {
                set(it == current ? "" : it);
                Rebuild();
                _shown = PageSize;
                await RefreshListAsync();
            };
            panel.Children.Add(b);
        }
    }

    Border MakeCard(SongCard c, string previewText, double previewSize = 64)
    {
        var preview = new Button();
        preview.Classes.Add("chip");
        preview.Content = "Xem trước";
        preview.Click += (_, _) => MainWindow.Current?.Toast($"Xem trước {c.Title}: sẽ làm cùng soạn lễ (bước 4.2)");
        var add = new Button();
        add.Classes.Add("chip");
        add.Content = "+ Vào lễ";
        add.Click += (_, _) => AddToOrder(c);
        var buttons = new WrapPanel();
        buttons.Children.Add(preview);
        buttons.Children.Add(add);

        var title = new TextBlock { Text = c.Title.ToUpperInvariant(), Margin = new Thickness(0, 4, 0, 0), TextTrimming = TextTrimming.CharacterEllipsis };
        title.Classes.Add("caps");
        var info = new TextBlock { Text = $"{c.FirstLine} · {c.Part}\nHát gần nhất: {c.LastSung}", TextWrapping = TextWrapping.Wrap };
        info.Classes.Add("muted");

        var stack = new StackPanel { Spacing = 6 };
        stack.Children.Add(new SlidePreview { Text = previewText, TextSize = previewSize });
        stack.Children.Add(title);
        stack.Children.Add(info);
        stack.Children.Add(buttons);

        var card = new Border { Margin = new Thickness(0, 0, 10, 10), Child = stack };
        card.Classes.Add("panel");
        return card;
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
            if (season.Length > 0) filters.Add(season);
            if (part.Length > 0) filters.Add(part);
            string head = hasQuery ? $"{_filtered.Count} bài khớp \"{q.Trim()}\" (tên bài xếp trước, rồi tới lời bài)" : $"{_filtered.Count} bài";
            if (filters.Count > 0) head += " · lọc: " + string.Join(", ", filters);
            head += ".";
            if (_autoSeason.Length > 0 && season == _autoSeason)
                head += $" Mùa được chọn sẵn theo Chúa nhật tới ({LiturgyCalendar.Describe(LiturgyCalendar.NextSunday(DateOnly.FromDateTime(DateTime.Today))).Label}); bấm lại nút mùa để bỏ lọc.";
            if (res.Hidden > 0) head += $" {res.Hidden} bài chưa có mùa hoặc phần lễ nên không hiện khi lọc (bấm \"Gợi ý mùa / phần lễ\" để phân loại).";
            if (_indexNote.Length > 0) head += " " + _indexNote;

            if (res.LibraryCount == 0)
                EmptyHint.Text = "Thư viện đang trống. Bấm \"Nhập file / thư mục\" hoặc kéo thả file .pptx, thư mục chứa bài hát vào cửa sổ này.";
            else if (_filtered.Count == 0)
                EmptyHint.Text = hasQuery || filters.Count > 0 ? "Không có bài nào khớp. Thử gõ ít chữ hơn hoặc bấm lại nút đang chọn để bỏ lọc." : "";
            else EmptyHint.Text = "";
            EmptyHint.IsVisible = EmptyHint.Text.Length > 0;
            ShowSearchStatus(res.LibraryCount == 0 ? _indexNote : head);
        }
        catch (Exception ex)
        {
            Logger.Error("Nạp danh sách bài lỗi", ex);
            if (gen == _searchGen) ShowSearchStatus("Không nạp được danh sách bài: " + ex.Message);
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
            string parts = s.Parts.Length > 0 ? string.Join(", ", s.Parts) : "chưa có phần lễ";
            if (s.Seasons.Length > 0) parts += " · " + string.Join(", ", s.Seasons);
            string line = i.Snippet.Length == 0 ? "chưa đọc được lời" : i.Snippet.Length > 60 ? i.Snippet[..60] + "…" : i.Snippet;
            return MakeCard(new SongCard(s.Title, line, parts, s.LastSung?.ToString("dd/MM/yyyy") ?? "chưa có"), i.Preview, 40);
        }).ToList();
        int left = _filtered.Count - _shown;
        MoreBtn.IsVisible = left > 0;
        if (left > 0) MoreBtn.Content = $"Hiện thêm {Math.Min(PageSize, left)} bài (còn {left})";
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
                if (p.Total > 0 && p.Done < p.Total) ShowSearchStatus($"Đang đọc lời bài hát {p.Done}/{p.Total} file... (tìm theo tên dùng được ngay)");
            });
            var rep = await Task.Run(() => LibraryDb.Instance.IndexTexts(progress));
            if (rep.Done > 0)
            {
                _indexNote = $"Đã đọc lời {rep.Lyrics} file.";
                if (rep.OldPpt > 0) _indexNote += $" {rep.OldPpt} file .ppt cũ chưa đọc được lời (chỉ tìm theo tên).";
                if (rep.Failed > 0) _indexNote += $" {rep.Failed} file không đọc được.";
                Logger.Info("Đọc lời: " + _indexNote);
            }
            await RefreshListAsync();
        }
        catch (Exception ex) { Logger.Error("Đọc lời bài hát lỗi", ex); }
        finally { _indexing = false; }
    }

    void AddToOrder(SongCard c)
    {
        string slot = SampleData.Order.Contains(_part) ? _part
            : SampleData.Order.FirstOrDefault(o => !_slots.ContainsKey(o)) ?? SampleData.Order[0];
        _slots[slot] = c.Title;
        BuildSlots();
    }

    void BuildSlots()
    {
        Slots.Children.Clear();
        foreach (var part in SampleData.Order)
        {
            var name = new TextBlock { Text = part.ToUpperInvariant() };
            name.Classes.Add("caps");
            var content = new TextBlock { Text = _slots.TryGetValue(part, out var s) ? s : "Kéo bài vào đây" };
            if (!_slots.ContainsKey(part)) content.Classes.Add("muted");

            var dashed = new Rectangle
            {
                StrokeThickness = 1,
                StrokeDashArray = new AvaloniaList<double> { 4, 3 },
                RadiusX = 8,
                RadiusY = 8,
                IsHitTestVisible = false,
            };
            dashed.Bind(Shape.StrokeProperty, this.GetResourceObservable("MutedBrush"));

            var inner = new StackPanel { Margin = new Thickness(10, 7), Spacing = 1 };
            inner.Children.Add(name);
            inner.Children.Add(content);
            var g = new Grid();
            g.Children.Add(dashed);
            g.Children.Add(inner);
            Slots.Children.Add(g);
        }
    }

    void OnBack(object? s, RoutedEventArgs e) => MainWindow.Current?.Navigate("show");

    void OnStub(object? s, RoutedEventArgs e)
    {
        if (s is Button b) MainWindow.Current?.Toast($"{b.Content}: sẽ làm ở {b.Tag}");
    }
}
