using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

namespace TrinhChieu.Services;

/// <summary>Bước 3.5: đọc chữ (lời bài hát) trong file .pptx để tìm theo lời. Đọc thẳng các file XML trong .pptx, không cần PowerPoint.
/// Chữ dùng font cũ (TCVN3, VNI) được đổi sang Unicode. File .ppt cũ (nhị phân) chưa đọc được lời (cần PowerPoint, làm cùng 5.8).</summary>
public static class DeckText
{
    /// <param name="Status">ok = có chữ; empty = không có chữ; ppt = file .ppt cũ chưa đọc được; error = file hỏng hoặc không phải pptx.</param>
    public sealed record Result(string Status, string Body);

    const string NsA = "http://schemas.openxmlformats.org/drawingml/2006/main";
    const int MaxChars = 120_000;
    static readonly Regex SlideName = new(@"^ppt/slides/slide(\d+)\.xml$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    public static Result Extract(string path)
    {
        if (!path.EndsWith(".pptx", StringComparison.OrdinalIgnoreCase)) return new Result("ppt", "");
        try
        {
            using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var zip = new ZipArchive(fs, ZipArchiveMode.Read);
            var themeKind = ThemeKind(zip);
            var slides = new List<(int N, ZipArchiveEntry E)>();
            foreach (var e in zip.Entries)
            {
                var m = SlideName.Match(e.FullName.Replace('\\', '/'));
                if (m.Success && int.TryParse(m.Groups[1].Value, out int n)) slides.Add((n, e));
            }
            slides.Sort((x, y) => x.N.CompareTo(y.N));
            var sb = new StringBuilder();
            foreach (var (_, e) in slides)
            {
                string t = SlideText(e, themeKind);
                if (t.Length > 0) sb.Append(t).Append("\n\n");
                if (sb.Length > MaxChars) break;
            }
            string body = sb.ToString().Trim();
            return new Result(body.Length == 0 ? "empty" : "ok", body);
        }
        catch (InvalidDataException)
        {
            Logger.Info("Không phải file pptx hợp lệ (bỏ qua việc đọc lời): " + path);
            return new Result("error", "");
        }
        catch (Exception ex)
        {
            Logger.Error("Đọc lời từ file lỗi: " + path, ex);
            return new Result("error", "");
        }
    }

    static XDocument Load(ZipArchiveEntry e)
    {
        using var st = e.Open();
        using var xr = XmlReader.Create(st, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null });
        return XDocument.Load(xr);
    }

    /// <summary>Font chữ mặc định của chủ đề (theme1.xml, mục minorFont): chữ không ghi font riêng dùng font này.</summary>
    static LegacyKind ThemeKind(ZipArchive zip)
    {
        try
        {
            var e = zip.GetEntry("ppt/theme/theme1.xml");
            if (e == null) return LegacyKind.None;
            XNamespace a = NsA;
            var face = (string?)Load(e).Descendants(a + "minorFont").Elements(a + "latin").Select(x => x.Attribute("typeface")).FirstOrDefault();
            return LegacyVietnamese.KindOfFont(face);
        }
        catch { return LegacyKind.None; }
    }

    static string SlideText(ZipArchiveEntry entry, LegacyKind themeKind)
    {
        XNamespace a = NsA;
        var doc = Load(entry);

        // Chữ không ghi font riêng: lấy font cũ đầu tiên thấy trong slide, không có thì theo chủ đề
        var slideKind = LegacyKind.None;
        foreach (var el in doc.Descendants())
        {
            if (el.Name.Namespace != a) continue;
            string ln = el.Name.LocalName;
            if (ln != "latin" && ln != "ea" && ln != "cs") continue;
            var k = LegacyVietnamese.KindOfFont((string?)el.Attribute("typeface"));
            if (k != LegacyKind.None) { slideKind = k; break; }
        }
        var fallback = slideKind != LegacyKind.None ? slideKind : themeKind;

        var sb = new StringBuilder();
        foreach (var p in doc.Descendants(a + "p"))
        {
            var line = new StringBuilder();
            foreach (var n in p.Elements())
            {
                if (n.Name == a + "br") { line.Append('\n'); continue; }
                if (n.Name != a + "r" && n.Name != a + "fld") continue;
                if (n.Name == a + "fld" && ((string?)n.Attribute("type") ?? "").StartsWith("slidenum", StringComparison.OrdinalIgnoreCase)) continue;   // số trang
                string text = (string?)n.Element(a + "t") ?? "";
                if (text.Length == 0) continue;
                string? face = (string?)n.Element(a + "rPr")?.Element(a + "latin")?.Attribute("typeface");
                var kind = string.IsNullOrWhiteSpace(face) || face.StartsWith("+", StringComparison.Ordinal) ? fallback : LegacyVietnamese.KindOfFont(face);
                line.Append(LegacyVietnamese.ToUnicode(text, kind));
            }
            string s = line.ToString().Trim();
            if (s.Length > 0) sb.Append(s).Append('\n');
        }
        return sb.ToString().TrimEnd();
    }

    /// <summary>Chỉ để tự kiểm tra: ghi một file .pptx tối thiểu, mỗi phần tử là một đoạn chữ với font cho trước.</summary>
    public static void WriteSample(string file, params (string Face, string Text)[] paragraphs)
    {
        using var fs = new FileStream(file, FileMode.Create);
        using var za = new ZipArchive(fs, ZipArchiveMode.Create);
        var en = za.CreateEntry("ppt/slides/slide1.xml");
        using var w = new StreamWriter(en.Open(), new UTF8Encoding(false));
        w.Write("<p:sld xmlns:a=\"" + NsA + "\" xmlns:p=\"http://schemas.openxmlformats.org/presentationml/2006/main\"><p:cSld><p:spTree><p:sp><p:txBody>");
        foreach (var (face, text) in paragraphs)
            w.Write("<a:p><a:r><a:rPr><a:latin typeface=\"" + face + "\"/></a:rPr><a:t>" + System.Security.SecurityElement.Escape(text) + "</a:t></a:r></a:p>");
        w.Write("</p:txBody></p:sp></p:spTree></p:cSld></p:sld>");
    }
}
