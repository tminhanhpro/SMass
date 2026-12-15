using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Xml.Linq;

namespace TrinhChieu.Services;

/// <summary>Đọc và sửa chữ của một slide ngay trong file .pptx, không cần PowerPoint.</summary>
public static class SlideEditor
{
    static readonly XNamespace A = "http://schemas.openxmlformats.org/drawingml/2006/main";
    static readonly XNamespace P = "http://schemas.openxmlformats.org/presentationml/2006/main";
    static readonly XNamespace R = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";

    public sealed record Line(int Index, string Text, bool OldFont);

    static XDocument Load(ZipArchive z, string name)
    {
        using var s = (z.GetEntry(name) ?? throw new InvalidDataException(Loc.T("File thiếu phần ") + name)).Open();
        return XDocument.Load(s, LoadOptions.PreserveWhitespace);
    }

    static string SlidePart(ZipArchive z, int slideId)
    {
        var id = Load(z, "ppt/presentation.xml").Descendants(P + "sldId")
            .FirstOrDefault(x => (string?)x.Attribute("id") == slideId.ToString())
            ?? throw new InvalidDataException(Loc.T("Không còn slide này trong file"));
        var rid = (string)id.Attribute(R + "id")!;
        var target = (string)Load(z, "ppt/_rels/presentation.xml.rels").Root!.Elements()
            .First(x => (string?)x.Attribute("Id") == rid).Attribute("Target")!;
        return target.StartsWith('/') ? target[1..] : "ppt/" + target;
    }

    static List<XElement> Paragraphs(XDocument d) =>
        d.Descendants(A + "p").Where(p => p.Elements(A + "r").Any()
            && !p.Ancestors().Any(x => x.Name.LocalName == "Fallback")).ToList();

    static string TextOf(XElement p) => string.Concat(p.Elements().Select(e =>
        e.Name == A + "br" ? "\n" : e.Name == A + "r" || e.Name == A + "fld" ? (string?)e.Element(A + "t") ?? "" : ""));

    static bool IsOldFont(XElement p) => p.Descendants(A + "latin").Any(f =>
    {
        var n = (string?)f.Attribute("typeface") ?? "";
        return n.StartsWith(".Vn", StringComparison.OrdinalIgnoreCase) || n.StartsWith("VNI", StringComparison.OrdinalIgnoreCase);
    });

    public static List<Line> Read(string path, int slideId)
    {
        using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        using var z = new ZipArchive(fs, ZipArchiveMode.Read);
        return Paragraphs(Load(z, SlidePart(z, slideId))).Select((p, i) => new Line(i, TextOf(p), IsOldFont(p))).ToList();
    }

    /// <summary>Mã SlideID các slide theo thứ tự trong file (không cần PowerPoint).</summary>
    public static List<int> SlideIds(string path)
    {
        using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        using var z = new ZipArchive(fs, ZipArchiveMode.Read);
        return Load(z, "ppt/presentation.xml").Descendants(P + "sldId")
            .Select(x => int.TryParse((string?)x.Attribute("id"), out var v) ? v : -1).Where(v => v >= 0).ToList();
    }

    public static double Aspect(string path)
    {
        using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        using var z = new ZipArchive(fs, ZipArchiveMode.Read);
        var size = Load(z, "ppt/presentation.xml").Descendants(P + "sldSz").First();
        return (double)size.Attribute("cx")! / (double)size.Attribute("cy")!;
    }

    /// <summary>13.2b: hộp của từng đoạn, cùng thứ tự với Read().</summary>
    public static List<TextBox01?> Boxes(string path, int slideId)
    {
        using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        using var z = new ZipArchive(fs, ZipArchiveMode.Read);
        var part = SlidePart(z, slideId);
        var size = Load(z, "ppt/presentation.xml").Descendants(P + "sldSz").First();
        var layoutPart = Related(z, part, "/slideLayout");
        var layout = layoutPart == null ? null : Load(z, layoutPart);
        var masterPart = layoutPart == null ? null : Related(z, layoutPart, "/slideMaster");
        var master = masterPart == null ? null : Load(z, masterPart);
        return Paragraphs(Load(z, part))
            .Select(p => BoxLocator.Locate(p, layout, master, (double)size.Attribute("cx")!, (double)size.Attribute("cy")!))
            .ToList();
    }

    static string? Related(ZipArchive z, string part, string kind)
    {
        int cut = part.LastIndexOf('/');
        var rels = part[..cut] + "/_rels/" + part[(cut + 1)..] + ".rels";
        if (z.GetEntry(rels) == null) return null;
        var target = (string?)Load(z, rels).Root!.Elements()
            .FirstOrDefault(x => ((string?)x.Attribute("Type"))?.EndsWith(kind) == true)?.Attribute("Target");
        return target == null ? null : new Uri(new Uri("http://x/" + part), target).AbsolutePath.TrimStart('/');
    }

    /// <summary>Ghi các dòng đã đổi. Sửa trên bản tạm rồi mới chép đè file gốc.</summary>
    public static void Write(string path, int slideId, IReadOnlyDictionary<int, string> changes)
    {
        var tmp = Path.Combine(Path.GetTempPath(), "smass-edit-" + Guid.NewGuid().ToString("N") + ".pptx");
        try
        {
            File.Copy(path, tmp);
            using (var z = ZipFile.Open(tmp, ZipArchiveMode.Update))
            {
                var part = SlidePart(z, slideId);
                var doc = Load(z, part);
                var ps = Paragraphs(doc);
                foreach (var (i, text) in changes)
                {
                    RunRewriter.Apply(ps[i], text);
                }
                z.GetEntry(part)!.Delete();
                using var s = z.CreateEntry(part).Open();
                doc.Save(s, SaveOptions.DisableFormatting);
            }
            File.Copy(tmp, path, true);
        }
        finally { try { File.Delete(tmp); } catch { } }
    }
}
