using System.IO.Compression;
using System.Xml.Linq;

namespace TrinhChieu.Services;

/// <summary>Xử lý khi chữ tràn khung (dùng cùng bộ đo ước lượng với "Kiểm tra trước lễ", nên slide đã xử lý xong sẽ không bị báo tràn nữa):
/// 1) ShrinkToFit: thu nhỏ cỡ chữ của hộp bị tràn cho vừa khung.
/// 2) SplitToNewSlides: giữ phần vừa khung ở slide cũ, đưa phần tràn sang slide mới liền sau (cùng bố cục, cùng nền, cùng định dạng).
/// Cả hai sửa trên bản tạm rồi mới chép đè file gốc.</summary>
public static partial class SlideTextCheck
{
    /// <param name="Ok">true = đã sửa và đã ghi file; false = không đổi gì (Message nói lý do).</param>
    public sealed record FitResult(bool Ok, string Message, int NewSlides = 0, double Scale = 1);

    static readonly XNamespace CT = "http://schemas.openxmlformats.org/package/2006/content-types";
    static readonly XNamespace P14 = "http://schemas.microsoft.com/office/powerpoint/2010/main";

    sealed class Ctx
    {
        public XDocument Pres = null!, Slide = null!;
        public XDocument? Layout, Master;
        public string Part = "";
        public double W, H;
    }

    sealed record ShapeInfo(XElement Sp, XElement? Ph, XElement? Lph, XElement? Mph, double X, double Y, double Cx, double Cy);

    sealed record Cut(int Para, int Child, int Offset, int Kind);   // Kind: 0 = đầu đoạn, 1 = chỗ xuống dòng (br), 2 = giữa câu (tại khoảng trắng)

    static XDocument LoadDoc(ZipArchive z, string name)
    {
        var e = z.GetEntry(name) ?? throw new InvalidDataException(Loc.T("File thiếu phần ") + name);
        using var st = e.Open();
        return XDocument.Load(st, LoadOptions.PreserveWhitespace);
    }

    static void SaveDoc(ZipArchive z, string name, XDocument doc)
    {
        z.GetEntry(name)?.Delete();
        using var s = z.CreateEntry(name).Open();
        doc.Save(s, SaveOptions.DisableFormatting);
    }

    static Ctx OpenCtx(ZipArchive z, int slideId)
    {
        Func<string?, XDocument?> doc = n => n != null && z.GetEntry(n) != null ? LoadDoc(z, n) : null;
        var c = new Ctx { Pres = LoadDoc(z, "ppt/presentation.xml") };
        var rels = Rels(doc, "ppt/presentation.xml");
        var sid = c.Pres.Root!.Element(P + "sldIdLst")?.Elements(P + "sldId").FirstOrDefault(x => (string?)x.Attribute("id") == slideId.ToString())
                  ?? throw new InvalidDataException(Loc.T("Không còn slide này trong file"));
        c.Part = rels[(string)sid.Attribute(R + "id")!].Target;
        c.Slide = LoadDoc(z, c.Part);
        string? layoutName = Rels(doc, c.Part).Values.FirstOrDefault(x => x.Type.EndsWith("/slideLayout")).Target;
        c.Layout = doc(layoutName);
        c.Master = layoutName == null ? null : doc(Rels(doc, layoutName).Values.FirstOrDefault(x => x.Type.EndsWith("/slideMaster")).Target);
        var size = c.Pres.Root.Element(P + "sldSz");
        c.W = Num(size, "cx", 12192000) / Emu;
        c.H = Num(size, "cy", 6858000) / Emu;
        return c;
    }

