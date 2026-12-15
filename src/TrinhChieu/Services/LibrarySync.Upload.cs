using System.Security.Cryptography;
using System.Text.Json;

namespace TrinhChieu.Services;

public static partial class LibrarySync
{
    /// <summary>7.6: báo bài lỗi cho người quản trị.</summary>
    public static async Task ReportAsync(Config c, string id, string reason)
    {
        using var req = new HttpRequestMessage(HttpMethod.Post, Base(c.Url) + "/songs/" + id + "/report");
        req.Headers.Authorization = new("Bearer", c.Code);
        req.Content = new StringContent(JsonSerializer.Serialize(new { reason }), System.Text.Encoding.UTF8, "application/json");
        using var res = await Http.SendAsync(req);
        res.EnsureSuccessStatusCode();
    }

    /// <summary>Đăng một file .pptx; đã đăng rồi mà sửa thì cập nhật bài cũ. Trả về câu kết quả.</summary>
    public static async Task<string> UploadAsync(Config c, string path, IReadOnlyList<Remote> remote)
    {
        var data = await File.ReadAllBytesAsync(path);
        string hash = Convert.ToHexString(SHA256.HashData(data)).ToLowerInvariant();
        if (remote.FirstOrDefault(r => r.Hash == hash) is { } have)
        {
            c.Songs[have.Id] = new Seen(hash, path); Save(c);
            return Loc.T("đã có trên thư viện");
        }
        string? id = c.Songs.FirstOrDefault(x => x.Value.Path.Equals(path, StringComparison.OrdinalIgnoreCase) && remote.Any(r => r.Id == x.Key)).Key;
        string query = "?title=" + Uri.EscapeDataString(Path.GetFileNameWithoutExtension(path));
        using var req = new HttpRequestMessage(id == null ? HttpMethod.Post : HttpMethod.Put, Base(c.Url) + "/songs" + (id == null ? "" : "/" + id) + query);
        req.Headers.Authorization = new("Bearer", c.Code);
        req.Content = new ByteArrayContent(data);
        using var res = await Http.SendAsync(req);
        using var json = JsonDocument.Parse(await res.Content.ReadAsStringAsync());
        if (!res.IsSuccessStatusCode)
            return json.RootElement.TryGetProperty("error", out var e) ? e.GetString() ?? Loc.T("bị từ chối") : Loc.T("bị từ chối");
        c.Songs[json.RootElement.GetProperty("id").GetString()!] = new Seen(hash, path); Save(c);
        string warn = json.RootElement.TryGetProperty("warning", out var w) && w.ValueKind == JsonValueKind.String ? Loc.T(". CẢNH BÁO: ") + w.GetString() : "";
        return (id == null ? Loc.T("đã đăng") : Loc.T("đã cập nhật")) + warn;
    }
}
