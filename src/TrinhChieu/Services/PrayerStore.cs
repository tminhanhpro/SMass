using System.Text.Json;

namespace TrinhChieu.Services;

/// <summary>12.2: một kinh trong thư viện Kinh. Book = thư mục (sách).</summary>
public sealed record Prayer(string Id, string Book, string Title, string Text);

/// <summary>12.2: thư viện Kinh tách khỏi bài hát. Lưu ở orders\kinh\thu-vien.kinh (JSON; cả thư mục orders nằm trong gói sao lưu).
/// Đuôi không phải .json để phần đọc lễ đã lưu không đọc nhầm.</summary>
public sealed class PrayerStore
{
    public const string DefaultBook = "Kinh chung";

    static readonly JsonSerializerOptions Json = new() { WriteIndented = true };
    readonly string _file;
    List<Prayer>? _all;

    public PrayerStore(string ordersDir) => _file = Path.Combine(ordersDir, "kinh", "thu-vien.kinh");

    public static PrayerStore Instance { get; } = new(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "TrinhChieu", "orders"));

    /// <summary>File hỏng thì ném lỗi, không coi là rỗng (tránh lần lưu sau ghi đè mất kinh).</summary>
    List<Prayer> All => _all ??= File.Exists(_file)
        ? JsonSerializer.Deserialize<List<Prayer>>(File.ReadAllText(_file)) ?? new()
        : new();

    public IReadOnlyList<string> Books => All.Select(p => p.Book).Distinct().OrderBy(b => TextUtil.Plain(b)).ToList();

    /// <summary>Tìm theo tên và lời, gõ không dấu được. book = null là mọi sách. Khớp tên đứng trước.</summary>
    public IReadOnlyList<Prayer> Search(string? query, string? book = null)
    {
        string q = TextUtil.Plain(query);
        return All.Where(p => book == null || p.Book == book)
            .Select(p => (p, rank: q.Length == 0 || TextUtil.Plain(p.Title).Contains(q) ? 0 : TextUtil.Plain(p.Text).Contains(q) ? 1 : 2))
            .Where(x => x.rank < 2)
            .OrderBy(x => x.rank).ThenBy(x => TextUtil.Plain(x.p.Title), StringComparer.Ordinal)
            .Select(x => x.p).ToList();
    }

    /// <summary>id = null là kinh mới. Tên để trống thì lấy dòng chữ đầu.</summary>
    public Prayer Save(string? id, string? book, string? title, string? text)
    {
        text = (text ?? "").Trim();
        if (text.Length == 0) throw new ArgumentException("Hãy gõ lời kinh");
        title = (title ?? "").Trim();
        if (title.Length == 0) title = text.Split('\n')[0].Trim();
        book = string.IsNullOrWhiteSpace(book) ? DefaultBook : book.Trim();
        var p = new Prayer(id ?? Guid.NewGuid().ToString("N"), book, title, text);
        var next = All.Where(x => x.Id != p.Id).Append(p).ToList();
        Write(next);
        return p;
    }

    public void Delete(string id) => Write(All.Where(x => x.Id != id).ToList());

    /// <summary>Ghi ra file tạm rồi mới thay; ghi lỗi thì danh sách trong máy giữ nguyên.</summary>
    void Write(List<Prayer> next)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_file)!);
        File.WriteAllText(_file + ".tmp", JsonSerializer.Serialize(next, Json));
        File.Move(_file + ".tmp", _file, true);
        _all = next;
    }
}