    /// <summary>Các hộp chữ của slide (bỏ số trang, ngày, chân trang, hộp trong nhóm, hộp không rõ vị trí), giống bộ kiểm tra.</summary>
    static List<ShapeInfo> TextShapes(Ctx c)
    {
        var list = new List<ShapeInfo>();
        foreach (var sp in c.Slide.Descendants(P + "sp"))
        {
            var body = sp.Element(P + "txBody");
            if (body == null || !body.Descendants(A + "t").Any(t => t.Value.Trim().Length > 0)) continue;
            if (sp.Ancestors(P + "grpSp").Any()) continue;
            var ph = sp.Element(P + "nvSpPr")?.Element(P + "nvPr")?.Element(P + "ph");
            string type = (string?)ph?.Attribute("type") ?? "";
            if (type is "sldNum" or "dt" or "ftr") continue;
            var lph = Find(c.Layout, ph);
            var mph = Find(c.Master, ph);
            var xf = new[] { sp, lph, mph }.Select(s => s?.Element(P + "spPr")?.Element(A + "xfrm")).FirstOrDefault(x => x != null);
            if (xf == null) continue;
            double x = Num(xf.Element(A + "off"), "x", 0) / Emu, y = Num(xf.Element(A + "off"), "y", 0) / Emu;
            double cx = Num(xf.Element(A + "ext"), "cx", 0) / Emu, cy = Num(xf.Element(A + "ext"), "cy", 0) / Emu;
            if (cx <= 0 || cy <= 0) continue;
            list.Add(new ShapeInfo(sp, ph, lph, mph, x, y, cx, cy));
        }
        return list;
    }

    /// <summary>Đo thử một nội dung chữ trong hộp này (trên bản sao, không đụng file).</summary>
    static Measured Trial(ShapeInfo si, XElement body, Ctx c)
    {
        var sp = new XElement(si.Sp);
        var nb = new XElement(body);
        sp.Element(P + "txBody")!.ReplaceWith(nb);
        return Measure(sp, nb, si.Ph, si.Lph, si.Mph, c.Master, c.Pres, c.H);
    }

    static (bool Fits, double Smallest) FitOf(ShapeInfo si, XElement body, Ctx c)
    {
        var r = Trial(si, body, c);
        var (textW, textH, wrap, _, insH, grows) = r.Layout(si.Cx);
        double need = textH + insH;
        double avail = grows ? c.H - Math.Max(0, si.Y) : si.Cy;
        bool fits = need <= avail + 0.5 && (wrap || textW <= Math.Min(c.W, si.Cx * 1.08));
        return (fits, r.Smallest);
    }

    // ---------- 1) thu nhỏ chữ ----------

    static string Sz(double pt) => Math.Max(600, (int)(Math.Floor(pt * 2) * 50)).ToString();   // đơn vị 1/100 pt, làm tròn xuống nửa pt

    static void SetSize(XElement node, double pt)
    {
        var rPr = node.Element(A + "rPr");
        if (rPr == null) { rPr = new XElement(A + "rPr"); node.AddFirst(rPr); }
        rPr.SetAttributeValue("sz", Sz(pt));
    }

    /// <summary>Bản sao của nội dung chữ với cỡ chữ đã nhân hệ số s và ghi thẳng vào từng đoạn chữ (bỏ "tự co chữ" cũ để khỏi co hai lần).</summary>
    static XElement Bake(ShapeInfo si, XElement body, Ctx c, double s)
    {
        var m = Measure(si.Sp, body, si.Ph, si.Lph, si.Mph, c.Master, c.Pres, c.H);
        var b = new XElement(body);
        var paras = b.Elements(A + "p").ToList();
        for (int i = 0; i < paras.Count && i < m.Paras.Count; i++)
        {
            var runs = m.Paras[i].Runs;
            int k = 0;
            foreach (var node in paras[i].Elements().ToList())
            {
                if (node.Name != A + "br" && node.Name != A + "r" && node.Name != A + "fld") continue;
                if (k >= runs.Count) break;
                SetSize(node, runs[k].Pt * s);
                k++;
            }
            var end = paras[i].Element(A + "endParaRPr");
            if (end != null && runs.Count > 0) end.SetAttributeValue("sz", Sz(runs[runs.Count - 1].Pt * s));
        }
        b.Element(A + "bodyPr")?.Element(A + "normAutofit")?.ReplaceWith(new XElement(A + "noAutofit"));
        return b;
    }

    static (XElement Body, double Scale, bool Fits) Shrink(ShapeInfo si, XElement body, Ctx c)
    {
        XElement last = body;
        double used = 1;
        for (double s = 0.96; s >= 0.299; s -= 0.04)
        {
            last = Bake(si, body, c, s);
            used = s;
            if (FitOf(si, last, c).Fits) return (last, s, true);
        }
        return (last, used, false);
    }

