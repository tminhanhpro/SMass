namespace TrinhChieu.Services;

public enum LegacyKind { None, Tcvn3, Vni }

/// <summary>Bước 3.5: nhận và đổi chữ gõ bằng font tiếng Việt cũ (TCVN3 / ABC: font ".Vn..."; VNI-Windows: font "VNI-...") sang Unicode.
/// Trong file .pptx, chữ của các font này được lưu thành các ký tự Latin lạ (ví dụ "hép møt tÕt" là "hộp mứt tết"); chỉ khi biết tên font mới đổi được.</summary>
public static class LegacyVietnamese
{
    static readonly Dictionary<char, string> Tcvn = BuildSingle(LegacyTables.Tcvn3);
    static readonly Dictionary<string, string> Vni2 = LegacyTables.Vni.Where(e => e.From.Length == 2).ToDictionary(e => e.From, e => e.To);
    static readonly Dictionary<char, string> Vni1 = BuildSingle(LegacyTables.Vni.Where(e => e.From.Length == 1));

    static Dictionary<char, string> BuildSingle(IEnumerable<(string From, string To)> table)
    {
        var d = new Dictionary<char, string>();
        foreach (var (from, to) in table) d[from[0]] = to;
        return d;
    }

    /// <summary>Tên font -> loại bảng mã. ".VnTime", ".VnArial"... là TCVN3; "VNI-Times", "VNI-Helve"... là VNI. Font khác (kể cả Unicode như Arial) là None.</summary>
    public static LegacyKind KindOfFont(string? face)
    {
        if (string.IsNullOrWhiteSpace(face)) return LegacyKind.None;
        string f = face.Trim();
        if (f.StartsWith(".Vn", StringComparison.OrdinalIgnoreCase)) return LegacyKind.Tcvn3;
        if (f.StartsWith("VNI", StringComparison.OrdinalIgnoreCase)) return LegacyKind.Vni;
        return LegacyKind.None;
    }

    /// <summary>Chữ đã là Unicode tiếng Việt (có ă â ê ô ơ ư đ hoặc chữ có dấu nằm ngoài Latin-1)? Khi đó không đổi nữa, kể cả khi font ghi là font cũ.
    /// Chữ TCVN3 và VNI chỉ gồm ký tự Latin-1 nên không bao giờ rơi vào các khoảng này.</summary>
    public static bool LooksUnicode(string s)
    {
        foreach (char c in s)
            if ((c >= '\u0100' && c <= '\u024F') || (c >= '\u1E00' && c <= '\u1EFF')) return true;
        return false;
    }

    public static string ToUnicode(string s, LegacyKind kind)
    {
        if (kind == LegacyKind.None || s.Length == 0 || LooksUnicode(s)) return s;
        var sb = new System.Text.StringBuilder(s.Length);
        if (kind == LegacyKind.Tcvn3)
        {
            foreach (char c in s) sb.Append(Tcvn.TryGetValue(c, out var r) ? r : c.ToString());
            return sb.ToString();
        }
        int i = 0;
        while (i < s.Length)
        {
            if (i + 1 < s.Length && Vni2.TryGetValue(s.Substring(i, 2), out var two)) { sb.Append(two); i += 2; continue; }
            sb.Append(Vni1.TryGetValue(s[i], out var one) ? one : s[i].ToString());
            i++;
        }
        return sb.ToString();
    }
}
