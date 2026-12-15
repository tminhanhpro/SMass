using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;

namespace TrinhChieu.Services;

/// <summary>7.4: tải bài từ thư viện chung. Mã giáo xứ để riêng trong sync.json nên không nằm trong gói sao lưu USB.
/// Ghi nhớ từng bài ngay khi tải xong nên rớt mạng thì lần sau làm tiếp.</summary>
public static partial class LibrarySync
{
    public sealed record Remote(string Id, string Title, string Parish, string Hash);
    public sealed record Seen(string Hash, string Path);
    public sealed class Config
    {
        public string Url { get; set; } = "";
        public string Code { get; set; } = "";
        public Dictionary<string, Seen> Songs { get; set; } = new();
        public HashSet<string> Hidden { get; set; } = new();
    }
    sealed record Page(List<Remote> Songs, string? Cursor);
    sealed record Registered(string Code);

    static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);
    static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(60), MaxResponseContentBufferSize = 11 * 1024 * 1024 };
    static string FilePath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "TrinhChieu", "sync.json");

    public static Config Load()
    {
        try { if (File.Exists(FilePath)) return JsonSerializer.Deserialize<Config>(File.ReadAllText(FilePath)) ?? new Config(); }
        catch (Exception ex) { Logger.Error("Không đọc được cài đặt đồng bộ", ex); }
        return new Config();
    }

    public static void Save(Config c)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        File.WriteAllText(FilePath + ".tmp", JsonSerializer.Serialize(c));
        File.Move(FilePath + ".tmp", FilePath, true);
    }

    static string Base(string url)
    {
        url = url.Trim().TrimEnd('/');
        return url.StartsWith("https://", StringComparison.OrdinalIgnoreCase) ? url : throw new ArgumentException(Loc.T("Địa chỉ phải bắt đầu bằng https://"));
    }

    static async Task<HttpResponseMessage> Send(Config c, string path)
    {
        var req = new HttpRequestMessage(HttpMethod.Get, Base(c.Url) + path);
        req.Headers.Authorization = new("Bearer", c.Code);
        var res = await Http.SendAsync(req);
        if (res.StatusCode == System.Net.HttpStatusCode.Unauthorized) throw new InvalidOperationException(Loc.T("Mã giáo xứ không đúng"));
        res.EnsureSuccessStatusCode();
        return res;
    }

    public static async Task<Config> RegisterAsync(string url, string name, string key)
    {
        using var res = await Http.PostAsJsonAsync(Base(url) + "/register", new { name, key });
        if (!res.IsSuccessStatusCode) throw new InvalidOperationException(Loc.T("Không đăng ký được: kiểm tra địa chỉ, tên và mật khẩu đăng ký"));
        var r = await res.Content.ReadFromJsonAsync<Registered>(Web);
        var c = Load();
        c.Url = Base(url); c.Code = r!.Code;
        Save(c);
        return c;
    }

    public static async Task<List<Remote>> ListAsync(Config c)
    {
        var all = new List<Remote>();
        string? cursor = null;
        do
        {
            using var res = await Send(c, "/songs" + (cursor == null ? "" : "?cursor=" + Uri.EscapeDataString(cursor)));
            var p = await res.Content.ReadFromJsonAsync<Page>(Web) ?? throw new InvalidDataException(Loc.T("Máy chủ trả lời lạ"));
            all.AddRange(p.Songs);
            cursor = p.Cursor;
        } while (cursor != null);
        // mã bài và tên từ máy chủ không được tin: chỉ nhận mã đúng dạng
        return all.Where(s => !c.Hidden.Contains(s.Id) && Guid.TryParse(s.Id, out _) && s.Title != null && s.Hash is { Length: 64 } && s.Hash.All(Uri.IsHexDigit)).ToList();
    }

    public static bool UpToDate(Config c, Remote s) => c.Songs.TryGetValue(s.Id, out var seen) && seen.Hash == s.Hash;

    static string SafeName(string title)
    {
        var n = new string(title.Select(ch => ch < 32 || "<>:\"/\\|?*".Contains(ch) ? '-' : ch).ToArray()).Trim(' ', '.');
        return n.Length == 0 ? "bai" : n.Length > 80 ? n[..80].TrimEnd(' ', '.') : n;
    }

    static async Task<byte[]> Download(Config c, Remote s)
    {
        using var res = await Send(c, "/songs/" + s.Id);
        var data = await res.Content.ReadAsByteArrayAsync();
        if (Convert.ToHexString(SHA256.HashData(data)).ToLowerInvariant() != s.Hash) throw new InvalidDataException(Loc.T("File tải về bị lỗi"));
        return data;
    }

    /// <summary>ask(tên bài, file trong máy): 0 = dùng bản chung, 1 = giữ bản máy, 2 = giữ cả hai, null = để sau. Trả về false = không lấy.</summary>
    public static async Task<bool> GetAsync(Config c, Remote s, Func<string, string, Task<int?>> ask)
    {
        var files = LibraryDb.Instance.FileList().Where(f => File.Exists(f.Path)).ToList();
        var same = files.FirstOrDefault(f => f.Hash == s.Hash).Path;
        string name = SafeName(s.Title) + ".pptx";
        if (same == null)
        {
            string? local = c.Songs.TryGetValue(s.Id, out var seen) && File.Exists(seen.Path) ? seen.Path
                : files.FirstOrDefault(f => Path.GetFileName(f.Path).Equals(name, StringComparison.OrdinalIgnoreCase)).Path;
            int? choice = local == null ? 2 : await ask(s.Title, local);
            if (choice == null) return false;
            if (choice == 1) { c.Songs[s.Id] = new Seen(s.Hash, local!); Save(c); return false; }
            var data = await Download(c, s);
            // bản mới giữ cả hai thì vào thư mục riêng theo nội dung, không đè bản đã tải trước
            same = choice == 0 ? local! : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "SMass", "Thu-vien-chung", s.Id, s.Hash[..8], name);
            if (choice == 0) BackupService.Backup(same);
            Directory.CreateDirectory(Path.GetDirectoryName(same)!);
            await File.WriteAllBytesAsync(same + ".tmp", data);
            File.Move(same + ".tmp", same, true);
            if (choice == 0) LibraryDb.Instance.SetHash(same, s.Hash);
            else LibraryDb.Instance.ImportFiles(new[] { same });
        }
        c.Songs[s.Id] = new Seen(s.Hash, same);
        Save(c);
        return true;
    }
}