    /// <summary>Thu nhỏ chữ của mọi hộp bị tràn trên slide cho vừa khung, rồi ghi file.</summary>
    public static FitResult ShrinkToFit(string path, int slideId) => Edit(path, slideId, (z, c) =>
    {
        int n = 0, stillOver = 0;
        var originals = new XElement("shapes");
        double scale = 1, smallest = double.MaxValue;
        foreach (var si in TextShapes(c))
        {
            var body = si.Sp.Element(P + "txBody")!;
            if (FitOf(si, body, c).Fits) continue;
            var (baked, s, fits) = Shrink(si, body, c);
            originals.Add(new XElement("shape", new XAttribute("id", ShapeId(si.Sp)), new XElement(body)));
            body.ReplaceWith(baked);
            n++;
            if (!fits) stillOver++;
            scale = Math.Min(scale, s);
            smallest = Math.Min(smallest, FitOf(si, baked, c).Smallest);
        }
        if (n == 0) return new FitResult(false, Loc.T("Slide này không có chữ tràn khung."));
        SaveDoc(z, c.Part, c.Slide);
        RememberOriginal(path, slideId, originals);
        string msg = Loc.TF("Đã thu nhỏ chữ cho vừa khung (còn khoảng {0}% cỡ cũ) và lưu file.", (int)Math.Round(scale * 100));
        if (stillOver > 0) msg += " " + Loc.T("Chữ quá nhiều nên đã thu hết mức mà vẫn chưa vừa: hãy rút ngắn chữ hoặc tách sang slide mới.");
        else if (smallest < MinPt * c.H / 540 - 0.01) msg += " " + Loc.TF("Chữ còn khoảng {0} pt, cuối nhà thờ có thể khó đọc.", smallest.ToString("0"));
        return new FitResult(true, msg, 0, scale);
    });

    // ---------- khôi phục cỡ chữ sau khi thu nhỏ ----------

    static string ShapeId(XElement sp) => (string?)sp.Element(P + "nvSpPr")?.Element(P + "cNvPr")?.Attribute("id") ?? "";

