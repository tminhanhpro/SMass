using System.Text.Json;

namespace TrinhChieu.Services;

/// <summary>Một ô trong thứ tự lễ. Title rỗng = ô trống.</summary>
public sealed class OrderSlot
{
    public string Part { get; set; } = "";
    public long SongId { get; set; }
    public string Title { get; set; } = "";
    public string Path { get; set; } = "";
    [System.Text.Json.Serialization.JsonIgnore] public bool Empty => Title.Length == 0;
}

/// <summary>Thứ tự của một lễ.</summary>
public sealed class ServiceOrder
{
    public string Name { get; set; } = "";
    public string Template { get; set; } = "";
    public List<OrderSlot> Slots { get; set; } = new();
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
    };

    static readonly JsonSerializerOptions Json = new() { WriteIndented = true };
    readonly string _dir;

    public OrderStore(string dir) => _dir = dir;

    public static OrderStore Instance { get; } = new(System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "TrinhChieu", "orders"));

    string TemplateDir => System.IO.Path.Combine(_dir, "mau");
    string Draft => System.IO.Path.Combine(_dir, "dang-soan.json");

    /// <summary>Tên người dùng gõ -> tên file an toàn (Windows).</summary>
    static string Safe(string name)
    {
        var bad = "<>:\"/\\|?*";
        var s = new string(name.Trim().Select(c => c < 32 || bad.Contains(c) ? '-' : c).ToArray()).TrimEnd('.', ' ');
        if (s.Length > 80) s = s[..80].TrimEnd();
        if (s.Length == 0) throw new ArgumentException("Hãy gõ tên");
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
                    l.Add(new OrderTemplate(t.Name, t.Slots.Select(s => s.Part).ToArray(), false));
        return l;
    }

    public void SaveTemplate(string name, IEnumerable<string> parts)
    {
        name = name.Trim();
        if (BuiltIn.Any(t => t.Name.Equals(name, StringComparison.OrdinalIgnoreCase))) throw new ArgumentException("Tên này trùng mẫu có sẵn, hãy đặt tên khác");
        var slots = parts.Select(p => new OrderSlot { Part = p }).ToList();
        if (slots.Count == 0) throw new ArgumentException("Mẫu phải có ít nhất một ô");
        Write(System.IO.Path.Combine(TemplateDir, Safe(name) + ".json"), new ServiceOrder { Name = name, Slots = slots });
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
        var res = new ServiceOrder { Name = old?.Name ?? "", Template = t.Name, Slots = t.Parts.Select(p => new OrderSlot { Part = p }).ToList() };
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
        int i = o.Slots.FindIndex(s => s.Empty && s.Part == filterPart);
        if (i < 0) i = o.Slots.FindIndex(s => s.Empty && songParts.Contains(s.Part));
        if (i < 0) i = o.Slots.FindIndex(s => s.Empty);
        if (i < 0) { o.Slots.Add(new OrderSlot { Part = songParts.FirstOrDefault() ?? "Khác" }); i = o.Slots.Count - 1; }
        Assign(o.Slots[i], songId, title, path);
        return i;
    }

    public static void Assign(OrderSlot slot, long songId, string title, string path) { slot.SongId = songId; slot.Title = title; slot.Path = path; }

    // ---------- Bản đang soạn ----------

    public ServiceOrder Current()
    {
        var d = Read<ServiceOrder>(Draft);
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

    public ServiceOrder? Load(string name) => Read<ServiceOrder>(SavedFile(name)) is { Slots: not null } o ? o : null;

    /// <summary>4.8: lễ được lưu gần nhất.</summary>
    public ServiceOrder? Latest() => Saved().Select(Load).OfType<ServiceOrder>()
        .OrderByDescending(o => File.GetLastWriteTimeUtc(SavedFile(o.Name))).FirstOrDefault();

    public void Delete(string name) { if (Exists(name)) File.Delete(SavedFile(name)); }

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
            check("mẫu lễ: có Chúa nhật, Cưới, An táng; mặc định Chúa nhật 7 ô", st.Templates().Count == 3 && o.Template == "Chúa nhật" && o.Slots.Count == 7);
            int i = Add(o, 1, "Bài A", "a.pptx", "", new[] { "Đáp ca" });
            check("soạn lễ: bài vào đúng ô phần lễ của nó", o.Slots[i].Part == "Đáp ca" && o.Slots[i].Title == "Bài A");
            var w = Apply(st.Templates()[1], o);
            check("đổi mẫu giữ bài đã chọn", w.Slots.Count == 8 && w.Slots.Single(s => s.Title == "Bài A").Part == "Đáp ca");
            st.SaveTemplate("Lễ thiếu nhi", new[] { "Nhập lễ", "Kết lễ" });
            check("mẫu tự tạo được lưu và đọc lại", st.Templates().Any(t => t.Name == "Lễ thiếu nhi" && t.Parts.Length == 2 && !t.BuiltIn));
            var small = Apply(st.Templates()[3], o);
            check("đổi sang mẫu ít ô: bài không bị mất", small.Slots.Count == 3 && small.Slots[2].Title == "Bài A");
            check("không xoá được mẫu có sẵn, xoá được mẫu tự tạo", !st.DeleteTemplate("Chúa nhật") && st.DeleteTemplate("Lễ thiếu nhi") && st.Templates().Count == 3);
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
            st.Delete(w.Name);
            check("xoá lễ đã lưu", st.Saved().Count == 0);
        }
        finally { try { Directory.Delete(dir, true); } catch { /* thư mục tạm */ } }
    }
}
