using System.Text.Json;

namespace TrinhChieu.Services;

/// <summary>13.6 bước (1): một phần bài đọc của một ngày (Bài đọc 1, Đáp ca, Bài đọc 2, Alleluia, Tin Mừng) do người dùng nhập tay.
/// Ref = tham chiếu (ví dụ "Is 40,1-5.9-11"), Text = chữ bài đọc (có thể để trống nếu chỉ ghi tham chiếu).
/// Source = tên nguồn nếu bài tải về từ một <see cref="IReadingSource"/> (13.6h); null nghĩa là người dùng nhập tay.</summary>
public sealed record Reading(string Date, string Part, string Ref, string Text, string? Source = null);

/// <summary>13.6 bước (1): lưu bài đọc nhập tay theo ngày ở orders\bai-doc\theo-ngay.doc (JSON; đuôi không phải .json để phần đọc lễ đã lưu
/// không đọc nhầm; cả thư mục orders nằm trong gói sao lưu USB).
/// 13.6h: nếu có cơ sở dữ liệu thư viện thì đọc thêm bài tải về (bảng readings). Mỗi phần của một ngày: bài nhập tay thắng bài tải về; riêng phần nhập tay
/// mới có tham chiếu mà chưa có chữ thì lấy chữ của bài tải về, giữ tham chiếu người dùng ghi. Việc ghi (Save, SaveDay) chỉ đụng bài nhập tay, không bao giờ đụng bài tải về.</summary>
public sealed class ReadingStore
{
    /// <summary>Thứ tự cố định các phần trong một ngày.</summary>
    public static readonly string[] Parts = { "Bài đọc 1", "Đáp ca", "Bài đọc 2", "Alleluia", "Tin Mừng" };

    static readonly JsonSerializerOptions Json = new() { WriteIndented = true };
    readonly string _file;
    readonly Func<LibraryDb?>? _db;
    List<Reading>? _all;

    /// <param name="db">Cho bài tải về (13.6h); null thì chỉ có bài nhập tay.</param>
    public ReadingStore(string ordersDir, Func<LibraryDb?>? db = null)
    {
        _file = Path.Combine(ordersDir, "bai-doc", "theo-ngay.doc");
        _db = db;
    }

