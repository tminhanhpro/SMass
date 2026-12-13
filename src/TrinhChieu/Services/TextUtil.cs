using System.Globalization;
using System.Text;

namespace TrinhChieu.Services;

/// <summary>Xử lý chữ dùng chung. Plain() bỏ dấu tiếng Việt để tìm "gõ không dấu" (bước 3.5 sẽ dùng).</summary>
public static class TextUtil
{
    /// <summary>"Đêm Thánh Vô Cùng" -> "dem thanh vo cung": chữ thường, bỏ dấu, đ thành d, gộp khoảng trắng.</summary>
    public static string Plain(string? s)
    {
        if (string.IsNullOrWhiteSpace(s)) return "";
        var d = s.Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(d.Length);
        foreach (var ch in d)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) == UnicodeCategory.NonSpacingMark) continue;
            sb.Append(ch switch { 'đ' => 'd', 'Đ' => 'D', 'ð' => 'd', 'Ð' => 'D', _ => ch });
        }
        var t = sb.ToString().Normalize(NormalizationForm.FormC).ToLowerInvariant();
        return string.Join(' ', t.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
    }

    /// <summary>Tên bài gợi ý từ tên file: bỏ đuôi, "_" thành khoảng trắng, gộp khoảng trắng. "Dem_Thanh  Vo Cung.pptx" -> "Dem Thanh Vo Cung".</summary>
    public static string TitleFromFileName(string path)
    {
        string name = Path.GetFileNameWithoutExtension(path).Replace('_', ' ');
        name = string.Join(' ', name.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        return name.Length == 0 ? "Bài không tên" : name;
    }
}
