using System.Text;
using TrinhChieu.Models;

namespace TrinhChieu.Services;

public sealed record Suggestion(string[] Seasons, string[] Parts)
{
    public bool IsEmpty => Seasons.Length == 0 && Parts.Length == 0;
    public string Key => string.Join("|", Seasons) + "#" + string.Join("|", Parts);
}

/// <summary>Bước 3.3: gợi ý mùa và phần lễ từ tên file và tên 3 thư mục cuối của đường dẫn. Chỉ là gợi ý: người dùng xác nhận hoặc sửa rồi mới lưu.
/// So khớp không dấu, không phân biệt hoa thường, theo từng từ nguyên vẹn (nên "chay" không dính vào chữ khác).
/// Tên thư mục được nhận cả dạng ngắn (thư mục tên đúng "Chay", "Vọng", "Noel", "Chầu"); tên file chỉ nhận cụm đầy đủ vì tên bài hát hay chứa chữ thường.</summary>
public static class Suggester
{
    static readonly (string Season, string[] Phrases, string[] FolderOnly)[] SeasonRules =
    {
        ("Mùa Vọng",    new[] { "mua vong", "advent" },                          new[] { "vong" }),
        ("Giáng Sinh",  new[] { "giang sinh", "noel", "christmas" },             Array.Empty<string>()),
        ("Mùa Chay",    new[] { "mua chay", "lent" },                            new[] { "chay" }),
        ("Phục Sinh",   new[] { "phuc sinh", "easter" },                         Array.Empty<string>()),
        ("Thường Niên", new[] { "thuong nien", "ordinary time" },                Array.Empty<string>()),
    };

    static readonly (string Part, string[] Phrases, string[] FolderOnly)[] PartRules =
    {
        ("Nhập lễ",        new[] { "nhap le", "entrance" },                       Array.Empty<string>()),
        ("Bộ lễ",          new[] { "bo le", "kyrie", "gloria", "sanctus" },       Array.Empty<string>()),
        ("Đáp ca",         new[] { "dap ca", "thanh vinh" },                      Array.Empty<string>()),
        ("Alleluia",       new[] { "alleluia", "halleluia", "hallelujah", "alleluya" }, Array.Empty<string>()),
        ("Dâng lễ",        new[] { "dang le", "offertory" },                      new[] { "dang" }),
        ("Hiệp lễ",        new[] { "hiep le", "communion" },                      new[] { "hiep" }),
        ("Kết lễ",         new[] { "ket le", "bai ket" },                         new[] { "ket" }),
        ("Lễ cưới",        new[] { "le cuoi", "hon phoi", "wedding" },            new[] { "cuoi" }),
        ("An táng",        new[] { "an tang", "cau hon", "funeral" },             Array.Empty<string>()),
        ("Chầu Thánh Thể", new[] { "chau thanh the", "chau le" },                 new[] { "chau" }),
        ("Kinh đọc",       new[] { "kinh doc" },                                  Array.Empty<string>()),
        ("Thông báo",      new[] { "thong bao" },                                 Array.Empty<string>()),
    };

    /// <summary>"Mùa-Chay_01/Nhập lễ" -> " mua chay 01 nhap le " (bỏ dấu, ký tự lạ thành khoảng trắng, có khoảng trắng hai đầu để so khớp nguyên từ).</summary>
    static string Words(string s)
    {
        var sb = new StringBuilder(" ");
        foreach (char ch in TextUtil.Plain(s)) sb.Append(char.IsLetterOrDigit(ch) ? ch : ' ');
        var t = string.Join(' ', sb.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries));
        return " " + t + " ";
    }

    static bool Has(string words, string phrase) => words.Contains(" " + phrase + " ", StringComparison.Ordinal);

    public static Suggestion Suggest(string path)
    {
        var folders = new List<string>();
        try
        {
            string? dir = Path.GetDirectoryName(Path.GetFullPath(path));
            while (!string.IsNullOrEmpty(dir) && folders.Count < 3)
            {
                string name = Path.GetFileName(dir);
                if (!string.IsNullOrEmpty(name)) folders.Add(name);
                dir = Path.GetDirectoryName(dir);
            }
        }
        catch { /* đường dẫn lạ thì chỉ xét tên file */ }

        var fileWords = Words(Path.GetFileNameWithoutExtension(path));
        var folderWords = folders.Select(Words).ToList();

        bool Match(string[] phrases, string[] folderOnly)
        {
            foreach (var p in phrases)
                if (Has(fileWords, p) || folderWords.Any(fw => Has(fw, p))) return true;
            foreach (var p in folderOnly)
                if (folderWords.Any(fw => fw == " " + p + " ")) return true;   // thư mục tên đúng một chữ đó
            return false;
        }

        var seasons = SeasonRules.Where(r => Match(r.Phrases, r.FolderOnly)).Select(r => r.Season).ToArray();
        var parts = PartRules.Where(r => Match(r.Phrases, r.FolderOnly)).Select(r => r.Part).ToArray();
        return new Suggestion(
            seasons.OrderBy(x => Array.IndexOf(SampleData.Seasons, x)).ToArray(),
            parts.OrderBy(x => Array.IndexOf(SampleData.Parts, x)).ToArray());
    }
}
