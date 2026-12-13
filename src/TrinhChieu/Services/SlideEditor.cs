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
        using var s = (z.GetEntry(name) ?? throw new InvalidDataException("File thiếu phần " + name)).Open();
        return XDocument.Load(s, LoadOptions.PreserveWhitespace);
    }

    static string SlidePart(ZipArchive z, int slideId)
    {
        var id = Load(z, "ppt/presentation.xml").Descendants(P + "sldId")
            .FirstOrDefault(x => (string?)x.Attribute("id") == slideId.ToString())
            ?? throw new InvalidDataException("Không còn slide này trong file");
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
                    var p = ps[i];
                    var style = p.Elements(A + "r").First().Element(A + "rPr");
                    p.Elements().Where(e => e.Name == A + "r" || e.Name == A + "br" || e.Name == A + "fld").Remove();
                    var nodes = new List<XElement>();
                    var parts = text.Replace("\r", "").Split('\n');
                    for (int k = 0; k < parts.Length; k++)
                    {
                        if (k > 0) nodes.Add(new XElement(A + "br", style == null ? null : new XElement(style)));
                        nodes.Add(new XElement(A + "r", style == null ? null : new XElement(style),
                            new XElement(A + "t", new string(parts[k].Where(System.Xml.XmlConvert.IsXmlChar).ToArray()))));
                    }
                    if (p.Element(A + "endParaRPr") is { } end) end.AddBeforeSelf(nodes);
                    else p.Add(nodes);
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
