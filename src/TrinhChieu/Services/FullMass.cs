using System.Text.Json;

namespace TrinhChieu.Services;

/// <summary>File tổng lễ (một file từ nhập lễ tới kết lễ): mốc bắt đầu từng phần theo SlideID. Không đụng file gốc.</summary>
public static class FullMass
{
    public const string Other = "Khác", Hidden = "Ẩn";

    public sealed record Mark(int SlideId, string Part);
    /// <summary>Một đoạn liền nhau. Slides là vị trí (từ 0) trong file gốc.</summary>
    public sealed record Segment(string Part, string Label, List<int> Slides);
    public sealed class Info
    {
        public string Path { get; set; } = "";
        public List<int> SlideIds { get; set; } = new();   // lúc định vị, để biết file đã đổi
        public List<Mark> Marks { get; set; } = new();
    }

    /// <summary>Chia file theo mốc. Trước mốc đầu là "Khác"; "Ẩn" bị bỏ; phần ở nhiều chỗ được đánh số (1), (2).</summary>
    public static List<Segment> Split(IReadOnlyList<int> slideIds, IEnumerable<Mark> marks)
    {
        var at = new Dictionary<int, string>();
        foreach (var m in marks) at[m.SlideId] = m.Part;
        var raw = new List<(string Part, List<int> Slides)>();
        string part = Other;
        bool open = false;
        for (int i = 0; i < slideIds.Count; i++)
        {
            if (at.TryGetValue(slideIds[i], out var p)) { part = p; open = false; }
            if (part == Hidden) continue;
            if (!open) { raw.Add((part, new List<int>())); open = true; }
            raw[^1].Slides.Add(i);
        }
        var total = raw.GroupBy(r => r.Part).ToDictionary(g => g.Key, g => g.Count());
        var seen = new Dictionary<string, int>();
        return raw.Select(r =>
        {
            int n = seen[r.Part] = seen.GetValueOrDefault(r.Part) + 1;
            return new Segment(r.Part, total[r.Part] > 1 ? $"{r.Part} ({n})" : r.Part, r.Slides);
        }).ToList();
    }

    // Chỉ xét đầu slide để lời bài hát nhắc tới "của lễ", "rước lễ"... ít gây nhầm.
    static readonly (string Part, string[] Cues)[] Cues =
    {
        ("Nhập lễ", new[] { "nhập lễ" }),
        ("Thương xót", new[] { "xin chúa thương xót", "kinh thương xót" }),
        ("Vinh danh", new[] { "vinh danh thiên chúa", "kinh vinh danh" }),
        ("Đáp ca", new[] { "đáp ca", "thánh vịnh" }),
        ("Alleluia", new[] { "alleluia", "tung hô tin mừng" }),
        ("Tin kính", new[] { "tin kính", "tôi tin kính" }),
        ("Lời nguyện tín hữu", new[] { "lời nguyện tín hữu", "lời nguyện giáo dân" }),
        ("Dâng lễ", new[] { "dâng lễ", "ca dâng" }),
        ("Thánh thánh", new[] { "thánh! thánh", "thánh, thánh", "thánh thánh thánh" }),
        ("Chiên Thiên Chúa", new[] { "lạy chiên thiên chúa" }),
        ("Hiệp lễ", new[] { "hiệp lễ", "ca hiệp" }),
        ("Kết lễ", new[] { "kết lễ" }),
    };

