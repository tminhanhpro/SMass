using System.IO.Compression;
using System.Text;

namespace TrinhChieu.Services;

/// <summary>Bước 3.8: ghi file .pptx 16:9 thẳng bằng XML (không cần PowerPoint). Mỗi slide một khung chữ giữa trang, nền tối, chữ trắng (điệp khúc màu vàng nhạt),
/// font Arial (có đủ dấu tiếng Việt). Mở bằng PowerPoint để sửa như file thường.</summary>
public static class PptxWriter
{
    const int SlideW = 12192000, SlideH = 6858000;
    const string NsA = "http://schemas.openxmlformats.org/drawingml/2006/main";
    const string NsR = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    const string NsP = "http://schemas.openxmlformats.org/presentationml/2006/main";
    const string Decl = "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>\n";

    /// <summary>Cỡ chữ (pt) vừa khung với giao diện mặc định.</summary>
    public static int FontSize(string text, bool title) => FontSize(text, title, new SlideStyle());

    /// <summary>Cỡ chữ (pt) vừa khung: thử từ lớn xuống nhỏ, tính cả dòng dài tự xuống dòng; lấy cỡ lớn nhất mà cả khối chữ còn nằm trong khung. Tựa bài to hơn.
    /// 12.12c: chọn cỡ cố định thì dùng đúng cỡ đó; ngược lại khung theo lề, chiều cao dòng theo giãn dòng, và không nhỏ hơn cỡ tối thiểu.</summary>
    public static int FontSize(string text, bool title, SlideStyle look)
    {
        look = look.Clean();
        if (look.FixedSize) return look.FixedPt;
        var box = look.Box();
        double width = 860.0 * box.W / 10972800, height = 430.0 * box.H / 5943600, spacing = look.LineSpacing / 100.0;
        var lines = text.Split('\n');
        for (int size = title ? 60 : 54; size > look.MinPt; size--)
        {
            double perLine = width / (size * 0.56);   // số ký tự vừa một dòng ở cỡ này
            int rows = lines.Sum(l => Math.Max(1, (int)Math.Ceiling(l.Length / perLine)));
            if (rows * size * 1.25 * spacing <= height) return size;
        }
        return look.MinPt;
    }

