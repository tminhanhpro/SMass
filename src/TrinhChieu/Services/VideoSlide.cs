using System.IO.Compression;
using System.Text;
using System.Xml.Linq;

namespace TrinhChieu.Services;

/// <summary>12.7a (cách A): chèn video bằng cách ghi một file .pptx một slide có NHÚNG video (PowerPoint phát như video thường).
/// Đi qua đúng đường chiếu của file .pptx nên không thêm thư viện phát, gói lễ (4.7) mang theo được vì video nằm trong file.
/// Slide dựng từ PptxWriter (có một khung chữ ghi tên video, để tìm kiếm và đọc chữ vẫn chạy), rồi chèn thêm ảnh video phủ cả trang
/// kèm quan hệ media và hình bìa đen. Mỗi lần chèn ghi một file MỚI trong orders\chu (lễ đã lưu trước đó không đổi theo).
/// Chưa thử bằng PowerPoint thật (máy soạn là Linux): nếu PowerPoint báo "sửa chữa" hoặc không phát được thì gửi lại file .pptx đó.</summary>
public static class VideoSlide
{
    public const long WarnBytes = 300L * 1024 * 1024;
    public const long MaxBytes = 2L * 1024 * 1024 * 1024;

    const string NsR = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    const int SlideW = 12192000, SlideH = 6858000;

    static readonly Dictionary<string, string> Types = new(StringComparer.OrdinalIgnoreCase)
    {
        [".mp4"] = "video/mp4", [".m4v"] = "video/x-m4v", [".mov"] = "video/quicktime", [".wmv"] = "video/x-ms-wmv", [".avi"] = "video/avi",
    };

    public static string Extensions => string.Join(", ", Types.Keys);

    /// <summary>Kiểm tên và dung lượng. Chuỗi rỗng = được. Không đọc nội dung video.</summary>
    public static string CheckFile(string name, long length)
    {
        string ext = Path.GetExtension(name ?? "");
        if (!Types.ContainsKey(ext)) return Loc.T("Chỉ nhận video .mp4 (khuyên dùng), .m4v, .mov, .wmv, .avi.");
        if (length <= 0) return Loc.T("File video rỗng.");
        if (length > MaxBytes) return Loc.TF("Video quá lớn ({0} MB, tối đa {1} MB). Hãy nén video nhỏ lại.", length / 1024 / 1024, MaxBytes / 1024 / 1024);
        return "";
    }

    /// <summary>Lời nhắc (không chặn) cho video nặng hoặc không phải .mp4. Rỗng = ổn.</summary>
    public static string Advice(string name, long length)
    {
        var l = new List<string>();
        if (length > WarnBytes) l.Add(Loc.TF("Video nặng ({0} MB): file lễ và gói lễ sẽ rất lớn, nên nén xuống dưới {1} MB.", length / 1024 / 1024, WarnBytes / 1024 / 1024));
        if (!Path.GetExtension(name ?? "").Equals(".mp4", StringComparison.OrdinalIgnoreCase)) l.Add(Loc.T("Nên dùng .mp4 (H.264 và AAC) vì PowerPoint phát ổn định nhất."));
        return string.Join(" ", l);
    }

    /// <summary>Tên hiện ở ô lễ.</summary>
    public static string NameOf(string video)
    {
        string n = Path.GetFileNameWithoutExtension(video).Replace('_', ' ').Trim();
        if (n.Length == 0) n = "Video";
        return "Video: " + (n.Length > 52 ? n[..52].TrimEnd() + "…" : n);
    }