    public static ReadingStore Instance { get; } = new(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "TrinhChieu", "orders"), () => LibraryDb.Instance);

    /// <summary>Bài tải về của một ngày. Cơ sở dữ liệu lỗi thì ghi nhật ký và coi như chưa có (bài nhập tay vẫn dùng được).</summary>
    IReadOnlyList<Reading> Fetched(DateOnly d)
    {
        try { return _db?.Invoke()?.GetFetchedDay(d) ?? Array.Empty<Reading>(); }
        catch (Exception ex) { Logger.Error("Đọc bài đọc tải về lỗi", ex); return Array.Empty<Reading>(); }
    }

    /// <summary>File hỏng thì ném lỗi, không coi là rỗng (tránh lần lưu sau ghi đè mất bài đọc đã nhập).</summary>
    List<Reading> All => _all ??= File.Exists(_file)
        ? JsonSerializer.Deserialize<List<Reading>>(File.ReadAllText(_file)) ?? new()
        : new();

    static string Key(DateOnly d) => d.ToString("yyyy-MM-dd");

    /// <summary>Các phần của ngày, theo thứ tự cố định: bài nhập tay và bài tải về đã gộp (xem mô tả lớp).</summary>
    public IReadOnlyList<Reading> For(DateOnly d)
    {
        var manual = All.Where(r => r.Date == Key(d)).GroupBy(r => r.Part).ToDictionary(g => g.Key, g => g.Last());
        var fetched = Fetched(d).GroupBy(r => r.Part).ToDictionary(g => g.Key, g => g.Last());
        var list = new List<Reading>();
        foreach (var part in Parts)
        {
            manual.TryGetValue(part, out var m);
            fetched.TryGetValue(part, out var f);
            if (m == null && f == null) continue;
            if (m == null) list.Add(f!);
            else if (m.Text.Length == 0 && f != null && f.Text.Length > 0)
                list.Add(new Reading(m.Date, part, m.Ref.Length > 0 ? m.Ref : f.Ref, f.Text, f.Source));
            else list.Add(m);
        }
        return list;
    }

    public Reading? Get(DateOnly d, string part) => For(d).FirstOrDefault(r => r.Part == part);

    /// <summary>Số ngày đã có bài đọc, nhập tay hoặc tải về (để hiện trong lịch).</summary>
    public int DayCount
    {
        get
        {
            var days = All.Select(r => r.Date).ToHashSet();
            try { foreach (var x in _db?.Invoke()?.FetchedDays() ?? Array.Empty<DateOnly>()) days.Add(Key(x)); }
            catch (Exception ex) { Logger.Error("Đếm bài đọc tải về lỗi", ex); }
            return days.Count;
        }
    }

    public bool HasAny(DateOnly d) => All.Any(r => r.Date == Key(d)) || Fetched(d).Count > 0;

    /// <summary>Lưu một phần; tham chiếu và chữ đều trống thì xoá phần đó.</summary>
    public void Save(DateOnly d, string part, string? reference, string? text)
    {
        if (!Parts.Contains(part)) throw new ArgumentException(Loc.T("Phần bài đọc không hợp lệ: ") + part);
        string r = (reference ?? "").Trim(), t = (text ?? "").Trim();
        var next = All.Where(x => !(x.Date == Key(d) && x.Part == part)).ToList();
        if (r.Length > 0 || t.Length > 0) next.Add(new Reading(Key(d), part, r, t));
        Write(next);
    }

    /// <summary>Lưu cả ngày một lần (một lần ghi file): mỗi phần là (tham chiếu, chữ).</summary>
    public void SaveDay(DateOnly d, IReadOnlyDictionary<string, (string Ref, string Text)> parts)
    {
        var next = All.Where(x => x.Date != Key(d)).ToList();
        var fetched = Fetched(d).GroupBy(r => r.Part).ToDictionary(g => g.Key, g => g.Last());
        foreach (var p in Parts)
            if (parts.TryGetValue(p, out var v) && (v.Ref.Trim().Length > 0 || v.Text.Trim().Length > 0))
            {
                // Phần y hệt bài tải về thì không ghi thành bài nhập tay (để lần tải sau còn cập nhật được); chỉ phần người dùng đã sửa mới thành bài nhập tay.
                if (fetched.TryGetValue(p, out var f) && f.Ref == v.Ref.Trim() && f.Text == v.Text.Trim()) continue;
                next.Add(new Reading(Key(d), p, v.Ref.Trim(), v.Text.Trim()));
            }
        Write(next);
    }

    /// <summary>13.6i: nhập hàng loạt các phần đọc từ file (một lần ghi cho cả lô). Chỉ ghi bài nhập tay, không đụng bài tải về.
    /// Phần chưa có thì thêm; phần y hệt thì bỏ qua; phần đã nhập tay khác bản trong file thì giữ nguyên (Kept) trừ khi <paramref name="overwrite"/>;
    /// riêng phần cũ mới có tham chiếu (chưa có chữ) mà file có chữ thì điền chữ, giữ tham chiếu cũ nếu file không có. Tên phần lạ thì ném lỗi trước khi ghi gì.</summary>
    public ReadingImportCounts Import(IEnumerable<Reading> items, bool overwrite)
    {
        var list = items.ToList();
        foreach (var r in list) if (!Parts.Contains(r.Part)) throw new ArgumentException(Loc.T("Phần bài đọc không hợp lệ: ") + r.Part);
        var next = All.ToList();
        int added = 0, replaced = 0, kept = 0, same = 0;
        foreach (var r in list)
        {
            string rf = (r.Ref ?? "").Trim(), tx = (r.Text ?? "").Trim();
            if (rf.Length == 0 && tx.Length == 0) continue;
            int at = next.FindIndex(x => x.Date == r.Date && x.Part == r.Part);
            if (at < 0) { next.Add(new Reading(r.Date, r.Part, rf, tx)); added++; continue; }
            var old = next[at];
            if (old.Ref == rf && old.Text == tx) { same++; continue; }
            if (overwrite || old.Text.Length == 0)
            { next[at] = new Reading(r.Date, r.Part, rf.Length > 0 ? rf : old.Ref, tx.Length > 0 ? tx : old.Text); replaced++; }
            else kept++;
        }
        if (added + replaced > 0) Write(next);
        return new ReadingImportCounts(added, replaced, kept, same);
    }

    /// <summary>Ghi ra file tạm rồi mới thay; ghi lỗi thì danh sách trong máy giữ nguyên.</summary>
    void Write(List<Reading> next)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_file)!);
        File.WriteAllText(_file + ".tmp", JsonSerializer.Serialize(next, Json));
        File.Move(_file + ".tmp", _file, true);
        _all = next;
    }

    public static void SelfTest(Action<string, bool> check)
    {
        string dir = Path.Combine(Path.GetTempPath(), "smass-doc-" + Guid.NewGuid().ToString("N"));
        try
        {
            var st = new ReadingStore(dir);
            var d = new DateOnly(2026, 12, 20);
            check("bài đọc: ngày chưa nhập thì trống", st.For(d).Count == 0 && !st.HasAny(d) && st.DayCount == 0);
            st.Save(d, "Tin Mừng", "Lc 1,26-38", "Thiên thần Gáp-ri-en được Thiên Chúa sai đến...");
            st.Save(d, "Đáp ca", "Tv 88", "");
            var l = st.For(d);
            check("bài đọc: lưu rồi đọc lại đúng thứ tự (Đáp ca trước Tin Mừng)", l.Count == 2 && l[0].Part == "Đáp ca" && l[1].Part == "Tin Mừng" && l[1].Text.StartsWith("Thiên thần"));
            var st2 = new ReadingStore(dir);
            check("bài đọc: mở lại từ file vẫn còn, tiếng Việt có dấu giữ nguyên", st2.Get(d, "Tin Mừng")?.Ref == "Lc 1,26-38" && st2.DayCount == 1);
            st2.Save(d, "Đáp ca", " ", "");
            check("bài đọc: tham chiếu và chữ trống thì xoá phần đó", st2.For(d).Count == 1 && st2.Get(d, "Đáp ca") == null);
            st2.SaveDay(d, new Dictionary<string, (string, string)> { ["Bài đọc 1"] = ("Is 7,10-14", "Ông A-khát..."), ["Alleluia"] = ("", "") });
            check("bài đọc: lưu cả ngày thay hết các phần cũ, bỏ phần trống", st2.For(d).Count == 1 && st2.For(d)[0].Part == "Bài đọc 1");
            bool bad = false; try { st2.Save(d, "Phần lạ", "x", "y"); } catch (ArgumentException) { bad = true; }
            check("bài đọc: tên phần lạ bị từ chối", bad);
        }
        finally { try { Directory.Delete(dir, true); } catch { /* thư mục tạm */ } }
    }
}
