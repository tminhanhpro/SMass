using System.IO.Compression;
using System.Xml;
using System.Xml.Linq;

namespace TrinhChieu.Services;

/// <summary>Bước 3.10: cảnh báo slide chữ quá nhỏ hoặc tràn khung. Đọc thẳng XML trong .pptx (không cần PowerPoint).
/// Đây là ƯỚC LƯỢNG: bề rộng chữ tính theo font Arial trung bình, nên slide sát mép có thể báo dư hoặc sót.
/// File .ppt cũ chưa kiểm tra được.</summary>
public static partial class SlideTextCheck
{
    /// <summary>Cỡ nhỏ nhất đọc được từ cuối nhà thờ, tính trên slide cao 540 pt (16:9 chuẩn). Slide cỡ khác thì quy đổi theo chiều cao.</summary>
    public const double MinPt = 28;

    public sealed record Issue(int Slide, bool TooSmall, bool Overflow, double SmallestPt)
    {
        public string Text => Loc.TF("slide {0}: ", Slide) + string.Join(", ", new[]
        {
            TooSmall ? Loc.TF("chữ nhỏ ({0} pt)", SmallestPt.ToString("0")) : "",
            Overflow ? Loc.T("có thể tràn khung") : "",
        }.Where(x => x.Length > 0));
    }

    public sealed record Result(bool Checked, IReadOnlyList<Issue> Issues);

    static readonly XNamespace A = "http://schemas.openxmlformats.org/drawingml/2006/main";
    static readonly XNamespace P = "http://schemas.openxmlformats.org/presentationml/2006/main";
    static readonly XNamespace R = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    static readonly XNamespace PR = "http://schemas.openxmlformats.org/package/2006/relationships";
    const double Emu = 12700;   // số EMU trong 1 pt

