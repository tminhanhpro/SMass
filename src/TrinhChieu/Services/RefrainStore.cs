using System.Text.Json;
using System.Text.RegularExpressions;

namespace TrinhChieu.Services;

/// <summary>Bước 2.10: nhận diện slide điệp khúc (ĐK) và nhớ chỗ người dùng đánh dấu tay.
/// Tự nhận: chữ ở những dòng đầu của slide bắt đầu bằng "ĐK", "Đ.K", "ĐK:", "Điệp khúc". Đánh dấu tay luôn thắng tự nhận.</summary>
public static class RefrainStore
{
    static readonly Regex Pattern = new(
        @"^[\s\(\[\-–•*]*(?:[ĐÐ]\s*\.?\s*K|[ĐÐ]IỆP\s+KHÚC|DIEP\s+KHUC|DK)(?![\p{L}\p{N}])",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    static string FilePath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "TrinhChieu", "refrain.json");

    // đường dẫn file (chữ thường) -> { SlideID -> true: đánh dấu ĐK, false: bỏ ĐK }
    static Dictionary<string, Dictionary<string, bool>>? _cache;

    /// <summary>Slide có phải điệp khúc không, dựa vào vài dòng đầu của chữ trong slide.</summary>
    public static bool LooksLikeRefrain(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return false;
        text = text.Normalize(System.Text.NormalizationForm.FormC);
        int seen = 0;
        foreach (var raw in text.Split('\n', '\r', '\v'))
        {
            var line = raw.Trim();
            if (line.Length == 0) continue;
            if (Pattern.IsMatch(line)) return true;
            if (++seen >= 3) break;
        }
        return false;
    }

    static Dictionary<string, Dictionary<string, bool>> Data()
    {
        if (_cache != null) return _cache;
        try
        {
            if (File.Exists(FilePath))
                _cache = JsonSerializer.Deserialize<Dictionary<string, Dictionary<string, bool>>>(File.ReadAllText(FilePath));
        }
        catch (Exception ex) { Logger.Error("Không đọc được refrain.json, bỏ qua", ex); }
        return _cache ??= new();
    }

    static string Key(string path) => Path.GetFullPath(path).ToLowerInvariant();

    /// <summary>Các chỗ người dùng đã sửa tay của file này: SlideID -> có phải ĐK.</summary>
    public static Dictionary<int, bool> Overrides(string path)
    {
        var r = new Dictionary<int, bool>();
        if (Data().TryGetValue(Key(path), out var d))
            foreach (var kv in d) if (int.TryParse(kv.Key, out int id)) r[id] = kv.Value;
        return r;
    }

    /// <summary>Ghi nhớ lựa chọn tay. Giống kết quả tự nhận thì xoá mục sửa tay cho gọn.</summary>
    public static void Set(string path, int slideId, bool value, bool auto)
    {
        var all = Data();
        string k = Key(path);
        if (!all.TryGetValue(k, out var d)) all[k] = d = new();
        if (value == auto) d.Remove(slideId.ToString()); else d[slideId.ToString()] = value;
        if (d.Count == 0) all.Remove(k);
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(all, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch (Exception ex) { Logger.Error("Không lưu được refrain.json", ex); }
    }
}
