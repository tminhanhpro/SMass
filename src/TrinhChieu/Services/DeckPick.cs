using System.IO.Compression;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace TrinhChieu.Services;

/// <summary>12.5: chọn từng slide của một bài PowerPoint, lặp ĐK sau mỗi câu, ghi ra bản sao riêng của lễ.
/// Chỉ sắp lại/nhân bản slide trong gói pptx nên giữ nguyên thiết kế. File gốc không đổi.</summary>
public static class DeckPick
{
    public sealed record Slide(int Index, int Id, string Text, bool Refrain);

    static readonly XNamespace P = "http://schemas.openxmlformats.org/presentationml/2006/main";
    static readonly XNamespace R = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    static readonly XNamespace Rel = "http://schemas.openxmlformats.org/package/2006/relationships";
    static readonly XNamespace Ct = "http://schemas.openxmlformats.org/package/2006/content-types";
    static readonly Regex VerseHead = new(@"^\s*\d{1,2}\s*[.):/]");

    /// <summary>Các slide theo đúng thứ tự trình chiếu.</summary>
    public static List<Slide> Read(string path)
    {
        using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var zip = new ZipArchive(fs, ZipArchiveMode.Read);
        var theme = DeckText.ThemeKind(zip);
        var targets = Targets(Load(zip, "ppt/_rels/presentation.xml.rels"));
        return Load(zip, "ppt/presentation.xml").Descendants(P + "sldId").Select((s, i) =>
        {
            var entry = zip.GetEntry(targets[(string)s.Attribute(R + "id")!]) ?? throw new InvalidDataException(Loc.T("File thiếu slide"));
            string text = DeckText.SlideText(entry, theme);
            return new Slide(i, (int)s.Attribute("id")!, text, RefrainStore.LooksLikeRefrain(text));
        }).ToList();
    }

    /// <summary>Thứ tự slide sẽ chiếu (chỉ số trong slides). Lặp ĐK: lấy khối ĐK đầu tiên chèn sau mỗi câu;
    /// câu bắt đầu bằng số ("2.") có thể dài nhiều slide, slide trước câu 1 (tựa) không kèm ĐK.</summary>
    public static List<int> Arrange(IReadOnlyList<Slide> slides, IReadOnlySet<int> chosen, bool repeat)
    {
        var plain = slides.Where(s => chosen.Contains(s.Index)).Select(s => s.Index).ToList();
        if (!repeat) return plain;
        var block = slides.SkipWhile(s => !s.Refrain).TakeWhile(s => s.Refrain).ToList();
        var chorus = block.Where(s => chosen.Contains(s.Index)).Select(s => s.Index).ToList();
        var verses = slides.Where(s => !s.Refrain && chosen.Contains(s.Index)).ToList();
        if (chorus.Count == 0 || verses.Count == 0) return plain;

        var result = new List<int>();
        bool numbered = verses.Any(v => VerseHead.IsMatch(v.Text));
        bool inVerse = !numbered, chorusFirst = slides.TakeWhile(s => !VerseHead.IsMatch(s.Text)).Any(s => s.Refrain) && numbered
            || !numbered && slides[0].Refrain;
        bool started = false;
        for (int i = 0; i < verses.Count; i++)
        {
            if (numbered && VerseHead.IsMatch(verses[i].Text)) inVerse = true;
            if (inVerse && !started) { if (chorusFirst) result.AddRange(chorus); started = true; }
            result.Add(verses[i].Index);
            bool last = i == verses.Count - 1 || !numbered || VerseHead.IsMatch(verses[i + 1].Text);
            if (inVerse && last) result.AddRange(chorus);
        }
        return result;
    }