    static string OriginalFile(string path, int slideId)
    {
        var hash = System.Security.Cryptography.SHA1.HashData(System.Text.Encoding.UTF8.GetBytes(Path.GetFullPath(path).ToLowerInvariant()));
        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "TrinhChieu", "shrink", Convert.ToHexString(hash) + "-" + slideId + ".xml");
    }

    public static bool HasOriginalSize(string path, int slideId) => File.Exists(OriginalFile(path, slideId));

    /// <summary>Chỉ giữ bản ĐẦU TIÊN của mỗi hộp, để thu nhỏ nhiều lần vẫn về được cỡ gốc.</summary>
    static void RememberOriginal(string path, int slideId, XElement shapes)
    {
        try
        {
            var file = OriginalFile(path, slideId);
            var all = File.Exists(file) ? XElement.Load(file, LoadOptions.PreserveWhitespace) : new XElement("shapes");
            foreach (var s in shapes.Elements())
                if (!all.Elements().Any(o => (string?)o.Attribute("id") == (string?)s.Attribute("id"))) all.Add(s);
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            all.Save(file, SaveOptions.DisableFormatting);
        }
        catch (Exception ex) { Logger.Error("Không nhớ được cỡ chữ cũ", ex); }
    }

    /// <summary>Trả cỡ chữ (và kiểu tự co) về như trước khi thu nhỏ. Chữ đã sửa sau đó được giữ nguyên, chỉ đổi cỡ.</summary>
    public static FitResult RestoreSize(string path, int slideId)
    {
        var file = OriginalFile(path, slideId);
        if (!File.Exists(file)) return new FitResult(false, Loc.T("Slide này không có cỡ chữ cũ để khôi phục."));
        var res = Edit(path, slideId, (z, c) =>
        {
            int n = 0;
            foreach (var saved in XElement.Load(file, LoadOptions.PreserveWhitespace).Elements("shape"))
            {
                var sp = c.Slide.Descendants(P + "sp").FirstOrDefault(x => ShapeId(x) == (string?)saved.Attribute("id"));
                var now = sp?.Element(P + "txBody");
                var old = saved.Element(P + "txBody");
                if (now == null || old == null) continue;
                var oldParas = old.Elements(A + "p").ToList();
                var nowParas = now.Elements(A + "p").ToList();
                for (int i = 0; i < nowParas.Count && oldParas.Count > 0; i++)
                {
                    var op = oldParas[Math.Min(i, oldParas.Count - 1)];
                    static bool IsRun(XElement e) => e.Name == A + "r" || e.Name == A + "br" || e.Name == A + "fld";
                    var oldRuns = op.Elements().Where(IsRun).ToList();
                    var runs = nowParas[i].Elements().Where(IsRun).ToList();
                    for (int k = 0; k < runs.Count && oldRuns.Count > 0; k++)
                        CopySize(oldRuns[Math.Min(k, oldRuns.Count - 1)].Element(A + "rPr"), runs[k], "rPr");
                    var end = nowParas[i].Element(A + "endParaRPr");
                    end?.SetAttributeValue("sz", (string?)op.Element(A + "endParaRPr")?.Attribute("sz"));
                }
                if (old.Element(A + "bodyPr") is { } bp) now.Element(A + "bodyPr")?.ReplaceWith(new XElement(bp));
                n++;
            }
            if (n == 0) return new FitResult(false, Loc.T("Slide này không có cỡ chữ cũ để khôi phục."));
            SaveDoc(z, c.Part, c.Slide);
            return new FitResult(true, Loc.T("Đã khôi phục cỡ chữ ban đầu và lưu file."));
        });
        if (res.Ok) try { File.Delete(file); } catch { /* lần sau ghi đè */ }
        return res;

        static void CopySize(XElement? from, XElement node, string name)
        {
            var rPr = node.Element(A + name);
            string? sz = (string?)from?.Attribute("sz");
            if (rPr == null) { if (sz == null) return; rPr = new XElement(A + name); node.AddFirst(rPr); }
            rPr.SetAttributeValue("sz", sz);
        }
    }

    // ---------- 2) tách sang slide mới ----------

    static List<Cut> Cuts(XElement body)
    {
        var res = new List<Cut>();
        var paras = body.Elements(A + "p").ToList();
        for (int pi = 0; pi < paras.Count; pi++)
        {
            if (pi > 0) res.Add(new Cut(pi, 0, 0, 0));
            var kids = paras[pi].Elements().ToList();
            for (int ci = 0; ci < kids.Count; ci++)
            {
                if (kids[ci].Name == A + "br") res.Add(new Cut(pi, ci, 0, 1));
                else if (kids[ci].Name == A + "r")
                {
                    string t = (string?)kids[ci].Element(A + "t") ?? "";
                    for (int o = 1; o < t.Length - 1; o++)
                        if (t[o] == ' ') res.Add(new Cut(pi, ci, o, 2));
                }
            }
        }
        return res;
    }

    static bool HasText(XElement body) => body.Descendants(A + "t").Any(t => t.Value.Trim().Length > 0);

    static bool EmptyPara(XElement p) => string.Concat(p.Descendants(A + "t").Select(t => t.Value)).Trim().Length == 0;

    /// <summary>Cắt nội dung chữ làm hai phần tại một điểm cắt. null = cắt ra phần rỗng.</summary>
    static (XElement Keep, XElement Move)? Split(XElement body, Cut c)
    {
        var keep = new XElement(body);
        var move = new XElement(body);
        var kp = keep.Elements(A + "p").ToList();
        var mp = move.Elements(A + "p").ToList();
        for (int i = 0; i < kp.Count; i++)
        {
            if (i > c.Para || (i == c.Para && c.Kind == 0)) kp[i].Remove();
            if (i < c.Para) mp[i].Remove();
        }
        if (c.Kind != 0)
        {
            var kk = kp[c.Para].Elements().ToList();
            var mk = mp[c.Para].Elements().ToList();
            for (int j = 0; j < kk.Count; j++)
                if (j > c.Child || (j == c.Child && c.Kind == 1)) kk[j].Remove();   // chỗ xuống dòng bị bỏ ở cả hai phía
            for (int j = 0; j < mk.Count; j++)
                if (mk[j].Name != A + "pPr" && (j < c.Child || (j == c.Child && c.Kind == 1))) mk[j].Remove();
            if (c.Kind == 2)
            {
                string t = (string?)kk[c.Child].Element(A + "t") ?? "";
                kk[c.Child].Element(A + "t")!.Value = t[..c.Offset].TrimEnd();
                mk[c.Child].Element(A + "t")!.Value = t[(c.Offset + 1)..].TrimStart();
            }
        }
        foreach (var p in keep.Elements(A + "p").Reverse().ToList()) { if (EmptyPara(p)) p.Remove(); else break; }   // bỏ dòng trống thừa ở cuối phần giữ lại
        foreach (var p in move.Elements(A + "p").ToList()) { if (EmptyPara(p)) p.Remove(); else break; }             // và ở đầu phần chuyển đi
        if (!HasText(keep) || !HasText(move)) return null;
        return (keep, move);
    }

    /// <summary>Điểm cắt muộn nhất mà phần giữ lại vẫn vừa khung. Ưu tiên cắt ở đầu đoạn / chỗ xuống dòng; không được mới cắt giữa câu (theo từ).</summary>
    static (XElement Keep, XElement Move)? BestSplit(ShapeInfo si, XElement body, Ctx c)
    {
        var cuts = Cuts(body);
        foreach (bool words in new[] { false, true })
        {
            for (int i = cuts.Count - 1; i >= 0; i--)
            {
                if ((cuts[i].Kind == 2) != words) continue;
                var sp = Split(body, cuts[i]);
                if (sp == null) continue;
                var pair = sp.Value;
                if (FitOf(si, pair.Keep, c).Fits) return pair;
            }
        }
        return null;
    }

    /// <summary>Giữ phần vừa khung ở slide cũ, chuyển phần tràn sang một hay nhiều slide mới liền sau, rồi ghi file.</summary>
    public static FitResult SplitToNewSlides(string path, int slideId) => Edit(path, slideId, (z, c) =>
    {
        var over = TextShapes(c).Where(si => !FitOf(si, si.Sp.Element(P + "txBody")!, c).Fits).ToList();
        if (over.Count == 0) return new FitResult(false, Loc.T("Slide này không có chữ tràn khung."));
        var target = over[0];   // hộp tràn đầu tiên; hộp tràn khác (nếu có) kiểm lại sau khi xong
        var body = target.Sp.Element(P + "txBody")!;

        var pieces = new List<XElement>();
        XElement? rest = body;
        for (int guard = 0; guard < 12 && rest != null; guard++)
        {
            if (FitOf(target, rest, c).Fits) { pieces.Add(rest); rest = null; break; }
            var sp = BestSplit(target, rest, c);
            if (sp == null) break;
            pieces.Add(sp.Value.Keep);
            rest = sp.Value.Move;
        }
        if (rest != null) pieces.Add(rest);   // phần cuối còn dài mà không tách được nữa: vẫn đưa sang slide mới
        if (pieces.Count < 2) return new FitResult(false, Loc.T("Không tách được: một từ hoặc một dòng đã lớn hơn cả khung. Hãy chọn chữ nhỏ lại."));

        // vị trí hộp trong slide (để tìm lại đúng hộp đó trong bản sao)
        int idx = c.Slide.Descendants(P + "sp").ToList().IndexOf(target.Sp);

        var pres = c.Pres;
        Func<string?, XDocument?> doc = n => n != null && z.GetEntry(n) != null ? LoadDoc(z, n) : null;
        var relsPres = LoadDoc(z, "ppt/_rels/presentation.xml.rels");
        var ct = LoadDoc(z, "[Content_Types].xml");
        int maxNo = z.Entries.Select(e => System.Text.RegularExpressions.Regex.Match(e.FullName, @"^ppt/slides/slide(\d+)\.xml$"))
            .Where(m => m.Success).Select(m => int.Parse(m.Groups[1].Value)).DefaultIfEmpty(0).Max();
        int maxId = pres.Root!.Descendants(P + "sldId").Select(x => (int?)x.Attribute("id") ?? 0).DefaultIfEmpty(255).Max();
        var usedRid = relsPres.Root!.Elements().Select(e => (string?)e.Attribute("Id") ?? "").ToHashSet();

        var curId = pres.Root.Descendants(P + "sldId").First(x => (string?)x.Attribute("id") == slideId.ToString());
        var secPrev = pres.Root.Descendants(P14 + "sldId").FirstOrDefault(x => (string?)x.Attribute("id") == slideId.ToString());
        var origRels = doc(RelsPartOf(c.Part));

        XElement after = curId;
        XElement? secAfter = secPrev;
        for (int k = 1; k < pieces.Count; k++)
        {
            // bản sao của slide: giữ nền, bố cục, hình; chỉ giữ hộp chữ này với phần chữ chuyển sang
            var ns = new XDocument(c.Slide);
            var sps = ns.Descendants(P + "sp").ToList();
            var mine = sps[idx];
            foreach (var other in sps)
            {
                if (ReferenceEquals(other, mine)) continue;
                var ob = other.Element(P + "txBody");
                var oph = (string?)other.Element(P + "nvSpPr")?.Element(P + "nvPr")?.Element(P + "ph")?.Attribute("type") ?? "";
                if (ob != null && HasText(ob) && oph is not ("sldNum" or "dt" or "ftr")) other.Remove();
            }
            mine.Element(P + "txBody")!.ReplaceWith(new XElement(pieces[k]));
            ns.Root!.Element(P + "timing")?.Remove();   // hiệu ứng của slide gốc trỏ tới hộp đã bỏ: không chép sang

            int no = maxNo + k;
            string part = $"ppt/slides/slide{no}.xml";
            SaveDoc(z, part, ns);

            var nr = origRels != null ? new XDocument(origRels) : new XDocument(new XElement(PR + "Relationships"));
            foreach (var rel in nr.Root!.Elements(PR + "Relationship").Where(e => ((string?)e.Attribute("Type") ?? "").EndsWith("/notesSlide")).ToList()) rel.Remove();
            SaveDoc(z, RelsPartOf(part), nr);

            ct.Root!.Add(new XElement(CT + "Override", new XAttribute("PartName", "/" + part),
                new XAttribute("ContentType", "application/vnd.openxmlformats-officedocument.presentationml.slide+xml")));

            int rn = 1;
            while (usedRid.Contains("rId" + rn)) rn++;
            string rid = "rId" + rn;
            usedRid.Add(rid);
            relsPres.Root!.Add(new XElement(PR + "Relationship", new XAttribute("Id", rid),
                new XAttribute("Type", "http://schemas.openxmlformats.org/officeDocument/2006/relationships/slide"),
                new XAttribute("Target", $"slides/slide{no}.xml")));

            var sid = new XElement(P + "sldId", new XAttribute("id", maxId + k), new XAttribute(R + "id", rid));
            after.AddAfterSelf(sid);
            after = sid;
            if (secAfter != null)
            {
                var se = new XElement(P14 + "sldId", new XAttribute("id", maxId + k));
                secAfter.AddAfterSelf(se);
                secAfter = se;
            }
        }

        body.ReplaceWith(pieces[0]);   // slide cũ chỉ giữ phần vừa khung
        SaveDoc(z, c.Part, c.Slide);
        SaveDoc(z, "ppt/presentation.xml", pres);
        SaveDoc(z, "ppt/_rels/presentation.xml.rels", relsPres);
        SaveDoc(z, "[Content_Types].xml", ct);
        return new FitResult(true, Loc.TF("Đã đưa phần chữ tràn sang {0} slide mới liền sau và lưu file.", pieces.Count - 1), pieces.Count - 1);
    });

    static string RelsPartOf(string part)
    {
        int cut = part.LastIndexOf('/');
        return part[..cut] + "/_rels/" + part[(cut + 1)..] + ".rels";
    }

    /// <summary>Sửa trên bản tạm; chỉ khi work trả Ok mới chép đè file gốc.</summary>
    static FitResult Edit(string path, int slideId, Func<ZipArchive, Ctx, FitResult> work)
    {
        var tmp = Path.Combine(Path.GetTempPath(), "smass-fit-" + Guid.NewGuid().ToString("N") + ".pptx");
        try
        {
            if (!DeckKind.IsOpenXml(path)) return new FitResult(false, Loc.T("File .ppt cũ chưa xử lý được."));
            File.Copy(path, tmp);
            FitResult res;
            using (var z = ZipFile.Open(tmp, ZipArchiveMode.Update))
            {
                var c = OpenCtx(z, slideId);
                res = work(z, c);
            }
            if (res.Ok) File.Copy(tmp, path, true);
            return res;
        }
        catch (Exception ex)
        {
            Logger.Error("Xử lý chữ tràn khung lỗi: " + path, ex);
            return new FitResult(false, Loc.T("Không xử lý được: ") + ex.Message);
        }
        finally { try { File.Delete(tmp); } catch { /* thư mục tạm */ } }
    }
}
