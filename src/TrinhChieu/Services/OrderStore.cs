using System.Text.Json;
using TrinhChieu.Models;

namespace TrinhChieu.Services;

/// <summary>Một ô trong thứ tự lễ. Title rỗng = ô trống.</summary>
public sealed class OrderSlot
{
    public string Part { get; set; } = "";
    public long SongId { get; set; }
    public string Title { get; set; } = "";
    public string Path { get; set; } = "";
    public string Full { get; set; } = "";   // file tổng lễ mà phần này được tách từ đó
    public string Cut { get; set; } = "";    // bản tách riêng, để trở lại sau khi thay file
    public bool Off { get; set; }   // 12.1: phần đang tắt thì không đưa lên màn chiếu
    [System.Text.Json.Serialization.JsonIgnore] public bool Empty => Title.Length == 0;
}

/// <summary>Thứ tự của một lễ.</summary>
public sealed class ServiceOrder
{
    public string Name { get; set; } = "";
    public string Template { get; set; } = "";
    public List<OrderSlot> Slots { get; set; } = new();
    public string Date { get; set; } = "";   // 12.10: ngày lễ "yyyy-MM-dd", rỗng = chưa chọn
    public string CountdownTime { get; set; } = "";   // 12.8: "HH:mm", rỗng = không đếm ngược
    public string CountdownNote { get; set; } = "";
}

/// <summary>Mẫu lễ: danh sách tên các ô.</summary>
public sealed record OrderTemplate(string Name, string[] Parts, bool BuiltIn);

/// <summary>Giai đoạn 4: mẫu lễ và thứ tự lễ, lưu trong %AppData%\TrinhChieu\orders (mau = mẫu tự tạo, dang-soan.json = bản đang soạn).
/// Cả thư mục nằm trong gói sao lưu.</summary>
public sealed class OrderStore
{
    public static readonly OrderTemplate[] BuiltIn =
    {
        new("Chúa nhật", new[] { "Nhập lễ", "Bộ lễ", "Đáp ca", "Alleluia", "Dâng lễ", "Hiệp lễ", "Kết lễ" }, true),
        new("Lễ cưới", new[] { "Nhập lễ", "Bộ lễ", "Đáp ca", "Alleluia", "Lễ cưới", "Dâng lễ", "Hiệp lễ", "Kết lễ" }, true),
        new("An táng", new[] { "An táng", "Bộ lễ", "Đáp ca", "Alleluia", "Dâng lễ", "Hiệp lễ", "An táng" }, true),
        // 12.1b: ba cấu trúc theo kế hoạch 12.1 (danh sách phần là đề xuất, chủ dự án duyệt lại).
        // "Đếm ngược" không phải một ô: dùng nút Đếm ngược ở đầu lễ (12.8) nên không đưa vào danh sách.
        new("Lễ ngày thường", new[] { "Kinh trước lễ", "Nhập lễ", "Thương xót", "Đáp ca", "Alleluia", "Lời nguyện tín hữu", "Dâng lễ", "Thánh thánh", "Chiên Thiên Chúa", "Hiệp lễ", "Thông báo", "Kết lễ" }, true),
        new("CN / Lễ trọng", new[] { "Màn hình chính", "Kinh trước lễ", "Nhập lễ", "Thương xót", "Vinh danh", "Đáp ca", "Alleluia", "Tin kính", "Lời nguyện tín hữu", "Dâng lễ", "Thánh thánh", "Chiên Thiên Chúa", "Hiệp lễ", "Thông báo", "Kết lễ", "Kinh sau lễ" }, true),
        new("Chầu Thánh Thể", new[] { "Hát mở đầu", "Kinh dâng chầu", "Lời Chúa", "Suy niệm", "Hát thờ lạy", "Kinh nguyện", "Cầu nguyện chung", "Hát Đấng Cực Trọng", "Phép lành Thánh Thể", "Hát kết thúc", "Thông báo" }, true),
    };

    /// <summary>12.1b: loại của một phần lễ. Bài hát lấy từ thư viện bài; Kinh/chữ là chữ (thư viện Kinh, soạn chữ); Màn hình là trang chữ to.</summary>
    public const string KindSong = "Bài hát", KindText = "Kinh / chữ", KindScreen = "Màn hình";