    /// <summary>Ghi file .pptx mới trong dir; trả về đường dẫn. Lỗi thì không để lại file dở.</summary>
    public static string Create(string dir, string video, string title, bool playOnNext = true)
    {
        var info = new FileInfo(video);
        string bad = CheckFile(info.Name, info.Exists ? info.Length : 0);
        if (bad.Length > 0) throw new InvalidOperationException(bad);
        string ext = info.Extension.ToLowerInvariant();
        Directory.CreateDirectory(dir);
        string path = Path.Combine(dir, $"video-{DateTime.Now:yyyyMMdd-HHmmss}-{Guid.NewGuid().ToString("N")[..6]}.pptx");
        try
        {
            PptxWriter.Write(path, new[] { new LyricSplitter.Slide("Video", title.Length > 0 ? title : NameOf(video), false) });
            using var fs = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
            using var zip = new ZipArchive(fs, ZipArchiveMode.Update);

            string slide = ReadDelete(zip, "ppt/slides/slide1.xml");
            Put(zip, "ppt/slides/slide1.xml", playOnNext ? AddPlayOnNext(InsertPicture(slide)) : InsertPicture(slide));

            string rels = ReadDelete(zip, "ppt/slides/_rels/slide1.xml.rels");
            Put(zip, "ppt/slides/_rels/slide1.xml.rels", AddRelationships(rels, ext));

            string types = ReadDelete(zip, "[Content_Types].xml");
            Put(zip, "[Content_Types].xml", AddContentTypes(types, ext));

            using (var e = zip.CreateEntry("ppt/media/poster.png", CompressionLevel.NoCompression).Open()) { var png = BlackPng(); e.Write(png, 0, png.Length); }
            var media = zip.CreateEntry("ppt/media/media1" + ext, CompressionLevel.NoCompression);   // video đã nén sẵn
            using (var s = media.Open())
            using (var f = new FileStream(video, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                f.CopyTo(s);
            return path;
        }
        catch
        {
            try { if (File.Exists(path)) File.Delete(path); } catch { /* không xoá được file dở thì thôi */ }
            throw;
        }
    }

    static string ReadDelete(ZipArchive zip, string name)
    {
        var e = zip.GetEntry(name) ?? throw new InvalidDataException(Loc.T("File .pptx thiếu ") + name);
        string text;
        using (var r = new StreamReader(e.Open(), Encoding.UTF8)) text = r.ReadToEnd();
        e.Delete();
        return text;
    }

    static void Put(ZipArchive zip, string name, string text)
    {
        using var s = zip.CreateEntry(name, CompressionLevel.Optimal).Open();
        var b = new UTF8Encoding(false).GetBytes(text);
        s.Write(b, 0, b.Length);
    }

    /// <summary>Ảnh video phủ cả trang, nhấn vào để phát (hành động ppaction://media). id 3 sau khung chữ (id 2).</summary>
    public static string InsertPicture(string slideXml)
    {
        const string pic =
            "<p:pic><p:nvPicPr><p:cNvPr id=\"3\" name=\"Video\"><a:hlinkClick r:id=\"\" action=\"ppaction://media\"/></p:cNvPr>" +
            "<p:cNvPicPr><a:picLocks noChangeAspect=\"1\"/></p:cNvPicPr>" +
            "<p:nvPr><a:videoFile r:link=\"rId3\"/><p:extLst><p:ext uri=\"{DAA4B4D4-6D71-4841-9C94-3DE7FCFB9230}\">" +
            "<p14:media xmlns:p14=\"http://schemas.microsoft.com/office/powerpoint/2010/main\" r:embed=\"rId2\"/></p:ext></p:extLst></p:nvPr></p:nvPicPr>" +
            "<p:blipFill><a:blip r:embed=\"rId4\"/><a:stretch><a:fillRect/></a:stretch></p:blipFill>" +
            "<p:spPr><a:xfrm><a:off x=\"0\" y=\"0\"/><a:ext cx=\"12192000\" cy=\"6858000\"/></a:xfrm><a:prstGeom prst=\"rect\"><a:avLst/></a:prstGeom></p:spPr></p:pic>";
        int i = slideXml.LastIndexOf("</p:spTree>", StringComparison.Ordinal);
        if (i < 0) throw new InvalidDataException(Loc.T("Slide không có spTree"));
        return slideXml.Insert(i, pic);
    }

    /// <summary>12.7d: hẹn giờ "phát khi bấm Tới" (như chọn Start: On Click cho video trong PowerPoint): phím Tới đầu tiên trên slide này phát video từ đầu,
    /// phím Tới kế tiếp mới sang slide sau. Dùng đúng cấu trúc PowerPoint tự ghi (mediacall, playFrom). Chưa thử bằng PowerPoint thật;
    /// nếu PowerPoint báo sửa chữa thì tắt ô "Phím Tới phát video" ở Cài đặt rồi chèn lại video.</summary>
    public static string AddPlayOnNext(string slideXml)
    {
        const string timing =
            "<p:timing><p:tnLst><p:par><p:cTn id=\"1\" dur=\"indefinite\" restart=\"never\" nodeType=\"tmRoot\"><p:childTnLst>" +
            "<p:seq concurrent=\"1\" nextAc=\"seek\"><p:cTn id=\"2\" dur=\"indefinite\" nodeType=\"mainSeq\"><p:childTnLst>" +
            "<p:par><p:cTn id=\"3\" fill=\"hold\"><p:stCondLst><p:cond delay=\"indefinite\"/></p:stCondLst><p:childTnLst>" +
            "<p:par><p:cTn id=\"4\" fill=\"hold\"><p:stCondLst><p:cond delay=\"0\"/></p:stCondLst><p:childTnLst>" +
            "<p:par><p:cTn id=\"5\" presetID=\"1\" presetClass=\"mediacall\" presetSubtype=\"0\" fill=\"hold\" nodeType=\"clickEffect\"><p:stCondLst><p:cond delay=\"0\"/></p:stCondLst><p:childTnLst>" +
            "<p:cmd type=\"call\" cmd=\"playFrom(0.0)\"><p:cBhvr><p:cTn id=\"6\" dur=\"1\" fill=\"hold\"/><p:tgtEl><p:spTgt spid=\"3\"/></p:tgtEl></p:cBhvr></p:cmd>" +
            "</p:childTnLst></p:cTn></p:par></p:childTnLst></p:cTn></p:par></p:childTnLst></p:cTn></p:par></p:childTnLst></p:cTn>" +
            "<p:prevCondLst><p:cond evt=\"onPrev\" delay=\"0\"><p:tgtEl><p:sldTgt/></p:tgtEl></p:cond></p:prevCondLst>" +
            "<p:nextCondLst><p:cond evt=\"onNext\" delay=\"0\"><p:tgtEl><p:sldTgt/></p:tgtEl></p:cond></p:nextCondLst></p:seq>" +
            "</p:childTnLst></p:cTn></p:par></p:tnLst></p:timing>";
        int i = slideXml.LastIndexOf("</p:sld>", StringComparison.Ordinal);
        if (i < 0) throw new InvalidDataException(Loc.T("Slide không có thẻ đóng"));
        return slideXml.Insert(i, timing);
    }

    public static string AddRelationships(string relsXml, string ext)
    {
        string add =
            $"<Relationship Id=\"rId2\" Type=\"http://schemas.microsoft.com/office/2007/relationships/media\" Target=\"../media/media1{ext}\"/>" +
            $"<Relationship Id=\"rId3\" Type=\"{NsR}/video\" Target=\"../media/media1{ext}\"/>" +
            $"<Relationship Id=\"rId4\" Type=\"{NsR}/image\" Target=\"../media/poster.png\"/>";
        int i = relsXml.LastIndexOf("</Relationships>", StringComparison.Ordinal);
        if (i < 0) throw new InvalidDataException(Loc.T("Quan hệ của slide hỏng"));
        return relsXml.Insert(i, add);
    }

    public static string AddContentTypes(string typesXml, string ext)
    {
        string add = "";
        string e = ext.TrimStart('.');
        if (!typesXml.Contains($"Extension=\"{e}\"", StringComparison.OrdinalIgnoreCase)) add += $"<Default Extension=\"{e}\" ContentType=\"{Types[ext]}\"/>";
        if (!typesXml.Contains("Extension=\"png\"", StringComparison.OrdinalIgnoreCase)) add += "<Default Extension=\"png\" ContentType=\"image/png\"/>";
        int i = typesXml.IndexOf("<Override", StringComparison.Ordinal);
        if (i < 0) throw new InvalidDataException(Loc.T("[Content_Types].xml hỏng"));
        return typesXml.Insert(i, add);
    }

    /// <summary>PNG 1x1 đen (kéo giãn phủ cả trang), tự ghi bằng tay để khỏi cần thư viện ảnh.</summary>
    public static byte[] BlackPng()
    {
        using var ms = new MemoryStream();
        ms.Write(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A });
        Chunk(ms, "IHDR", new byte[] { 0, 0, 0, 1, 0, 0, 0, 1, 8, 2, 0, 0, 0 });
        using (var z = new MemoryStream())
        {
            using (var d = new ZLibStream(z, CompressionLevel.Optimal, true)) d.Write(new byte[] { 0, 0, 0, 0 });   // bộ lọc 0 + một điểm RGB đen
            Chunk(ms, "IDAT", z.ToArray());
        }
        Chunk(ms, "IEND", Array.Empty<byte>());
        return ms.ToArray();
    }

    static void Chunk(Stream s, string type, byte[] data)
    {
        var t = Encoding.ASCII.GetBytes(type);
        var len = new byte[4];
        System.Buffers.Binary.BinaryPrimitives.WriteUInt32BigEndian(len, (uint)data.Length);
        s.Write(len);
        s.Write(t);
        s.Write(data);
        uint crc = 0xFFFFFFFF;
        foreach (var b in t.Concat(data)) { crc ^= b; for (int k = 0; k < 8; k++) crc = (crc & 1) != 0 ? 0xEDB88320 ^ (crc >> 1) : crc >> 1; }
        var c = new byte[4];
        System.Buffers.Binary.BinaryPrimitives.WriteUInt32BigEndian(c, ~crc);
        s.Write(c);
    }

    /// <summary>Phép thử không cần giao diện: kiểm tên file, ghi một file thật từ "video" giả trong thư mục tạm, mở lại bằng ZipArchive và XDocument. Rỗng = đạt.</summary>
    public static string SelfTest()
    {
        var bad = new List<string>();
        if (CheckFile("a.mp4", 1000).Length != 0 || CheckFile("A.MOV", 1000).Length != 0) bad.Add(".mp4/.mov phải được");
        if (CheckFile("a.mkv", 1000).Length == 0) bad.Add(".mkv phải bị từ chối");
        if (CheckFile("a.mp4", 0).Length == 0) bad.Add("file rỗng phải bị từ chối");
        if (CheckFile("a.mp4", MaxBytes + 1).Length == 0) bad.Add("quá lớn phải bị từ chối");
        if (Advice("a.mp4", 1000).Length != 0) bad.Add("mp4 nhỏ không cần nhắc");
        if (Advice("a.avi", WarnBytes + 1).Length == 0) bad.Add("avi nặng phải được nhắc");
        if (!NameOf("C:\\x\\Video_Le_Tang.mp4").StartsWith("Video: Video Le Tang")) bad.Add("tên hiện ở ô lễ sai: " + NameOf("C:\\x\\Video_Le_Tang.mp4"));
        var png = BlackPng();
        if (png.Length < 40 || png[1] != 0x50 || png[^1] != 0x82) bad.Add("PNG bìa hỏng");

        string dir = Path.Combine(Path.GetTempPath(), "smass-video-test-" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            Directory.CreateDirectory(dir);
            string v = Path.Combine(dir, "thu.mp4");
            File.WriteAllBytes(v, new byte[] { 0, 0, 0, 24, 0x66, 0x74, 0x79, 0x70, 1, 2, 3, 4, 5, 6, 7, 8 });   // không phải video thật, chỉ để thử đóng gói
            string p = Create(dir, v, "Thử video");
            using var zip = ZipFile.OpenRead(p);
            foreach (var need in new[] { "ppt/media/media1.mp4", "ppt/media/poster.png", "ppt/slides/slide1.xml", "ppt/slides/_rels/slide1.xml.rels", "[Content_Types].xml" })
                if (zip.GetEntry(need) == null) bad.Add("thiếu " + need);
            foreach (var xml in new[] { "ppt/slides/slide1.xml", "ppt/slides/_rels/slide1.xml.rels", "[Content_Types].xml" })
                if (zip.GetEntry(xml) is { } e) { using var s = e.Open(); try { XDocument.Load(s); } catch (Exception ex) { bad.Add(xml + " không phải XML đúng: " + ex.Message); } }
            if (zip.GetEntry("ppt/slides/slide1.xml") is { } se)
            {
                using var r = new StreamReader(se.Open());
                string t = r.ReadToEnd();
                if (!t.Contains("<a:videoFile r:link=\"rId3\"/>") || !t.Contains("Thử video")) bad.Add("slide thiếu video hoặc tên");
            }
            if (zip.GetEntry("ppt/slides/slide1.xml") is { } te) { using var r = new StreamReader(te.Open()); if (!r.ReadToEnd().Contains("playFrom(0.0)")) bad.Add("thiếu hẹn giờ phát khi bấm Tới"); }
            string p2 = Create(dir, v, "Không hẹn giờ", false);
            using (var z2 = ZipFile.OpenRead(p2)) if (z2.GetEntry("ppt/slides/slide1.xml") is { } e2) { using var r = new StreamReader(e2.Open()); if (r.ReadToEnd().Contains("<p:timing>")) bad.Add("tắt hẹn giờ mà vẫn có p:timing"); }
            if (zip.GetEntry("ppt/media/media1.mp4") is { Length: not 16 }) bad.Add("video trong file .pptx sai dung lượng");
            if (zip.GetEntry("[Content_Types].xml") is { } ce) { using var r = new StreamReader(ce.Open()); string t = r.ReadToEnd(); if (!t.Contains("video/mp4")) bad.Add("thiếu kiểu video/mp4"); }
            if (DeckText.Extract(p).Status != "ok") bad.Add("không đọc được chữ của slide video");
        }
        catch (Exception ex) { bad.Add("ghi thử lỗi: " + ex.GetType().Name + " " + ex.Message); }
        finally { try { Directory.Delete(dir, true); } catch { /* thư mục tạm */ } }
        return string.Join("; ", bad);
    }
}
