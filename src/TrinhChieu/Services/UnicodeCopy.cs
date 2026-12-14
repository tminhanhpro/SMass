using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Xml.Linq;

namespace TrinhChieu.Services;

/// <summary>12.17: chép bài thành file mới, đổi chữ VNI/TCVN3 sang Unicode. File gốc không bị đụng.</summary>
public static class UnicodeCopy
{
    static readonly XNamespace A = "http://schemas.openxmlformats.org/drawingml/2006/main";

    /// <summary>Trả về đường dẫn file mới và số đoạn chữ đã đổi; không có chữ font cũ thì Path = null.</summary>
    public static (string? Path, int Runs) Make(string source)
    {
        var dir = System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(source))!;
        var name = System.IO.Path.GetFileNameWithoutExtension(source);
        var target = System.IO.Path.Combine(dir, name + " (Unicode).pptx");
        for (int n = 2; File.Exists(target); n++) target = System.IO.Path.Combine(dir, $"{name} (Unicode {n}).pptx");

        var tmp = target + ".tmp";
        int count = 0;
        try
        {
            File.Copy(source, tmp, true);
            using (var z = ZipFile.Open(tmp, ZipArchiveMode.Update))
            {
                foreach (var part in z.Entries.Select(e => e.FullName)
                             .Where(p => p.StartsWith("ppt/slides/slide") && p.EndsWith(".xml")).ToList())
                {
                    XDocument doc;
                    using (var s = z.GetEntry(part)!.Open()) doc = XDocument.Load(s, LoadOptions.PreserveWhitespace);
                    int before = count;
                    foreach (var run in doc.Descendants(A + "r"))
                    {
                        var style = run.Element(A + "rPr");
                        var kind = LegacyVietnamese.KindOfFont((string?)style?.Element(A + "latin")?.Attribute("typeface"));
                        if (kind == LegacyKind.None || run.Element(A + "t") is not { } t) continue;
                        t.Value = LegacyVietnamese.ToUnicode(t.Value, kind);
                        foreach (var f in style!.Elements().Where(x => x.Name == A + "latin" || x.Name == A + "ea" || x.Name == A + "cs" || x.Name == A + "sym"))
                            f.ReplaceAttributes(new XAttribute("typeface", "Arial"));
                        count++;
                    }
                    if (count == before) continue;
                    z.GetEntry(part)!.Delete();
                    using var o = z.CreateEntry(part).Open();
                    doc.Save(o, SaveOptions.DisableFormatting);
                }
            }
            if (count == 0) return (null, 0);
            File.Move(tmp, target);
            return (target, count);
        }
        finally { if (File.Exists(tmp)) File.Delete(tmp); }
    }
}