    /// <summary>Ghi file. Ghi ra file tạm cùng thư mục rồi đổi tên, nên không bao giờ để lại file dở dang hay đè hỏng file cũ.</summary>
    public static void Write(string path, IReadOnlyList<LyricSplitter.Slide> slides, bool overwrite = false, SlideStyle? style = null)
    {
        var look = (style ?? SlideStyle.Load()).Clean();
        string? image = look.BackgroundImagePath();   // 12.12d: ảnh nền (nếu hợp lệ); không thì màu nền
        if (slides.Count == 0) throw new ArgumentException(Loc.T("Chưa có slide nào để ghi"));
        string full = Path.GetFullPath(path);
        string tmp = full + ".tmp" + Environment.ProcessId;
        try
        {
            using (var fs = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None))
            using (var zip = new ZipArchive(fs, ZipArchiveMode.Create))
            {
                Add(zip, "[Content_Types].xml", ContentTypes(slides.Count, image == null ? null : Path.GetExtension(image).ToLowerInvariant()));
                Add(zip, "_rels/.rels", Decl + "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">" +
                    "<Relationship Id=\"rId1\" Type=\"" + NsR + "/officeDocument\" Target=\"ppt/presentation.xml\"/></Relationships>");
                Add(zip, "ppt/presentation.xml", Presentation(slides.Count));
                Add(zip, "ppt/_rels/presentation.xml.rels", PresentationRels(slides.Count));
                Add(zip, "ppt/slideMasters/slideMaster1.xml", Master(look, image != null));
                Add(zip, "ppt/slideMasters/_rels/slideMaster1.xml.rels", Decl + "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">" +
                    "<Relationship Id=\"rId1\" Type=\"" + NsR + "/slideLayout\" Target=\"../slideLayouts/slideLayout1.xml\"/>" +
                    "<Relationship Id=\"rId2\" Type=\"" + NsR + "/theme\" Target=\"../theme/theme1.xml\"/>" +
                    (image == null ? "" : "<Relationship Id=\"rId3\" Type=\"" + NsR + "/image\" Target=\"../media/bg" + Path.GetExtension(image).ToLowerInvariant() + "\"/>") + "</Relationships>");
                if (image != null) AddFile(zip, "ppt/media/bg" + Path.GetExtension(image).ToLowerInvariant(), image);
                Add(zip, "ppt/slideLayouts/slideLayout1.xml", Layout());
                Add(zip, "ppt/slideLayouts/_rels/slideLayout1.xml.rels", Decl + "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">" +
                    "<Relationship Id=\"rId1\" Type=\"" + NsR + "/slideMaster\" Target=\"../slideMasters/slideMaster1.xml\"/></Relationships>");
                Add(zip, "ppt/theme/theme1.xml", Theme(look));
                for (int i = 0; i < slides.Count; i++)
                {
                    Add(zip, $"ppt/slides/slide{i + 1}.xml", SlideXml(slides[i], look, image != null));
                    Add(zip, $"ppt/slides/_rels/slide{i + 1}.xml.rels", Decl + "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">" +
                        "<Relationship Id=\"rId1\" Type=\"" + NsR + "/slideLayout\" Target=\"../slideLayouts/slideLayout1.xml\"/></Relationships>");
                }
            }
            File.Move(tmp, full, overwrite);
        }
        catch
        {
            try { if (File.Exists(tmp)) File.Delete(tmp); } catch { /* không xoá được file tạm thì thôi */ }
            throw;
        }
    }

    static void AddFile(ZipArchive zip, string name, string file)
    {
        var e = zip.CreateEntry(name, CompressionLevel.NoCompression);   // png, jpg đã nén sẵn
        using var s = e.Open();
        using var f = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        f.CopyTo(s);
    }

    static void Add(ZipArchive zip, string name, string xml)
    {
        var e = zip.CreateEntry(name, CompressionLevel.Optimal);
        using var s = e.Open();
        var bytes = new UTF8Encoding(false).GetBytes(xml);
        s.Write(bytes, 0, bytes.Length);
    }

    /// <summary>Bỏ ký tự điều khiển không được phép trong XML, rồi thoát &lt; &gt; &amp; " '.</summary>
    public static string Esc(string s)
    {
        var sb = new StringBuilder(s.Length + 8);
        foreach (char c in s)
        {
            if (c == '\t' || c == '\n' || c == '\r' || (c >= 0x20 && c != 0xFFFE && c != 0xFFFF && !(c >= 0xD800 && c <= 0xDFFF)) )
            {
                switch (c)
                {
                    case '<': sb.Append("&lt;"); break;
                    case '>': sb.Append("&gt;"); break;
                    case '&': sb.Append("&amp;"); break;
                    case '"': sb.Append("&quot;"); break;
                    case '\'': sb.Append("&apos;"); break;
                    default: sb.Append(c); break;
                }
            }
            else if (char.IsSurrogate(c)) sb.Append(c);   // cặp surrogate hợp lệ (emoji...) giữ nguyên
        }
        return sb.ToString();
    }

    static string ContentTypes(int n, string? imageExt = null)
    {
        var sb = new StringBuilder(Decl);
        sb.Append("<Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\">");
        sb.Append("<Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/>");
        sb.Append("<Default Extension=\"xml\" ContentType=\"application/xml\"/>");
        if (imageExt != null) sb.Append(imageExt == ".png" ? "<Default Extension=\"png\" ContentType=\"image/png\"/>" : $"<Default Extension=\"{imageExt.TrimStart('.')}\" ContentType=\"image/jpeg\"/>");
        sb.Append("<Override PartName=\"/ppt/presentation.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.presentationml.presentation.main+xml\"/>");
        sb.Append("<Override PartName=\"/ppt/slideMasters/slideMaster1.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.presentationml.slideMaster+xml\"/>");
        sb.Append("<Override PartName=\"/ppt/slideLayouts/slideLayout1.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.presentationml.slideLayout+xml\"/>");
        sb.Append("<Override PartName=\"/ppt/theme/theme1.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.theme+xml\"/>");
        for (int i = 1; i <= n; i++)
            sb.Append($"<Override PartName=\"/ppt/slides/slide{i}.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.presentationml.slide+xml\"/>");
        sb.Append("</Types>");
        return sb.ToString();
    }

    static string Presentation(int n)
    {
        var sb = new StringBuilder(Decl);
        sb.Append($"<p:presentation xmlns:a=\"{NsA}\" xmlns:r=\"{NsR}\" xmlns:p=\"{NsP}\" saveSubsetFonts=\"1\">");
        sb.Append("<p:sldMasterIdLst><p:sldMasterId id=\"2147483648\" r:id=\"rId1\"/></p:sldMasterIdLst>");
        sb.Append("<p:sldIdLst>");
        for (int i = 1; i <= n; i++) sb.Append($"<p:sldId id=\"{255 + i}\" r:id=\"rId{i + 1}\"/>");
        sb.Append("</p:sldIdLst>");
        sb.Append($"<p:sldSz cx=\"{SlideW}\" cy=\"{SlideH}\"/><p:notesSz cx=\"6858000\" cy=\"9144000\"/>");
        sb.Append("</p:presentation>");
        return sb.ToString();
    }

    static string PresentationRels(int n)
    {
        var sb = new StringBuilder(Decl);
        sb.Append("<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">");
        sb.Append($"<Relationship Id=\"rId1\" Type=\"{NsR}/slideMaster\" Target=\"slideMasters/slideMaster1.xml\"/>");
        for (int i = 1; i <= n; i++) sb.Append($"<Relationship Id=\"rId{i + 1}\" Type=\"{NsR}/slide\" Target=\"slides/slide{i}.xml\"/>");
        sb.Append($"<Relationship Id=\"rId{n + 2}\" Type=\"{NsR}/theme\" Target=\"theme/theme1.xml\"/>");
        sb.Append("</Relationships>");
        return sb.ToString();
    }

    const string EmptyTree =
        "<p:nvGrpSpPr><p:cNvPr id=\"1\" name=\"\"/><p:cNvGrpSpPr/><p:nvPr/></p:nvGrpSpPr>" +
        "<p:grpSpPr><a:xfrm><a:off x=\"0\" y=\"0\"/><a:ext cx=\"0\" cy=\"0\"/><a:chOff x=\"0\" y=\"0\"/><a:chExt cx=\"0\" cy=\"0\"/></a:xfrm></p:grpSpPr>";

    const string ImageBg = "<p:bg><p:bgPr><a:blipFill dpi=\"0\" rotWithShape=\"1\"><a:blip r:embed=\"rId3\"/><a:srcRect/><a:stretch><a:fillRect/></a:stretch></a:blipFill><a:effectLst/></p:bgPr></p:bg>";

    static string BgXml(string bg) => $"<p:bg><p:bgPr><a:solidFill><a:srgbClr val=\"{bg}\"/></a:solidFill><a:effectLst/></p:bgPr></p:bg>";

    static string Master(SlideStyle look, bool image = false) =>
        Decl + $"<p:sldMaster xmlns:a=\"{NsA}\" xmlns:r=\"{NsR}\" xmlns:p=\"{NsP}\"><p:cSld>{(image ? ImageBg : BgXml(look.Background))}<p:spTree>{EmptyTree}</p:spTree></p:cSld>" +
        "<p:clrMap bg1=\"dk1\" tx1=\"lt1\" bg2=\"dk2\" tx2=\"lt2\" accent1=\"accent1\" accent2=\"accent2\" accent3=\"accent3\" accent4=\"accent4\" accent5=\"accent5\" accent6=\"accent6\" hlink=\"hlink\" folHlink=\"folHlink\"/>" +
        "<p:sldLayoutIdLst><p:sldLayoutId id=\"2147483649\" r:id=\"rId1\"/></p:sldLayoutIdLst>" +
        "<p:txStyles>" +
        "<p:titleStyle><a:lvl1pPr algn=\"ctr\"><a:defRPr sz=\"4400\"><a:solidFill><a:schemeClr val=\"tx1\"/></a:solidFill><a:latin typeface=\"+mj-lt\"/><a:ea typeface=\"+mj-ea\"/><a:cs typeface=\"+mj-cs\"/></a:defRPr></a:lvl1pPr></p:titleStyle>" +
        "<p:bodyStyle><a:lvl1pPr algn=\"ctr\"><a:defRPr sz=\"3200\"><a:solidFill><a:schemeClr val=\"tx1\"/></a:solidFill><a:latin typeface=\"+mn-lt\"/><a:ea typeface=\"+mn-ea\"/><a:cs typeface=\"+mn-cs\"/></a:defRPr></a:lvl1pPr></p:bodyStyle>" +
        "<p:otherStyle><a:lvl1pPr algn=\"l\"><a:defRPr sz=\"1800\"><a:solidFill><a:schemeClr val=\"tx1\"/></a:solidFill><a:latin typeface=\"+mn-lt\"/><a:ea typeface=\"+mn-ea\"/><a:cs typeface=\"+mn-cs\"/></a:defRPr></a:lvl1pPr></p:otherStyle>" +
        "</p:txStyles></p:sldMaster>";

    static string Layout() =>
        Decl + $"<p:sldLayout xmlns:a=\"{NsA}\" xmlns:r=\"{NsR}\" xmlns:p=\"{NsP}\" type=\"blank\" preserve=\"1\"><p:cSld name=\"Trống\"><p:spTree>{EmptyTree}</p:spTree></p:cSld>" +
        "<p:clrMapOvr><a:masterClrMapping/></p:clrMapOvr></p:sldLayout>";

    static string SlideXml(LyricSplitter.Slide s, SlideStyle look, bool image = false)
    {
        bool title = s.Label == "Tựa bài";
        string text = s.Text.Replace("\r\n", "\n").Replace('\r', '\n').Trim('\n');
        int size = FontSize(text, title, look) * 100;
        string color = s.Refrain ? look.Refrain : look.Text;
        string bold = title || look.Bold ? "1" : "0";
        string ital = look.Italic ? " i=\"1\"" : "";
        string font = Esc(look.Font);
        string align = look.Justify && !title ? "just" : "ctr";
        var sb = new StringBuilder(Decl);
        sb.Append($"<p:sld xmlns:a=\"{NsA}\" xmlns:r=\"{NsR}\" xmlns:p=\"{NsP}\"><p:cSld name=\"{Esc(s.Label)}\">{(image ? "" : BgXml(look.Background))}<p:spTree>{EmptyTree}");
        sb.Append("<p:sp><p:nvSpPr><p:cNvPr id=\"2\" name=\"Lời\"/><p:cNvSpPr txBox=\"1\"/><p:nvPr/></p:nvSpPr>");
        var box = look.Box();
        sb.Append($"<p:spPr><a:xfrm><a:off x=\"{box.X}\" y=\"{box.Y}\"/><a:ext cx=\"{box.W}\" cy=\"{box.H}\"/></a:xfrm><a:prstGeom prst=\"rect\"><a:avLst/></a:prstGeom><a:noFill/></p:spPr>");
        string spacing = look.LineSpacing == 100 ? "" : $"<a:lnSpc><a:spcPct val=\"{look.LineSpacing * 1000}\"/></a:lnSpc>";
        sb.Append("<p:txBody><a:bodyPr wrap=\"square\" lIns=\"91440\" tIns=\"45720\" rIns=\"91440\" bIns=\"45720\" rtlCol=\"0\" anchor=\"ctr\"><a:normAutofit/></a:bodyPr><a:lstStyle/>");
        foreach (var line in text.Split('\n'))
        {
            sb.Append(spacing.Length == 0 ? $"<a:p><a:pPr algn=\"{align}\"/>" : $"<a:p><a:pPr algn=\"{align}\">{spacing}</a:pPr>");
            if (line.Length > 0)
                sb.Append($"<a:r><a:rPr lang=\"vi-VN\" sz=\"{size}\" b=\"{bold}\"{ital} dirty=\"0\"><a:solidFill><a:srgbClr val=\"{color}\"/></a:solidFill><a:latin typeface=\"{font}\"/><a:cs typeface=\"{font}\"/></a:rPr><a:t>{Esc(line)}</a:t></a:r>");
            sb.Append($"<a:endParaRPr lang=\"vi-VN\" sz=\"{size}\" dirty=\"0\"/></a:p>");
        }
        sb.Append("</p:txBody></p:sp></p:spTree></p:cSld><p:clrMapOvr><a:masterClrMapping/></p:clrMapOvr>");
        if (look.Fade) sb.Append("<p:transition><p:fade/></p:transition>");
        sb.Append("</p:sld>");
        return sb.ToString();
    }

    static string Theme(SlideStyle look)
    {
        const string fill = "<a:solidFill><a:schemeClr val=\"phClr\"/></a:solidFill>";
        string ln(int w) => $"<a:ln w=\"{w}\" cap=\"flat\" cmpd=\"sng\" algn=\"ctr\">{fill}<a:prstDash val=\"solid\"/></a:ln>";
        return Decl + $"<a:theme xmlns:a=\"{NsA}\" name=\"SMass\"><a:themeElements>" +
            "<a:clrScheme name=\"SMass\">" +
            "<a:dk1><a:srgbClr val=\"" + look.Background + "\"/></a:dk1><a:lt1><a:srgbClr val=\"" + look.Text + "\"/></a:lt1>" +
            "<a:dk2><a:srgbClr val=\"1C2340\"/></a:dk2><a:lt2><a:srgbClr val=\"E8EAF2\"/></a:lt2>" +
            "<a:accent1><a:srgbClr val=\"8B7CFF\"/></a:accent1><a:accent2><a:srgbClr val=\"FFE08A\"/></a:accent2>" +
            "<a:accent3><a:srgbClr val=\"3FB06A\"/></a:accent3><a:accent4><a:srgbClr val=\"E5484D\"/></a:accent4>" +
            "<a:accent5><a:srgbClr val=\"4C8DF0\"/></a:accent5><a:accent6><a:srgbClr val=\"E0668F\"/></a:accent6>" +
            "<a:hlink><a:srgbClr val=\"8FB8FF\"/></a:hlink><a:folHlink><a:srgbClr val=\"B9A8FF\"/></a:folHlink></a:clrScheme>" +
            "<a:fontScheme name=\"SMass\"><a:majorFont><a:latin typeface=\"Arial\"/><a:ea typeface=\"\"/><a:cs typeface=\"Arial\"/></a:majorFont>" +
            "<a:minorFont><a:latin typeface=\"Arial\"/><a:ea typeface=\"\"/><a:cs typeface=\"Arial\"/></a:minorFont></a:fontScheme>" +
            "<a:fmtScheme name=\"SMass\">" +
            $"<a:fillStyleLst>{fill}{fill}{fill}</a:fillStyleLst>" +
            $"<a:lnStyleLst>{ln(6350)}{ln(12700)}{ln(19050)}</a:lnStyleLst>" +
            "<a:effectStyleLst><a:effectStyle><a:effectLst/></a:effectStyle><a:effectStyle><a:effectLst/></a:effectStyle><a:effectStyle><a:effectLst/></a:effectStyle></a:effectStyleLst>" +
            $"<a:bgFillStyleLst>{fill}{fill}{fill}</a:bgFillStyleLst>" +
            "</a:fmtScheme></a:themeElements></a:theme>";
    }
}