    /// <summary>Đoán mốc từ chữ từng slide. Chỉ là gợi ý để người dùng duyệt.</summary>
    public static List<Mark> Guess(IReadOnlyList<(int Id, string Text)> slides)
    {
        var res = new List<Mark>();
        foreach (var s in slides)
        {
            var t = string.Join(" ", s.Text.Normalize().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
            if (t.Length > 60) t = t[..60];
            var p = Cues.FirstOrDefault(c => c.Cues.Any(k => t.Contains(k, StringComparison.OrdinalIgnoreCase))).Part;
            if (p != null && (res.Count == 0 || res[^1].Part != p)) res.Add(new Mark(s.Id, p));
        }
        return res;
    }

    /// <summary>File đã thêm, bớt hoặc đổi thứ tự slide sau khi định vị: phải nhắc người dùng duyệt lại.</summary>
    public static bool Changed(Info info, IReadOnlyList<int> slideIds) => !info.SlideIds.SequenceEqual(slideIds);

    public static string Dir => System.IO.Path.Combine(System.IO.Path.GetDirectoryName(OrderStore.Instance.TextDir)!, "tong-le");

    /// <summary>File đã được định vị là tổng lễ chưa (có mốc).</summary>
    public static bool IsFull(string deck)
    {
        try { return File.Exists(deck) && DeckKind.IsOpenXml(deck) && Load(Dir, deck, DeckPick.Read(deck).Select(s => s.Id).ToList())?.Marks.Count > 0; }
        catch (Exception ex) { Logger.Error("Không đọc được định vị tổng lễ: " + deck, ex); return false; }
    }

    /// <summary>Tách mỗi đoạn thành một bản .pptx riêng (file gốc không đổi), trả về các ô của thứ tự lễ.</summary>
    public static List<OrderSlot> Build(string deck, IReadOnlyList<Segment> segments, string outDir)
    {
        Directory.CreateDirectory(outDir);
        string name = System.IO.Path.GetFileNameWithoutExtension(deck);
        return segments.Select(g =>
        {
            string dest = System.IO.Path.Combine(outDir, "tongle-" + Guid.NewGuid().ToString("N") + ".pptx");
            DeckPick.Create(deck, g.Slides, dest);
            return new OrderSlot { Part = g.Label, Title = name + " · " + g.Label, Path = dest, Cut = dest, Full = deck };
        }).ToList();
    }

    // ---------- Lưu: mỗi file tổng lễ một .json trong orders\tong-le (nằm trong gói sao lưu) ----------

    static string FileFor(string dir, string deck) => System.IO.Path.Combine(dir,
        Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(deck.ToLowerInvariant())))[..16] + ".json");

    public static void Save(string dir, Info info)
    {
        Directory.CreateDirectory(dir);
        string f = FileFor(dir, info.Path);
        File.WriteAllText(f + ".tmp", JsonSerializer.Serialize(info));
        File.Move(f + ".tmp", f, true);
    }

    static Info? Read(string file)
    {
        try { return JsonSerializer.Deserialize<Info>(File.ReadAllText(file)); }
        catch { return null; }   // file hỏng thì coi như chưa định vị
    }

    /// <summary>null = chưa định vị (không phải tổng lễ). Sang máy khác đường dẫn đổi thì tìm theo tên file và SlideID.</summary>
    public static Info? Load(string dir, string deck, IReadOnlyList<int> slideIds)
    {
        string f = FileFor(dir, deck);
        if (File.Exists(f)) return Read(f);
        if (!Directory.Exists(dir)) return null;
        string name = deck.Split('/', '\\')[^1];
        return Directory.GetFiles(dir, "*.json").Select(Read).FirstOrDefault(x => x != null
            && x.Path.Split('/', '\\')[^1].Equals(name, StringComparison.OrdinalIgnoreCase) && !Changed(x, slideIds));
    }

    public static void SelfTest(Action<string, bool> check)
    {
        var ids = new[] { 10, 11, 12, 13, 14, 15 };
        var marks = new[] { new Mark(11, "Nhập lễ"), new Mark(12, "Hiệp lễ"), new Mark(13, Hidden), new Mark(14, "Hiệp lễ") };
        var s = Split(ids, marks);
        check("tổng lễ: slide đầu là Khác, bỏ slide Ẩn, phần ở hai chỗ được đánh số",
            s.Select(x => x.Label + ":" + string.Join(",", x.Slides)).SequenceEqual(new[] { "Khác:0", "Nhập lễ:1", "Hiệp lễ (1):2", "Hiệp lễ (2):4,5" }));
        var g = Guess(new[] { (1, "NHẬP LỄ\nBài ca"), (2, "1. Con tiến vào nơi cung thánh, lòng hân hoan dâng lời ca"), (3, "Đáp ca"), (4, "Đáp ca tiếp") });
        check("tổng lễ: đoán mốc từ đầu slide, không lặp mốc", g.SequenceEqual(new[] { new Mark(1, "Nhập lễ"), new Mark(3, "Đáp ca") }));
        string dir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "SMass", "tongle-" + Guid.NewGuid().ToString("N"));
        try
        {
            Save(dir, new Info { Path = @"C:\a\le.pptx", SlideIds = ids.ToList(), Marks = marks.ToList() });
            check("tổng lễ: lưu rồi đọc lại, kể cả khi đổi thư mục", Load(dir, @"C:\a\le.pptx", ids)?.Marks.Count == 4
                && Load(dir, @"D:\b\le.pptx", ids)?.Marks.Count == 4 && Load(dir, @"D:\b\khac.pptx", ids) == null);
            check("tổng lễ: báo khi số slide thay đổi", Changed(Load(dir, @"C:\a\le.pptx", ids)!, ids.Take(5).ToList()));
        }
        finally { try { Directory.Delete(dir, true); } catch { /* thư mục tạm */ } }
    }
}