    public static Result Check(string path)
    {
        var none = new Result(false, Array.Empty<Issue>());
        if (!DeckKind.IsOpenXml(path)) return none;
        try
        {
            using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var zip = new ZipArchive(fs, ZipArchiveMode.Read);
            var cache = new Dictionary<string, XDocument?>();
            XDocument? Doc(string? name)
            {
                if (name == null) return null;
                if (cache.TryGetValue(name, out var d)) return d;
                var e = zip.GetEntry(name);
                if (e != null)
                {
                    using var st = e.Open();
                    using var xr = XmlReader.Create(st, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null });
                    d = XDocument.Load(xr);
                }
                return cache[name] = d;
            }

            var pres = Doc("ppt/presentation.xml");
            if (pres == null) return none;
            var size = pres.Root!.Element(P + "sldSz");
            double w = Num(size, "cx", 12192000) / Emu, h = Num(size, "cy", 6858000) / Emu;
            var rels = Rels(Doc, "ppt/presentation.xml");
            var issues = new List<Issue>();
            int n = 0;
            foreach (var id in pres.Root.Element(P + "sldIdLst")?.Elements(P + "sldId") ?? Enumerable.Empty<XElement>())
            {
                n++;
                if (!rels.TryGetValue((string?)id.Attribute(R + "id") ?? "", out var rel)) continue;
                var slide = Doc(rel.Target);
                if (slide == null || (string?)slide.Root!.Attribute("show") == "0") continue;   // slide ẩn không chiếu
                string? layoutName = Rels(Doc, rel.Target).Values.FirstOrDefault(x => x.Type.EndsWith("/slideLayout")).Target;
                var layout = Doc(layoutName);
                var master = layoutName == null ? null : Doc(Rels(Doc, layoutName).Values.FirstOrDefault(x => x.Type.EndsWith("/slideMaster")).Target);

                bool small = false, over = false;
                double smallest = double.MaxValue;
                foreach (var sp in slide.Descendants(P + "sp"))
                {
                    var body = sp.Element(P + "txBody");
                    if (body == null || !body.Descendants(A + "t").Any(t => t.Value.Trim().Length > 0)) continue;
                    var ph = sp.Element(P + "nvSpPr")?.Element(P + "nvPr")?.Element(P + "ph");
                    string type = (string?)ph?.Attribute("type") ?? "";
                    if (type is "sldNum" or "dt" or "ftr") continue;
                    var lph = Find(layout, ph);
                    var mph = Find(master, ph);
                    var r = Measure(sp, body, ph, lph, mph, master, pres, h);
                    if (r.Smallest < double.MaxValue) smallest = Math.Min(smallest, r.Smallest);
                    if (r.Smallest < MinPt * h / 540 - 0.01) small = true;

                    var xf = new[] { sp, lph, mph }.Select(s => s?.Element(P + "spPr")?.Element(A + "xfrm")).FirstOrDefault(x => x != null);
                    if (xf == null || sp.Ancestors(P + "grpSp").Any()) continue;   // khung trong nhóm dùng hệ toạ độ riêng: không đoán
                    double x = Num(xf.Element(A + "off"), "x", 0) / Emu, y = Num(xf.Element(A + "off"), "y", 0) / Emu;
                    double cx = Num(xf.Element(A + "ext"), "cx", 0) / Emu, cy = Num(xf.Element(A + "ext"), "cy", 0) / Emu;
                    if (cx <= 0 || cy <= 0) continue;
                    var (textW, textH, wrap, insW, insH, grows) = r.Layout(cx);
                    if (!wrap && textW > Math.Min(w, cx * 1.08)) over = true;
                    double need = textH + insH;
                    if (grows) { if (need > h - Math.Max(0, y) + h * 0.02) over = true; }
                    else if (need > cy * 1.08 + 2) over = true;
                }
                if (small || over) issues.Add(new Issue(n, small, over, smallest));
            }
            return new Result(true, issues);
        }
        catch (Exception ex)
        {
            Logger.Error("Kiểm tra cỡ chữ lỗi: " + path, ex);
            return none;
        }
    }

    static double Num(XElement? e, string name, double def) => double.TryParse((string?)e?.Attribute(name), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var v) ? v : def;

    /// <summary>Đọc file .rels của một phần: Id -> (đường dẫn đầy đủ trong gói, loại).</summary>
    static Dictionary<string, (string Target, string Type)> Rels(Func<string?, XDocument?> doc, string part)
    {
        int cut = part.LastIndexOf('/');
        string dir = part[..cut];
        var res = new Dictionary<string, (string, string)>();
        foreach (var r in doc($"{dir}/_rels/{part[(cut + 1)..]}.rels")?.Root?.Elements(PR + "Relationship") ?? Enumerable.Empty<XElement>())
        {
            string t = (string?)r.Attribute("Target") ?? "";
            var parts = t.StartsWith('/') ? new List<string>() : dir.Split('/').ToList();
            foreach (var seg in t.Split('/', StringSplitOptions.RemoveEmptyEntries))
                if (seg == "..") { if (parts.Count > 0) parts.RemoveAt(parts.Count - 1); }
                else if (seg != ".") parts.Add(seg);
            res[(string?)r.Attribute("Id") ?? ""] = (string.Join('/', parts), (string?)r.Attribute("Type") ?? "");
        }
        return res;
    }

    /// <summary>Khung giữ chỗ tương ứng ở bố cục hoặc bản mẫu (khớp theo idx, không có thì theo loại).</summary>
    static XElement? Find(XDocument? doc, XElement? ph)
    {
        if (doc == null || ph == null) return null;
        string idx = (string?)ph.Attribute("idx") ?? "", type = Family((string?)ph.Attribute("type"));
        var all = doc.Descendants(P + "sp").Select(s => (Sp: s, Ph: s.Element(P + "nvSpPr")?.Element(P + "nvPr")?.Element(P + "ph"))).Where(x => x.Ph != null).ToList();
        return (idx.Length > 0 ? all.FirstOrDefault(x => (string?)x.Ph!.Attribute("idx") == idx).Sp : null)
               ?? all.FirstOrDefault(x => Family((string?)x.Ph!.Attribute("type")) == type).Sp;
    }

    static string Family(string? type) => type is "title" or "ctrTitle" ? "title" : type is null or "" or "body" or "obj" or "subTitle" ? "body" : type;

    sealed record Para(List<(string Text, double Pt, bool Bold)> Runs, double Spacing);

    sealed record Measured(double Smallest, List<Para> Paras, XElement?[] Bodies)
    {
        public (double W, double H, bool Wrap, double InsW, double InsH, bool Grows) Layout(double boxW)
        {
            string? Attr(string name) => Bodies.Select(b => (string?)b?.Attribute(name)).FirstOrDefault(v => v != null);
            double Ins(string name, double def) => double.TryParse(Attr(name), out var v) ? v / Emu : def;
            double insW = Ins("lIns", 7.2) + Ins("rIns", 7.2), insH = Ins("tIns", 3.6) + Ins("bIns", 3.6);
            bool wrap = Attr("wrap") != "none";
            bool grows = Bodies.Any(b => b?.Element(A + "spAutoFit") != null);
            double avail = wrap ? Math.Max(1, boxW - insW) : double.MaxValue;
            double maxW = 0, total = 0;
            foreach (var p in Paras)
            {
                double line = 0, lineSize = 0, fallback = p.Runs.Count > 0 ? p.Runs[0].Pt : 18;
                void Flush() { total += (lineSize > 0 ? lineSize : fallback) * 1.2 * p.Spacing; maxW = Math.Max(maxW, line); line = 0; lineSize = 0; }
                foreach (var (text, pt, bold) in p.Runs)
                {
                    var rows = text.Split('\n');
                    for (int i = 0; i < rows.Length; i++)
                    {
                        if (i > 0) Flush();
                        var words = rows[i].Split(' ');
                        for (int k = 0; k < words.Length; k++)
                        {
                            double ww = Width(words[k], pt, bold), space = k > 0 ? Width(" ", pt, bold) : 0;
                            if (line > 0 && line + space + ww > avail) { Flush(); space = 0; }
                            line += space + ww;
                            lineSize = Math.Max(lineSize, pt);
                        }
                    }
                }
                Flush();
            }
            return (maxW, total, wrap, insW, insH, grows);
        }
    }

    static double Width(string s, double pt, bool bold)
    {
        double em = 0;
        foreach (char c in s.Normalize(System.Text.NormalizationForm.FormC))
            em += c == ' ' ? 0.28 : "iíìỉĩịljtfr.,:;'!|()".IndexOf(c) >= 0 ? 0.3 : "mwMW".IndexOf(c) >= 0 ? 0.83 : char.IsUpper(c) ? 0.68 : 0.53;
        return em * pt * (bold ? 1.06 : 1);
    }

    static Measured Measure(XElement sp, XElement body, XElement? ph, XElement? lph, XElement? mph, XDocument? master, XDocument pres, double slideH)
    {
        var bodies = new[] { sp, lph, mph }.Select(s => s?.Element(P + "txBody")?.Element(A + "bodyPr")).ToArray();
        var fit = bodies[0]?.Element(A + "normAutofit");
        double scale = Num(fit, "fontScale", 100000) / 100000, reduce = Num(fit, "lnSpcReduction", 0) / 100000;
        string styleName = ph == null ? "otherStyle" : Family((string?)ph.Attribute("type")) == "title" ? "titleStyle" : "bodyStyle";
        var lists = new[] { sp, lph, mph }.Select(s => s?.Element(P + "txBody")?.Element(A + "lstStyle"))
            .Append(master?.Root?.Element(P + "txStyles")?.Element(P + styleName))
            .Append(pres.Root?.Element(P + "defaultTextStyle")).ToList();

        var paras = new List<Para>();
        double smallest = double.MaxValue;
        foreach (var p in body.Elements(A + "p"))
        {
            var pPr = p.Element(A + "pPr");
            int lvl = (int)Num(pPr, "lvl", 0);
            var levels = new[] { pPr }.Concat(lists.Select(l => l?.Element(A + $"lvl{lvl + 1}pPr"))).ToList();
            var defs = levels.Select(l => l?.Element(A + "defRPr")).ToList();
            double baseSz = defs.Select(d => Num(d, "sz", 0)).FirstOrDefault(v => v > 0, 1800);
            var pct = levels.Select(l => l?.Element(A + "lnSpc")?.Element(A + "spcPct")).FirstOrDefault(x => x != null);
            double spacing = Math.Max(0.5, Num(pct, "val", 100000) / 100000 - reduce);
            var runs = new List<(string, double, bool)>();
            foreach (var r in p.Elements())
            {
                if (r.Name == A + "br") { runs.Add(("\n", baseSz / 100 * scale, false)); continue; }
                if (r.Name != A + "r" && r.Name != A + "fld") continue;
                var rPr = r.Element(A + "rPr");
                double pt = Num(rPr, "sz", baseSz) / 100 * scale;
                string text = (string?)r.Element(A + "t") ?? "";
                bool bold = (string?)rPr?.Attribute("b") is "1" or "true";
                runs.Add((text, pt, bold));
                if (text.Count(char.IsLetterOrDigit) >= 3) smallest = Math.Min(smallest, pt);   // bỏ qua ký hiệu lẻ, số câu
            }
            if (runs.Count == 0) runs.Add(("", Num(p.Element(A + "endParaRPr"), "sz", baseSz) / 100 * scale, false));
            paras.Add(new Para(runs, spacing));
        }
        return new Measured(smallest, paras, bodies);
    }

    /// <summary>Chạy thử trên file tạm: slide do app tạo phải đạt; chữ nhỏ và chữ quá nhiều phải bị báo đúng số slide.</summary>
    public static void SelfTest(Action<string, bool> check)
    {
        string dir = Path.Combine(Path.GetTempPath(), "SMass", "cotest-" + Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(dir);
            string good = Path.Combine(dir, "tot.pptx"), bad = Path.Combine(dir, "xau.pptx");
            PptxWriter.Write(good, new List<LyricSplitter.Slide>
            {
                new("Tựa bài", "Đêm Thánh Vô Cùng", false),
                new("Câu 1", "Đêm thánh vô cùng, giây phút tưng bừng\nĐất với trời se chữ đồng\nĐêm nay Chúa Con thần thánh tôn thờ\nCanh khuya giáng sinh trong chốn hang lừa", false),
            });
            var ok = Check(good);
            check("cỡ chữ: slide do app tạo không bị cảnh báo", ok.Checked && ok.Issues.Count == 0);

            PptxWriter.Write(bad, new List<LyricSplitter.Slide> { new("Câu 1", "Bài bình thường", false), new("Câu 2", "Chữ này nhỏ", false), new("Câu 3", "Chữ quá nhiều", false) });
            using (var zip = ZipFile.Open(bad, ZipArchiveMode.Update))
            {
                void Edit(string name, Func<string, string> f)
                {
                    var e = zip.GetEntry(name)!; string t;
                    using (var rd = new StreamReader(e.Open())) t = rd.ReadToEnd();
                    e.Delete();
                    using var wr = new StreamWriter(zip.CreateEntry(name).Open()); wr.Write(f(t));
                }
                Edit("ppt/slides/slide2.xml", t => System.Text.RegularExpressions.Regex.Replace(t, "sz=\"\\d+\"", "sz=\"1600\""));
                Edit("ppt/slides/slide3.xml", t => t.Replace("Chữ quá nhiều", string.Concat(Enumerable.Repeat("Chữ quá nhiều trong một khung ", 30))));
            }
            var r = Check(bad);
            check("cỡ chữ: báo đúng slide 2 chữ nhỏ và slide 3 tràn khung", r.Issues.Count == 2
                && r.Issues[0] is { Slide: 2, TooSmall: true, Overflow: false } && r.Issues[1] is { Slide: 3, Overflow: true });
            check("cỡ chữ: file .ppt cũ báo chưa kiểm tra được", !Check("x.ppt").Checked);
        }
        finally { try { Directory.Delete(dir, true); } catch { /* thư mục tạm */ } }
    }
}