    static readonly HashSet<string> TextParts = new(StringComparer.OrdinalIgnoreCase)
    {
        "Kinh trước lễ", "Kinh sau lễ", "Đáp ca", "Alleluia", "Tin kính", "Lời nguyện tín hữu", "Thông báo", "Kinh đọc",
        "Kinh dâng chầu", "Lời Chúa", "Suy niệm", "Kinh nguyện", "Cầu nguyện chung", "Phép lành Thánh Thể",
    };

    /// <summary>Loại của phần lễ theo tên; tên lạ (người dùng tự đặt) coi là bài hát.</summary>
    public static string KindOf(string part) =>
        part.Equals("Màn hình chính", StringComparison.OrdinalIgnoreCase) || part.Equals("Đếm ngược", StringComparison.OrdinalIgnoreCase) ? KindScreen
        : TextParts.Contains(part) ? KindText : KindSong;

    /// <summary>Mọi tên phần lễ có sẵn để chọn khi "+ Thêm ô": tên của thư viện (3.6) rồi tên các cấu trúc có sẵn, không trùng.</summary>
    public static IReadOnlyList<string> KnownParts() =>
        SampleData.Parts.Concat(BuiltIn.SelectMany(t => t.Parts)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();

    static readonly JsonSerializerOptions Json = new() { WriteIndented = true };
    readonly string _dir;

    public OrderStore(string dir) => _dir = dir;

    public static OrderStore Instance { get; } = new(System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "TrinhChieu", "orders"));

    string TemplateDir => System.IO.Path.Combine(_dir, "mau");
    string Draft => System.IO.Path.Combine(_dir, "dang-soan.json");

    /// <summary>12.6: nơi ghi các file .pptx từ chữ soạn thẳng vào lễ.</summary>
    public string TextDir => System.IO.Path.Combine(_dir, "chu");

    /// <summary>Khôi phục sang máy khác: đường dẫn file soạn chữ còn trỏ về máy cũ thì đổi về thư mục orders\chu của máy này.</summary>
    ServiceOrder? Localize(ServiceOrder? o)
    {
        foreach (var s in o?.Slots ?? new())
        {
            if (s.Cut.Length > 0 && !File.Exists(s.Cut))
            {
                string moved = System.IO.Path.Combine(TextDir, s.Cut.Split('/', '\\')[^1]);
                if (File.Exists(moved)) { if (s.Path == s.Cut) s.Path = moved; s.Cut = moved; }
            }
            if (s.Path.Length == 0 || File.Exists(s.Path)) continue;
            var p = s.Path.Split('/', '\\');
            if (p.Length >= 3 && p[^2] == "chu" && p[^3] == "orders" && File.Exists(System.IO.Path.Combine(TextDir, p[^1])))
                s.Path = System.IO.Path.Combine(TextDir, p[^1]);
        }
        return o;
    }

    /// <summary>Tên người dùng gõ -> tên file an toàn (Windows).</summary>
    static string Safe(string name)
    {
        var bad = "<>:\"/\\|?*";
        var s = new string(name.Trim().Select(c => c < 32 || bad.Contains(c) ? '-' : c).ToArray()).TrimEnd('.', ' ');
        if (s.Length > 80) s = s[..80].TrimEnd();
        if (s.Length == 0) throw new ArgumentException(Loc.T("Hãy gõ tên"));
        return s;
    }

