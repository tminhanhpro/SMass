using System.IO.Compression;
using System.Xml;

namespace TrinhChieu.Services;

/// <summary>Bước 3.4: tìm font mà file .pptx dùng nhưng máy chưa cài. Đọc thẳng các file XML trong .pptx (slide, bản mẫu, bố cục, chủ đề), không cần PowerPoint.
/// Font đã nhúng trong file (embeddedFont) coi như có sẵn. File .ppt cũ (nhị phân) thì chưa kiểm tra được.</summary>
public static class FontChecker
{
    public sealed record Result(bool Checked, string[] Used, string[] Missing, string Note);

    const string NsA = "http://schemas.openxmlformats.org/drawingml/2006/main";
    const string NsP = "http://schemas.openxmlformats.org/presentationml/2006/main";

    // Font ký hiệu đi kèm Windows/Office, không tính là thiếu
    static readonly HashSet<string> Ignore = new(StringComparer.OrdinalIgnoreCase)
        { "Symbol", "Wingdings", "Wingdings 2", "Wingdings 3", "Webdings", "Marlett" };

    /// <summary>13.5d: trong danh sách font cần có, lọc ra font chưa cài trên máy (bỏ font ký hiệu của Windows/Office).</summary>
    public static List<string> MissingAmong(IEnumerable<string> needed, ISet<string> installed) =>
        needed.Where(f => !string.IsNullOrWhiteSpace(f) && !Ignore.Contains(f.Trim()) && !installed.Contains(f.Trim()))
            .Select(f => f.Trim()).Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(f => f, StringComparer.OrdinalIgnoreCase).ToList();

    public static Result Check(string path, ISet<string> installed)
    {
        if (!DeckKind.IsOpenXml(path))
            return new Result(false, Array.Empty<string>(), Array.Empty<string>(), Loc.T("File .ppt cũ chưa kiểm tra font được (cần mở bằng PowerPoint)"));
        try
        {
            var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var embedded = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var zip = new ZipArchive(fs, ZipArchiveMode.Read);
            foreach (var e in zip.Entries)
            {
                string n = e.FullName.Replace('\\', '/');
                if (!n.EndsWith(".xml", StringComparison.OrdinalIgnoreCase)) continue;
                bool theme = n.StartsWith("ppt/theme/", StringComparison.OrdinalIgnoreCase);
                bool content = n.StartsWith("ppt/slides/", StringComparison.OrdinalIgnoreCase)
                            || n.StartsWith("ppt/slideMasters/", StringComparison.OrdinalIgnoreCase)
                            || n.StartsWith("ppt/slideLayouts/", StringComparison.OrdinalIgnoreCase);
                bool pres = n.Equals("ppt/presentation.xml", StringComparison.OrdinalIgnoreCase);
                if (!theme && !content && !pres) continue;
                using var st = e.Open();
                using var xr = XmlReader.Create(st, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null });
                while (xr.Read())
                {
                    if (xr.NodeType != XmlNodeType.Element) continue;
                    string? face = xr.GetAttribute("typeface");
                    if (string.IsNullOrWhiteSpace(face) || face.StartsWith("+", StringComparison.Ordinal)) continue;
                    if (xr.NamespaceURI == NsP && xr.LocalName == "font" && pres) embedded.Add(face.Trim());
                    else if (xr.NamespaceURI == NsA && (xr.LocalName == "latin" || (!theme && (xr.LocalName == "ea" || xr.LocalName == "cs")))) used.Add(face.Trim());
                }
            }
            var missing = used.Where(f => !Ignore.Contains(f) && !embedded.Contains(f) && !installed.Contains(f)).OrderBy(f => f, StringComparer.OrdinalIgnoreCase).ToArray();
            return new Result(true, used.OrderBy(f => f, StringComparer.OrdinalIgnoreCase).ToArray(), missing, "");
        }
        catch (Exception ex)
        {
            Logger.Error("Kiểm tra font lỗi: " + path, ex);
            return new Result(false, Array.Empty<string>(), Array.Empty<string>(), Loc.T("Không đọc được file để kiểm tra font"));
        }
    }
}
