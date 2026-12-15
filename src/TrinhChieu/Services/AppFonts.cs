using Avalonia.Media;

namespace TrinhChieu.Services;

/// <summary>13.5a: font đóng gói trong app (Assets/Fonts), dùng cho giao diện và ô xem trước, không phụ thuộc máy.</summary>
public static class AppFonts
{
    /// <summary>Tên bộ font đóng gói ghi ở Program.BuildAvaloniaApp.</summary>
    public const string CollectionKey = "fonts:SMass";

    public const string Default = "Be Vietnam Pro";

    /// <summary>Các font có trong gói (tên đúng như ghi trong file font).</summary>
    public static readonly string[] Bundled = { Default };

    public static bool IsBundled(string? name) =>
        Bundled.Any(b => string.Equals(b, (name ?? "").Trim(), StringComparison.OrdinalIgnoreCase));

    /// <summary>13.5c: câu gợi ý khi danh sách font thiếu có font SMass đóng gói (rỗng nếu không có).</summary>
    public static string HintFor(IEnumerable<string> missing) =>
        missing.Any(IsBundled) ? Loc.T(" Font Be Vietnam Pro có sẵn trong SMass: vào Cài đặt > Giao diện > \"Cài bộ font của SMass\".") : "";

    /// <summary>Họ font để vẽ trong app: font đóng gói thì dùng bản đóng gói (máy chưa cài vẫn hiện đúng); tên khác thì dùng như cũ.</summary>
    public static FontFamily Family(string? name)
    {
        name = (name ?? "").Trim();
        if (name.Length == 0) name = Default;
        foreach (var b in Bundled)
            if (string.Equals(b, name, StringComparison.OrdinalIgnoreCase))
                return new FontFamily($"{CollectionKey}#{b}");
        return new FontFamily(name);
    }

    /// <summary>Kiểm tra dùng cho --smoke: font đóng gói nạp được và đúng họ font. Trả về chuỗi rỗng nếu đạt.</summary>
    public static string SelfTest()
    {
        var bad = new List<string>();
        foreach (var name in Bundled)
        {
            try
            {
                var tf = new Typeface(Family(name));
                if (!FontManager.Current.TryGetGlyphTypeface(tf, out var gt) || gt == null)
                    bad.Add($"{name}: không nạp được");
                else if (!string.Equals(gt.FamilyName, name, StringComparison.OrdinalIgnoreCase))
                    bad.Add($"{name}: nạp nhầm họ font \"{gt.FamilyName}\"");
            }
            catch (Exception ex) { bad.Add($"{name}: {ex.GetType().Name} {ex.Message}"); }
        }
        return string.Join("; ", bad);
    }
}