    /// <summary>Ghi bản sao chỉ gồm các slide theo order (được lặp). Trả về SlideID của từng slide trong bản mới.</summary>
    public static List<int> Create(string source, IReadOnlyList<int> order, string dest)
    {
        if (order.Count == 0) throw new ArgumentException(Loc.T("Chưa chọn slide nào"));
        File.Copy(source, dest, false);
        try
        {
            File.SetAttributes(dest, FileAttributes.Normal);
            using var zip = ZipFile.Open(dest, ZipArchiveMode.Update);
            var pres = Load(zip, "ppt/presentation.xml");
            var rels = Load(zip, "ppt/_rels/presentation.xml.rels");
            var types = Load(zip, "[Content_Types].xml");
            var targets = Targets(rels);
            var list = pres.Root!.Element(P + "sldIdLst")!;
            var old = list.Elements(P + "sldId").ToList();
            int maxId = old.Max(s => (int)s.Attribute("id")!);
            int part = zip.Entries.Select(e => Regex.Match(e.FullName, @"^ppt/slides/slide(\d+)\.xml$"))
                .Where(m => m.Success).Max(m => int.Parse(m.Groups[1].Value));

            var used = new HashSet<int>();
            var made = new List<XElement>();
            foreach (int i in order)
            {
                if (used.Add(i)) { made.Add(new XElement(old[i])); continue; }
                string from = targets[(string)old[i].Attribute(R + "id")!];
                string to = $"ppt/slides/slide{++part}.xml";
                Put(zip, to, Bytes(zip, from));
                if (zip.GetEntry(RelsOf(from)) != null)
                {
                    var x = Load(zip, RelsOf(from));
                    x.Root!.Elements().Where(IsNotes).Remove();   // ghi chú chỉ thuộc một slide
                    Save(zip, RelsOf(to), x);
                }
                var type = types.Root!.Elements(Ct + "Override").First(o => (string?)o.Attribute("PartName") == "/" + from);
                types.Root.Add(new XElement(Ct + "Override", new XAttribute("PartName", "/" + to), new XAttribute("ContentType", (string)type.Attribute("ContentType")!)));
                string rid = "rIdPick" + part;
                rels.Root!.Add(new XElement(Rel + "Relationship", new XAttribute("Id", rid),
                    new XAttribute("Type", R.NamespaceName + "/slide"), new XAttribute("Target", to[4..])));
                made.Add(new XElement(P + "sldId", new XAttribute("id", ++maxId), new XAttribute(R + "id", rid)));
            }

            for (int i = 0; i < old.Count; i++)
            {
                if (used.Contains(i)) continue;
                string rid = (string)old[i].Attribute(R + "id")!, name = targets[rid];
                if (zip.GetEntry(RelsOf(name)) != null)
                    foreach (var n in Load(zip, RelsOf(name)).Root!.Elements().Where(IsNotes))
                    {
                        string notes = "ppt/notesSlides/" + Path.GetFileName((string)n.Attribute("Target")!);
                        Drop(zip, types, notes);
                    }
                Drop(zip, types, name);
                rels.Root!.Elements().Where(e => (string?)e.Attribute("Id") == rid).Remove();
            }

            list.ReplaceNodes(made);
            // mục (section) và chiếu tuỳ chọn còn trỏ tới slide đã bỏ thì PowerPoint báo lỗi
            pres.Descendants(P + "custShowLst").Remove();
            pres.Descendants(P + "ext").Where(e => e.Elements().Any(c => c.Name.LocalName == "sectionLst")).ToList().Remove();
            pres.Descendants(P + "extLst").Where(e => !e.HasElements).ToList().Remove();
            Save(zip, "ppt/presentation.xml", pres);
            Save(zip, "ppt/_rels/presentation.xml.rels", rels);
            Save(zip, "[Content_Types].xml", types);
            return made.Select(s => (int)s.Attribute("id")!).ToList();
        }
        catch
        {
            try { File.Delete(dest); } catch { /* file dở dang không xoá được thì thôi */ }
            throw;
        }
    }

    static bool IsNotes(XElement e) => ((string?)e.Attribute("Type"))?.EndsWith("/notesSlide") == true;

    static void Drop(ZipArchive zip, XDocument types, string name)
    {
        zip.GetEntry(name)?.Delete();
        zip.GetEntry(RelsOf(name))?.Delete();
        types.Root!.Elements(Ct + "Override").Where(o => (string?)o.Attribute("PartName") == "/" + name).Remove();
    }

    static Dictionary<string, string> Targets(XDocument rels) => rels.Root!.Elements()
        .Where(e => (string?)e.Attribute("TargetMode") != "External")
        .ToDictionary(e => (string)e.Attribute("Id")!, e =>
        {
            string t = (string)e.Attribute("Target")!;
            return t.StartsWith('/') ? t[1..] : "ppt/" + t;
        });

    static string RelsOf(string part) => part.Insert(part.LastIndexOf('/') + 1, "_rels/") + ".rels";

    static byte[] Bytes(ZipArchive zip, string name)
    {
        using var s = (zip.GetEntry(name) ?? throw new InvalidDataException(Loc.T("File thiếu ") + name)).Open();
        var m = new MemoryStream();
        s.CopyTo(m);
        return m.ToArray();
    }

    static XDocument Load(ZipArchive zip, string name) => XDocument.Load(new MemoryStream(Bytes(zip, name)), LoadOptions.PreserveWhitespace);

    static void Put(ZipArchive zip, string name, byte[] data)
    {
        zip.GetEntry(name)?.Delete();
        using var s = zip.CreateEntry(name).Open();
        s.Write(data);
    }

    static void Save(ZipArchive zip, string name, XDocument doc)
    {
        var m = new MemoryStream();
        doc.Save(m, SaveOptions.DisableFormatting);
        Put(zip, name, m.ToArray());
    }
}