    static void Write(string file, object value)
    {
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(file)!);
        File.WriteAllText(file + ".tmp", JsonSerializer.Serialize(value, Json));
        File.Move(file + ".tmp", file, true);
    }

    static T? Read<T>(string file) where T : class
    {
        try { return File.Exists(file) ? JsonSerializer.Deserialize<T>(File.ReadAllText(file)) : null; }
        catch (Exception ex) { Logger.Error("Không đọc được " + file, ex); return null; }
    }

    // ---------- Mẫu ----------

    public IReadOnlyList<OrderTemplate> Templates()
    {
        var l = BuiltIn.ToList();
        if (Directory.Exists(TemplateDir))
            foreach (var f in Directory.GetFiles(TemplateDir, "*.json").OrderBy(x => x, StringComparer.CurrentCultureIgnoreCase))
                if (Read<ServiceOrder>(f) is { Name.Length: > 0, Slots.Count: > 0 } t)
                    {
                    var parts = t.Slots.Select(s => s.Part).ToArray();
                    int k = l.FindIndex(x => x.BuiltIn && x.Name.Equals(t.Name, StringComparison.OrdinalIgnoreCase));
                    if (k >= 0) l[k] = l[k] with { Parts = parts };   // bộ lễ có sẵn đã được người dùng sửa
                    else l.Add(new OrderTemplate(t.Name, parts, false));
                }
        return l;
    }

    public void SaveTemplate(string name, IEnumerable<string> parts)
    {
        name = name.Trim();
        if (BuiltIn.Any(t => t.Name.Equals(name, StringComparison.OrdinalIgnoreCase))) throw new ArgumentException(Loc.T("Tên này trùng mẫu có sẵn, hãy đặt tên khác"));
        var slots = parts.Select(p => new OrderSlot { Part = p }).ToList();
        if (slots.Count == 0) throw new ArgumentException(Loc.T("Mẫu phải có ít nhất một ô"));
        Write(System.IO.Path.Combine(TemplateDir, Safe(name) + ".json"), new ServiceOrder { Name = name, Slots = slots });
    }

    public void OverwriteTemplate(string name, IEnumerable<string> parts) =>
        Write(System.IO.Path.Combine(TemplateDir, Safe(name) + ".json"), new ServiceOrder { Name = name, Slots = CleanParts(parts).Select(p => new OrderSlot { Part = p }).ToList() });

    public const int MaxParts = 40, MaxPartName = 40;

    /// <summary>12.1c: làm sạch danh sách phần của một cấu trúc: bỏ khoảng trắng thừa, bỏ tên rỗng; báo lỗi tiếng Việt nếu trống, quá dài hoặc quá nhiều phần.</summary>
    public static List<string> CleanParts(IEnumerable<string> parts)
    {
        var l = parts.Select(p => string.Join(" ", (p ?? "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))).Where(p => p.Length > 0).ToList();
        if (l.Count == 0) throw new ArgumentException(Loc.T("Cấu trúc phải có ít nhất một phần"));
        if (l.Count > MaxParts) throw new ArgumentException(Loc.TF("Tối đa {0} phần", MaxParts));
        var long1 = l.FirstOrDefault(p => p.Length > MaxPartName);
        if (long1 != null) throw new ArgumentException(Loc.TF("Tên phần quá dài (tối đa {0} ký tự): {1}…", MaxPartName, long1[..20]));
        return l;
    }

    /// <summary>12.1c: lưu cấu trúc tự tạo; oldName khác tên mới (đổi tên) thì xoá bản cũ sau khi lưu bản mới thành công. Không đụng mẫu có sẵn.</summary>
    public void SaveStructure(string? oldName, string name, IEnumerable<string> parts)
    {
        name = name.Trim();
        if (name.Length == 0) throw new ArgumentException(Loc.T("Hãy gõ tên cấu trúc"));
        SaveTemplate(name, CleanParts(parts));
        if (!string.IsNullOrWhiteSpace(oldName) && !oldName.Trim().Equals(name, StringComparison.OrdinalIgnoreCase)) DeleteTemplate(oldName.Trim());
    }

    public bool DeleteTemplate(string name)
    {
        if (BuiltIn.Any(t => t.Name.Equals(name, StringComparison.OrdinalIgnoreCase))) return false;
        string f = System.IO.Path.Combine(TemplateDir, Safe(name) + ".json");
        if (!File.Exists(f)) return false;
        File.Delete(f);
        return true;
    }

    /// <summary>Đổi sang mẫu khác: bài đã chọn được giữ ở ô cùng tên; bài không còn ô thì thêm ở cuối để không mất.</summary>
    public static ServiceOrder Apply(OrderTemplate t, ServiceOrder? old)
    {
        var res = new ServiceOrder { Name = old?.Name ?? "", Date = old?.Date ?? "", CountdownTime = old?.CountdownTime ?? "", CountdownNote = old?.CountdownNote ?? "", Template = t.Name, Slots = t.Parts.Select(p => new OrderSlot { Part = p }).ToList() };
        foreach (var s in old?.Slots.Where(x => !x.Empty) ?? Enumerable.Empty<OrderSlot>())
        {
            int i = res.Slots.FindIndex(x => x.Empty && x.Part == s.Part);
            if (i >= 0) res.Slots[i] = s; else res.Slots.Add(s);
        }
        return res;
    }

    /// <summary>"+ Vào lễ": ô trống đúng phần lễ đang lọc, rồi ô trống đúng phần lễ của bài, rồi ô trống đầu tiên; hết ô thì thêm ô mới.</summary>
    public static int Add(ServiceOrder o, long songId, string title, string path, string filterPart, IReadOnlyList<string> songParts)
    {
        int i = o.Slots.FindIndex(s => s.Empty && !s.Off && s.Part == filterPart);
        if (i < 0) i = o.Slots.FindIndex(s => s.Empty && !s.Off && songParts.Contains(s.Part));
        if (i < 0) i = o.Slots.FindIndex(s => s.Empty && !s.Off);
        if (i < 0) { o.Slots.Add(new OrderSlot { Part = songParts.FirstOrDefault() ?? "Khác" }); i = o.Slots.Count - 1; }
        Assign(o.Slots[i], songId, title, path);
        return i;
    }

    /// <summary>Ô mà "+ Vào lễ" sẽ tự chọn (cùng thứ tự ưu tiên như Add); -1 nếu không còn ô trống phù hợp. Dùng để đánh dấu gợi ý khi hỏi người dùng chọn ô.</summary>
    public static int SuggestSlot(ServiceOrder o, string filterPart, IReadOnlyList<string> songParts)
    {
        int i = o.Slots.FindIndex(s => s.Empty && !s.Off && s.Part == filterPart);
        if (i < 0) i = o.Slots.FindIndex(s => s.Empty && !s.Off && songParts.Contains(s.Part));
        if (i < 0) i = o.Slots.FindIndex(s => s.Empty && !s.Off);
        return i;
    }

    public static void Assign(OrderSlot slot, long songId, string title, string path) { slot.SongId = songId; slot.Title = title; slot.Path = path; if (title.Length > 0) slot.Off = false; else slot.Full = slot.Cut = ""; }

    /// <summary>12.1: thứ tự lễ đưa lên màn chiếu, bỏ các phần đang tắt. Không đổi bản đang soạn.</summary>
    public static ServiceOrder Active(ServiceOrder o) =>
        new() { Name = o.Name, Template = o.Template, Date = o.Date, CountdownTime = o.CountdownTime, CountdownNote = o.CountdownNote, Slots = o.Slots.Where(s => !s.Off).ToList() };

    // ---------- Bản đang soạn ----------

    public ServiceOrder Current()
    {
        var d = Localize(Read<ServiceOrder>(Draft));
        return d is { Slots.Count: > 0 } ? d : Apply(BuiltIn[0], null);
    }

    public void SaveCurrent(ServiceOrder o)
    {
        try { Write(Draft, o); }
        catch (Exception ex) { Logger.Error("Không lưu được bản đang soạn", ex); }
    }

    // ---------- 4.2: đổi thứ tự, lưu và mở lại ----------

    public static void Move(ServiceOrder o, int from, int to)
    {
        if (from < 0 || from >= o.Slots.Count) return;
        var s = o.Slots[from];
        o.Slots.RemoveAt(from);
        o.Slots.Insert(Math.Clamp(to, 0, o.Slots.Count), s);
    }

    string SavedDir => System.IO.Path.Combine(_dir, "le");
    string SavedFile(string name) => System.IO.Path.Combine(SavedDir, Safe(name) + ".json");

    public bool Exists(string name) => File.Exists(SavedFile(name));

    public void Save(ServiceOrder o) => Write(SavedFile(o.Name), o);

    /// <summary>Tên các lễ đã lưu, mới sửa đứng đầu.</summary>
    public IReadOnlyList<string> Saved() => !Directory.Exists(SavedDir) ? Array.Empty<string>()
        : new DirectoryInfo(SavedDir).GetFiles("*.json").OrderByDescending(f => f.LastWriteTimeUtc).Select(f => System.IO.Path.GetFileNameWithoutExtension(f.Name)).ToList();

    public ServiceOrder? Load(string name) => Read<ServiceOrder>(SavedFile(name)) is { Slots: not null } o ? Localize(o) : null;

    /// <summary>4.8: lễ được lưu gần nhất.</summary>
    public ServiceOrder? Latest() => Saved().Select(Load).OfType<ServiceOrder>()
        .OrderByDescending(o => File.GetLastWriteTimeUtc(SavedFile(o.Name))).FirstOrDefault();

    public void Delete(string name) { if (Exists(name)) File.Delete(SavedFile(name)); }

    /// <summary>12.14: lễ đang soạn có gì chưa lưu không. Lễ mới chưa có bài nào thì coi như không.</summary>
    public bool Unsaved(ServiceOrder o)
    {
        try
        {
            var saved = o.Name.Length > 0 ? Load(o.Name) : null;
            if (saved == null) return o.Slots.Any(s => !s.Empty);
            return JsonSerializer.Serialize(saved.Slots) != JsonSerializer.Serialize(o.Slots)
                || saved.Date != o.Date || saved.CountdownTime != o.CountdownTime || saved.CountdownNote != o.CountdownNote;
        }
        catch (Exception ex) { Logger.Error("Không so được lễ đang soạn với bản đã lưu", ex); return true; }
    }

    /// <summary>Khôi phục sang máy khác (3.9b): đổi đường dẫn file trong mọi thứ tự lễ dưới thư mục dir.</summary>
    public static void RemapPaths(string dir, IReadOnlyDictionary<string, string> map)
    {
        if (!Directory.Exists(dir)) return;
        var lookup = new Dictionary<string, string>(map, StringComparer.OrdinalIgnoreCase);
        foreach (var f in Directory.GetFiles(dir, "*.json", SearchOption.AllDirectories))
        {
            var o = Read<ServiceOrder>(f);
            if (o?.Slots == null) continue;
            bool changed = false;
            foreach (var s in o.Slots)
                if (lookup.TryGetValue(s.Path, out var to)) { s.Path = to; changed = true; }
            if (changed) Write(f, o);
        }
    }

    public static void SelfTest(Action<string, bool> check)
    {
        string dir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "SMass", "ordertest-" + Guid.NewGuid().ToString("N"));
        try
        {
            var st = new OrderStore(dir);
            var o = st.Current();
            check("mẫu lễ: có Chúa nhật, Cưới, An táng và 3 cấu trúc 12.1b; mặc định Chúa nhật 7 ô", st.Templates().Count == 6 && o.Template == "Chúa nhật" && o.Slots.Count == 7);
            var cn = BuiltIn.Single(t => t.Name == "CN / Lễ trọng"); var chau = BuiltIn.Single(t => t.Name == "Chầu Thánh Thể"); var thuong = BuiltIn.Single(t => t.Name == "Lễ ngày thường");
            check("cấu trúc có sẵn: CN/Lễ trọng 16 phần, Chầu 11 phần, Lễ ngày thường 12 phần; tên phần không trùng trong một cấu trúc",
                cn.Parts.Length == 16 && chau.Parts.Length == 11 && thuong.Parts.Length == 12
                && BuiltIn.All(t => t.Parts.Distinct().Count() == t.Parts.Length || t.Name is "An táng"));
            check("loại phần: Đáp ca, Tin kính là Kinh/chữ; Màn hình chính là Màn hình; Nhập lễ, Hát thờ lạy, tên lạ là Bài hát",
                KindOf("Đáp ca") == KindText && KindOf("Tin kính") == KindText && KindOf("Màn hình chính") == KindScreen
                && KindOf("Nhập lễ") == KindSong && KindOf("Hát thờ lạy") == KindSong && KindOf("Phần tự đặt") == KindSong);
            check("danh sách phần để thêm ô: có tên của thư viện lẫn của cấu trúc mới, không trùng",
                KnownParts().Contains("Nhập lễ") && KnownParts().Contains("Tin kính") && KnownParts().Contains("Hát Đấng Cực Trọng")
                && KnownParts().Count == KnownParts().Distinct(StringComparer.OrdinalIgnoreCase).Count());
            int i = Add(o, 1, "Bài A", "a.pptx", "", new[] { "Đáp ca" });
            check("soạn lễ: bài vào đúng ô phần lễ của nó", o.Slots[i].Part == "Đáp ca" && o.Slots[i].Title == "Bài A");
            var w = Apply(st.Templates()[1], o);
            check("đổi mẫu giữ bài đã chọn", w.Slots.Count == 8 && w.Slots.Single(s => s.Title == "Bài A").Part == "Đáp ca");
            st.SaveTemplate("Lễ thiếu nhi", new[] { "Nhập lễ", "Kết lễ" });
            check("mẫu tự tạo được lưu và đọc lại", st.Templates().Any(t => t.Name == "Lễ thiếu nhi" && t.Parts.Length == 2 && !t.BuiltIn));
            var small = Apply(st.Templates().Single(t => t.Name == "Lễ thiếu nhi"), o);
            check("đổi sang mẫu ít ô: bài không bị mất", small.Slots.Count == 3 && small.Slots[2].Title == "Bài A");
            check("không xoá được mẫu có sẵn, xoá được mẫu tự tạo", !st.DeleteTemplate("Chúa nhật") && st.DeleteTemplate("Lễ thiếu nhi") && st.Templates().Count == 6);
            var off = Apply(BuiltIn[0], null);
            off.Slots[0].Off = true;
            Add(off, 2, "Bài B", "b.pptx", "", Array.Empty<string>());
            check("phần đang tắt không nhận bài tự thêm, không lên màn chiếu", off.Slots[0].Empty && off.Slots[1].Title == "Bài B"
                && Active(off).Slots.Count == 6 && off.Slots.Count == 7);
            Assign(off.Slots[0], 3, "Bài C", "c.pptx");
            check("thả bài vào phần đang tắt thì phần đó bật lại", !off.Slots[0].Off);
            st.SaveCurrent(w);
            check("bản đang soạn còn nguyên khi mở lại", new OrderStore(dir).Current().Slots.Any(s => s.Title == "Bài A" && s.Path == "a.pptx"));
            var parts = w.Slots.Select(x => x.Part).ToList();
            Move(w, 0, 2); Move(w, 2, 0); Move(w, 0, 99); Move(w, -1, 0);
            check("đổi thứ tự ô", w.Slots[^1].Part == parts[0] && w.Slots.Count == parts.Count && w.Slots[0].Part == parts[1]);
            w.Name = "Chúa nhật 20/12: III?";
            st.Save(w);
            var back = st.Load(w.Name);
            check("lưu lễ và mở lại đúng thứ tự (tên có ký tự lạ vẫn lưu được)", st.Exists(w.Name) && st.Saved().Count == 1 && back != null
                && back.Name == w.Name && back.Slots.Select(x => x.Part + x.Title).SequenceEqual(w.Slots.Select(x => x.Part + x.Title)));
            RemapPaths(dir, new Dictionary<string, string> { ["A.PPTX"] = "moi.pptx" });
            check("đổi đường dẫn file trong lễ đã lưu khi khôi phục", st.Load(w.Name)!.Slots.Any(s => s.Path == "moi.pptx"));
            back = st.Load(w.Name);   // đọc lại vì bước trên đã đổi đường dẫn trong file
            bool clean = !st.Unsaved(back!);
            back!.Slots[0].Off = !back.Slots[0].Off;
            check("lễ vừa lưu không báo chưa lưu; sửa một phần thì báo", clean && st.Unsaved(back)
                && !st.Unsaved(Apply(BuiltIn[0], null)));
            back.Slots[0].Off = !back.Slots[0].Off;
            back.CountdownTime = "17:30";
            check("giờ đếm ngược được coi là thay đổi và đi theo lễ", st.Unsaved(back)
                && Active(back).CountdownTime == "17:30" && Apply(BuiltIn[0], back).CountdownTime == "17:30");
            var cl = CleanParts(new[] { "  Nhập   lễ ", "", "Kinh  trước lễ" });
            bool badEmpty = false, badLong = false, badMany = false;
            try { CleanParts(new[] { " ", "" }); } catch (ArgumentException) { badEmpty = true; }
            try { CleanParts(new[] { new string('a', 41) }); } catch (ArgumentException) { badLong = true; }
            try { CleanParts(Enumerable.Repeat("x", 41)); } catch (ArgumentException) { badMany = true; }
            check("cấu trúc: làm sạch tên phần (bỏ trống, gộp khoảng trắng), từ chối rỗng, quá dài, quá nhiều phần",
                cl.SequenceEqual(new[] { "Nhập lễ", "Kinh trước lễ" }) && badEmpty && badLong && badMany);
            st.SaveStructure(null, "Lễ giáo xứ", new[] { "Nhập lễ", "Tin kính" });
            st.SaveStructure("Lễ giáo xứ", "Lễ giáo xứ A", new[] { "Nhập lễ", "Tin kính", "Kết lễ" });
            var tl = st.Templates();
            check("cấu trúc: lưu rồi đổi tên thì chỉ còn tên mới, có 3 phần đúng thứ tự",
                !tl.Any(t => t.Name == "Lễ giáo xứ") && tl.Single(t => t.Name == "Lễ giáo xứ A").Parts.SequenceEqual(new[] { "Nhập lễ", "Tin kính", "Kết lễ" }));
            st.SaveStructure("Lễ giáo xứ A", "Lễ giáo xứ A", new[] { "Nhập lễ" });
            bool dupBuiltIn = false;
            try { st.SaveStructure(null, "chúa nhật", new[] { "Nhập lễ" }); } catch (ArgumentException) { dupBuiltIn = true; }
            check("cấu trúc: sửa giữ nguyên tên thì ghi đè (không nhân đôi); tên trùng mẫu có sẵn bị từ chối",
                st.Templates().Count(t => t.Name == "Lễ giáo xứ A") == 1 && st.Templates().Single(t => t.Name == "Lễ giáo xứ A").Parts.Length == 1 && dupBuiltIn && st.Templates().Count == 7);
            st.DeleteTemplate("Lễ giáo xứ A");
            Countdown.SelfTest(check);
            MassDate.SelfTest(check);
            st.Delete(w.Name);
            var src = new TextSlides.Source("Thông báo", "", "Họp giáo lý viên\nsau lễ\n\nXin giữ trật tự");
            var made = LyricSplitter.Split(src.Text, LyricSplitter.Templates[4]).Slides;
            string deck = TextSlides.Create(st.TextDir, src, made);
            check("soạn chữ vào lễ: ghi được file .pptx và đọc lại chữ gốc", made.Count == 2 && File.Exists(deck)
                && TextSlides.Read(deck) == src && TextSlides.NameOf(src) == "Họp giáo lý viên" && !TextSlides.EditedSince(deck));
            var screen = TextSlides.Split("Thánh lễ\nGiáo xứ A\n1\n2\n3\n4\n5\n6\n7\n8\n\nChúa nhật", TextSlides.Screen, "");
            check("màn hình chính: mỗi đoạn đúng một slide chữ to", screen.Count == 2 && screen.All(x => x.Label == "Tựa bài")
                && TextSlides.TemplateFor(TextSlides.Screen) == TextSlides.Screen && TextSlides.TemplateFor("Nhập lễ") == "Bài hát");
            var far = Apply(BuiltIn[0], null);
            Assign(far.Slots[0], 0, "Họp", "C:\\Users\\may-cu\\AppData\\Roaming\\TrinhChieu\\orders\\chu\\" + System.IO.Path.GetFileName(deck));
            st.SaveCurrent(far);
            check("sang máy khác: file soạn chữ được tìm lại đúng chỗ", st.Current().Slots[0].Path == deck);
            check("xoá lễ đã lưu", st.Saved().Count == 0);
        }
        finally { try { Directory.Delete(dir, true); } catch { /* thư mục tạm */ } }
    }
}
