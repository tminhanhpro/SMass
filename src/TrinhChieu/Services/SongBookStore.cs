using System.Text.Json;

namespace TrinhChieu.Services;

/// <summary>12.3: một sách hát. Songs là mã bài trong library.db (AUTOINCREMENT nên không bị dùng lại).</summary>
public sealed record SongBook(string Name, List<long> Songs);

/// <summary>12.3: sách hát, lưu ở orders\sach\sach-hat.sach (nằm trong gói sao lưu cùng library.db).
/// Bỏ bài khỏi sách hay xoá sách không đụng tới bài trong thư viện.</summary>
public sealed class SongBookStore
{
    static readonly JsonSerializerOptions Json = new() { WriteIndented = true };
    readonly string _file;
    List<SongBook>? _all;

    public SongBookStore(string ordersDir) => _file = Path.Combine(ordersDir, "sach", "sach-hat.sach");

    public static SongBookStore Instance { get; } = new(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "TrinhChieu", "orders"));

    /// <summary>File hỏng thì ném lỗi, không coi là rỗng (tránh ghi đè mất sách).</summary>
    List<SongBook> All => _all ??= File.Exists(_file)
        ? JsonSerializer.Deserialize<List<SongBook>>(File.ReadAllText(_file)) ?? new()
        : new();

    /// <summary>Tên các sách; có từ khoá thì chỉ sách khớp tên (không dấu).</summary>
    public IReadOnlyList<string> Names(string? query = null)
    {
        string q = TextUtil.Plain(query);
        return All.Select(b => b.Name).Where(n => q.Length == 0 || TextUtil.Plain(n).Contains(q))
            .OrderBy(n => TextUtil.Plain(n), StringComparer.Ordinal).ToList();
    }

    public IReadOnlyList<long> Songs(string book) => Find(All, book)?.Songs.ToList() ?? new List<long>();

    public string Create(string? name)
    {
        string n = (name ?? "").Trim();
        if (n.Length == 0) throw new ArgumentException(Loc.T("Hãy gõ tên sách"));
        if (All.Any(b => TextUtil.Plain(b.Name) == TextUtil.Plain(n))) throw new ArgumentException(Loc.T("Đã có sách tên này"));
        Change(list => list.Add(new SongBook(n, new())));
        return n;
    }

    public void Delete(string book) => Change(list => list.RemoveAll(b => b.Name == book));

    public void Add(string book, long songId) => Change(list =>
    {
        var b = Find(list, book) ?? throw new ArgumentException(Loc.T("Không còn sách này"));
        if (!b.Songs.Contains(songId)) b.Songs.Add(songId);
    });

    public void Remove(string book, long songId) => Change(list => Find(list, book)?.Songs.Remove(songId));

    static SongBook? Find(List<SongBook> list, string name) => list.FirstOrDefault(b => b.Name == name);

    /// <summary>Sửa trên bản chép, ghi file tạm rồi mới thay; lỗi thì dữ liệu cũ giữ nguyên.</summary>
    void Change(Action<List<SongBook>> edit)
    {
        var next = All.Select(b => new SongBook(b.Name, b.Songs.ToList())).ToList();
        edit(next);
        Directory.CreateDirectory(Path.GetDirectoryName(_file)!);
        File.WriteAllText(_file + ".tmp", JsonSerializer.Serialize(next, Json));
        File.Move(_file + ".tmp", _file, true);
        _all = next;
    }
}
