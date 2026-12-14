using System.Globalization;
using System.Text;

namespace TrinhChieu.Services;

/// <summary>Kết quả đọc một file bài đọc (13.6i). Items là các phần đọc được; Problems là câu tiếng Việt ngắn có số dòng (lỗi hoặc cảnh báo, phần có lỗi bị bỏ, phần còn lại vẫn nhập được).</summary>
public sealed record ReadingImportResult(IReadOnlyList<Reading> Items, IReadOnlyList<string> Problems)
{
    public int Days => Items.Select(r => r.Date).Distinct().Count();
}

/// <summary>Số liệu sau khi nhập vào <see cref="ReadingStore"/>: Added = phần mới; Replaced = phần cũ được thay (ghi đè, hoặc phần cũ mới có tham chiếu nay có chữ);
/// Kept = phần đã nhập tay có sẵn nên giữ nguyên (khi không chọn ghi đè); Same = phần y hệt bản đã có.</summary>
public sealed record ReadingImportCounts(int Added, int Replaced, int Kept, int Same);

/// <summary>13.6i: nhập bài đọc hàng loạt từ file chữ (.txt, UTF-8), cho giáo xứ không có mạng ở nhà thờ hoặc muốn soạn sẵn cả năm. Định dạng:
/// <code>
/// == 20/12/2026          (ngày; chấp nhận 20/12/2026, 20-12-2026 hoặc 2026-12-20, phải có đủ năm)
/// -- Đáp ca | Tv 88       (phần, rồi dấu | và tham chiếu, tham chiếu có thể bỏ)
/// ĐK. Chữ của phần này...
/// (dòng trống giữ nguyên để tách slide như 3.8)
/// -- Tin Mừng | Lc 1,26-38
/// Chữ Tin Mừng...
/// </code>
/// Tên phần nhận không phân biệt hoa thường và dấu: Bài đọc 1 (hoặc I), Đáp ca, Bài đọc 2 (hoặc II), Alleluia, Tin Mừng. Dòng nào bắt đầu bằng "==" hoặc "--" là dòng lệnh. Chữ nằm trước dòng "==" đầu tiên được coi là ghi chú và bỏ qua (không báo lỗi).
/// Chữ bài đọc do người dùng tự chịu trách nhiệm về nguồn và bản quyền; app không kèm sẵn nội dung nào.</summary>
public static class ReadingImport
{
    public const long MaxFileBytes = 5 * 1024 * 1024;
    public const int MaxProblems = 200;

    static readonly string[] DateFormats = { "d/M/yyyy", "dd/MM/yyyy", "d-M-yyyy", "dd-MM-yyyy", "yyyy-M-d", "yyyy-MM-dd" };

    static string? PartOf(string name)
    {
        switch (TextUtil.Plain(name))
        {
            case "bai doc 1": case "bai doc i": case "bai doc thu nhat": return "Bài đọc 1";
            case "dap ca": return "Đáp ca";
            case "bai doc 2": case "bai doc ii": case "bai doc thu hai": return "Bài đọc 2";
            case "alleluia": case "alleluya": case "tung ho tin mung": return "Alleluia";
            case "tin mung": return "Tin Mừng";
            default: return null;
        }
    }

    /// <summary>Đọc file thành chữ: phải là UTF-8 (có hoặc không BOM) và không quá 5 MB; lỗi thì ném <see cref="InvalidDataException"/> với câu tiếng Việt.</summary>
    public static string ReadFile(string path)
    {
        var fi = new FileInfo(path);
        if (!fi.Exists) throw new FileNotFoundException("Không thấy file: " + path);
        if (fi.Length > MaxFileBytes) throw new InvalidDataException("File quá lớn (quá 5 MB). Hãy chia thành nhiều file nhỏ hơn.");
        try { return new UTF8Encoding(false, true).GetString(File.ReadAllBytes(path)).TrimStart('\uFEFF'); }
        catch (DecoderFallbackException) { throw new InvalidDataException("File không phải mã UTF-8. Hãy mở bằng Notepad, chọn Lưu thành, mã hoá UTF-8."); }
    }

    public const long MaxPptxBytes = 50L * 1024 * 1024;

    /// <summary>Đọc bài đọc từ file .pptx: mỗi dòng chữ trên slide viết đúng cách như file .txt (dòng "== ngày", dòng "-- Phần | tham chiếu").
    /// PowerPoint hay tự đổi "--" thành gạch dài (– hoặc —) nên dòng lệnh bắt đầu bằng gạch dài cũng được nhận. Lỗi thì ném <see cref="InvalidDataException"/> bằng tiếng Việt.</summary>
    public static string ReadPptx(string path)
    {
        var fi = new FileInfo(path);
        if (!fi.Exists) throw new FileNotFoundException("Không thấy file: " + path);
        if (fi.Length > MaxPptxBytes) throw new InvalidDataException("File quá lớn (quá 50 MB).");
        var r = DeckText.Extract(path);
        switch (r.Status)
        {
            case "ppt": throw new InvalidDataException("Chưa đọc được file .ppt cũ. Hãy mở bằng PowerPoint và lưu thành .pptx.");
            case "empty": throw new InvalidDataException("File không có chữ nào để nhập.");
            case "error": throw new InvalidDataException("Không đọc được file (hỏng hoặc không phải .pptx).");
        }
        return FixDashes(r.Body);
    }

    /// <summary>Đổi gạch dài ở đầu dòng (do PowerPoint tự sửa) về "--"; chỉ đổi khi sau gạch là tên phần hợp lệ để không đụng chữ bài đọc.</summary>
    internal static string FixDashes(string text)
    {
        var lines = text.Replace("\r\n", "\n").Split('\n');
        for (int i = 0; i < lines.Length; i++)
        {
            var t = lines[i].TrimStart();
            if (t.Length == 0 || (t[0] != '\u2013' && t[0] != '\u2014')) continue;
            string rest = t.TrimStart('\u2013', '\u2014', '-', ' ');
            int bar = rest.IndexOf('|');
            string name = bar >= 0 ? rest[..bar] : rest;
            if (PartOf(name.Trim()) != null) lines[i] = "-- " + rest;
        }
        return string.Join("\n", lines);
    }

    public static ReadingImportResult Parse(string text)
    {
        var items = new List<Reading>();
        var problems = new List<string>();
        void Problem(int line, string msg) { if (problems.Count < MaxProblems) problems.Add($"Dòng {line}: {msg}"); else if (problems.Count == MaxProblems) problems.Add("… còn nhiều lỗi nữa, hãy sửa các lỗi trên rồi nhập lại."); }

        var seen = new HashSet<(string, string)>();
        string? date = null; DateOnly? dateVal = null;
        string? part = null; string pref = ""; int partLine = 0;
        var buf = new List<string>();
        bool skipPart = false, seenDate = false;

        void Flush()
        {
            if (part == null || date == null) { buf.Clear(); return; }
            string body = string.Join("\n", buf).Trim();
            buf.Clear();
            string p = part; part = null;
            if (skipPart) { skipPart = false; return; }
            if (pref.Length == 0 && body.Length == 0) { Problem(partLine, $"phần \"{p}\" ngày {dateVal:dd/MM/yyyy} để trống, bỏ qua."); return; }
            if (body.Length > ReadingFetcher.MaxPartChars) { Problem(partLine, $"phần \"{p}\" dài quá {ReadingFetcher.MaxPartChars:N0} ký tự, bỏ qua (có thiếu dòng \"--\" hay \"==\" không?)."); return; }
            if (pref.Length > 200) { Problem(partLine, $"tham chiếu của \"{p}\" dài quá 200 ký tự, bỏ qua."); return; }
            if (!seen.Add((date, p))) { Problem(partLine, $"phần \"{p}\" ngày {dateVal:dd/MM/yyyy} bị ghi hai lần, lấy lần đầu."); return; }
            items.Add(new Reading(date, p, pref, body));
        }

        var lines = text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
        for (int i = 0; i < lines.Length; i++)
        {
            int no = i + 1;
            string raw = lines[i].TrimEnd();
            if (raw.Contains('\0')) { Problem(no, "có ký tự lạ (file nhị phân?), bỏ dòng này."); continue; }
            string t = raw.TrimStart();
            if (t.StartsWith("=="))
            {
                Flush(); seenDate = true;
                string d = t.Substring(2).Trim();
                if (DateOnly.TryParseExact(d, DateFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var dv))
                { date = dv.ToString("yyyy-MM-dd"); dateVal = dv; }
                else { date = null; dateVal = null; Problem(no, $"không hiểu ngày \"{d}\" (viết như 20/12/2026 hoặc 2026-12-20, phải có đủ năm); bỏ cả ngày này."); }
                continue;
            }
            if (t.StartsWith("--"))
            {
                Flush();
                string head = t.Substring(2).Trim();
                string name = head, rf = "";
                int bar = head.IndexOf('|');
                if (bar >= 0) { name = head.Substring(0, bar).Trim(); rf = head.Substring(bar + 1).Trim(); }
                string? p = PartOf(name);
                if (date == null) { if (dateVal == null && !HasDateAbove(items, problems)) Problem(no, "phần này nằm trước dòng \"==\" ngày nào; bỏ qua."); skipPart = true; part = p ?? name; partLine = no; continue; }
                if (p == null) { Problem(no, $"tên phần \"{name}\" không đúng (dùng: Bài đọc 1, Đáp ca, Bài đọc 2, Alleluia, Tin Mừng); bỏ phần này."); skipPart = true; part = name; partLine = no; continue; }
                part = p; pref = rf; partLine = no; skipPart = false;
                continue;
            }
            if (part != null) buf.Add(raw);
            else if (raw.Length > 0 && seenDate) Problem(no, "chữ này không thuộc phần nào (thiếu dòng \"-- Tên phần\" ở trên); bỏ qua.");
        }
        Flush();
        return new ReadingImportResult(items, problems);
    }

    // Báo "nằm trước dòng ==" chỉ khi ngày trước đó không phải là ngày đã bị báo lỗi (tránh báo hai lần cho cùng một ngày hỏng).
    static bool HasDateAbove(List<Reading> items, List<string> problems) => problems.Count > 0 && problems[^1].Contains("không hiểu ngày");

    public static void SelfTest(Action<string, bool> check)
    {
        string root = Path.Combine(Path.GetTempPath(), "smass-imp-" + Guid.NewGuid().ToString("N"));
        try
        {
            string txt = string.Join("\n",
                "ghi chú đầu file, được bỏ qua",
                "== 20/12/2026",
                "-- đap ca | Tv 88",
                "ĐK. Lạy Chúa, con xin ca ngợi.",
                "",
                "Câu 1: Tình thương Chúa.",
                "-- Tin Mừng | Lc 1,26-38",
                "Thiên thần Gáp-ri-en...",
                "-- Bài đọc II",
                "",
                "== 2026-12-21",
                "-- BAI DOC 1 | Is 7,10-14",
                "Ông A-khát...",
                "-- Phần lạ | x",
                "chữ của phần lạ",
                "-- Bài đọc 1 | Is 9",
                "ghi lần hai",
                "== 31/02/2026",
                "-- Tin Mừng | Ga 1",
                "chữ của ngày hỏng",
                "== 22-12-2026",
                "-- Alleluia | Ga 3,16",
                "");
            var r = ReadingImport.Parse(txt);
            var l20 = r.Items.Where(x => x.Date == "2026-12-20").ToList();
            check("nhập từ file: nhận ngày 20/12/2026, tên phần không phân biệt dấu và hoa thường, tham chiếu sau dấu |", l20.Count == 2 && l20[0].Part == "Đáp ca" && l20[0].Ref == "Tv 88" && l20[1].Part == "Tin Mừng" && l20[1].Ref == "Lc 1,26-38");
            check("nhập từ file: dòng trống giữa chữ được giữ (để tách slide), cắt dòng trống hai đầu", l20[0].Text == "ĐK. Lạy Chúa, con xin ca ngợi.\n\nCâu 1: Tình thương Chúa." && l20[1].Text == "Thiên thần Gáp-ri-en...");
            var l21 = r.Items.Where(x => x.Date == "2026-12-21").ToList();
            check("nhập từ file: ngày viết yyyy-MM-dd, \"BAI DOC 1\" thành Bài đọc 1, phần trùng chỉ lấy lần đầu", l21.Count == 1 && l21[0].Part == "Bài đọc 1" && l21[0].Ref == "Is 7,10-14");
            check("nhập từ file: phần trống (chỉ có tên) bị bỏ kèm cảnh báo", !r.Items.Any(x => x.Part == "Bài đọc 2") && r.Problems.Any(p => p.Contains("Bài đọc 2") && p.Contains("để trống")));
            check("nhập từ file: ngày hỏng (31/02) bỏ cả ngày và báo đúng dòng, không nhập nhầm sang ngày trước", !r.Items.Any(x => x.Text.Contains("ngày hỏng")) && r.Problems.Any(p => p.StartsWith("Dòng 18:") && p.Contains("31/02/2026")));
            check("nhập từ file: ngày viết d-M-yyyy (22-12-2026) và phần chỉ có tham chiếu vẫn nhận", r.Items.Any(x => x.Date == "2026-12-22" && x.Part == "Alleluia" && x.Ref == "Ga 3,16" && x.Text.Length == 0));
            check("nhập từ file: tên phần lạ và chữ nằm ngoài phần (sau dòng ngày) đều có cảnh báo kèm số dòng", r.Problems.Any(p => p.StartsWith("Dòng 14:") && p.Contains("Phần lạ")) && ReadingImport.Parse("== 5/1/2027\nchữ lạc\n-- Tin Mừng | Mc 1\nx").Problems.Any(p => p.StartsWith("Dòng 2:")));
            check("nhập từ file: ghi chú đầu file trước dòng == đầu tiên được bỏ qua, không báo lỗi", !r.Problems.Any(p => p.StartsWith("Dòng 1:")));
            check("nhập từ file: đếm số ngày (20, 21, 22/12; ngày hỏng không tính)", r.Days == 3);

            var big = ReadingImport.Parse("== 1/1/2027\n-- Tin Mừng | Lc\n" + new string('a', ReadingFetcher.MaxPartChars + 5));
            check("nhập từ file: phần dài bất thường bị bỏ kèm cảnh báo", big.Items.Count == 0 && big.Problems.Count == 1);
            check("nhập từ file: file rỗng thì không có gì", ReadingImport.Parse("").Items.Count == 0 && ReadingImport.Parse("\r\n\r\n").Problems.Count == 0);
            var crlf = ReadingImport.Parse("== 3/1/2027\r\n-- Tin Mừng | Mt 2,1\r\nDòng một\r\nDòng hai\r\n");
            check("nhập từ file: file kiểu Windows (CRLF) đọc đúng", crlf.Items.Count == 1 && crlf.Items[0].Text == "Dòng một\nDòng hai");

            Directory.CreateDirectory(root);
            string good = Path.Combine(root, "a.txt"); File.WriteAllBytes(good, new UTF8Encoding(true).GetPreamble().Concat(Encoding.UTF8.GetBytes("== 3/1/2027\n-- Tin Mừng\nChữ")).ToArray());
            check("nhập từ file: đọc file UTF-8 có BOM", ReadingImport.Parse(ReadingImport.ReadFile(good)).Items.Count == 1);
            string bad = Path.Combine(root, "b.txt"); File.WriteAllBytes(bad, new byte[] { 0x3D, 0x3D, 0x20, 0xE1, 0x20, 0xFF });
            bool notUtf8 = false; try { ReadingImport.ReadFile(bad); } catch (InvalidDataException e) { notUtf8 = e.Message.Contains("UTF-8"); }
            check("nhập từ file: file không phải UTF-8 bị từ chối bằng câu hướng dẫn", notUtf8);

            // --- file .pptx (13.6k) ---
            string pp = Path.Combine(root, "bd.pptx");
            DeckText.WriteSample(pp, ("Arial", "== 24/12/2026"), ("Arial", "\u2013 Tin Mừng | Lc 1,67-79"), ("Arial", "Ông Da-ca-ri-a..."), ("Arial", "\u2014 Alleluia"), ("Arial", "Chữ xướng"));
            var pr = ReadingImport.Parse(ReadingImport.ReadPptx(pp));
            check("nhập từ .pptx: đọc dòng ngày và dòng phần, gạch dài do PowerPoint tự đổi vẫn được nhận",
                pr.Items.Count == 2 && pr.Items[0].Date == "2026-12-24" && pr.Items[0].Part == "Tin Mừng" && pr.Items[0].Ref == "Lc 1,67-79" && pr.Items[0].Text == "Ông Da-ca-ri-a..." && pr.Items[1].Part == "Alleluia");
            check("nhập từ .pptx: gạch dài đầu dòng chữ thường (không phải tên phần) được giữ nguyên",
                ReadingImport.FixDashes("\u2014 Ông nói rằng").StartsWith("\u2014"));
            bool notPptx = false; try { File.WriteAllText(Path.Combine(root, "x.pptx"), "không phải zip"); ReadingImport.ReadPptx(Path.Combine(root, "x.pptx")); } catch (InvalidDataException) { notPptx = true; }
            check("nhập từ .pptx: file hỏng bị từ chối bằng câu tiếng Việt", notPptx);

            // --- nhập vào kho ---
            var st = new ReadingStore(Path.Combine(root, "orders"));
            var c1 = st.Import(r.Items, false);
            check("nhập vào kho: phần mới được thêm, đếm đúng", c1 == new ReadingImportCounts(4, 0, 0, 0) && st.For(new DateOnly(2026, 12, 20)).Count == 2 && st.DayCount == 3);
            var c2 = st.Import(r.Items, false);
            check("nhập lại y hệt: không đổi gì, đếm là giống hệt", c2 == new ReadingImportCounts(0, 0, 0, 4));
            st.Save(new DateOnly(2026, 12, 20), "Tin Mừng", "Lc 1,26-38", "Bản giáo xứ tự sửa.");
            var edited = new List<Reading>(r.Items) { new Reading("2026-12-20", "Bài đọc 1", "Is 1", "Mới thêm") };
            var c3 = st.Import(edited, false);
            check("nhập không ghi đè: phần đã nhập tay khác bản trong file được giữ nguyên, phần mới vẫn thêm", c3 == new ReadingImportCounts(1, 0, 1, 3) && st.Get(new DateOnly(2026, 12, 20), "Tin Mừng")!.Text == "Bản giáo xứ tự sửa.");
            var c4 = st.Import(edited, true);
            check("nhập có ghi đè: phần khác thì được thay bằng bản trong file", c4.Replaced == 1 && c4.Kept == 0 && st.Get(new DateOnly(2026, 12, 20), "Tin Mừng")!.Text == "Thiên thần Gáp-ri-en...");
            st.Save(new DateOnly(2026, 12, 23), "Tin Mừng", "Lc 1,57-66", "");
            var c5 = st.Import(new[] { new Reading("2026-12-23", "Tin Mừng", "", "Chữ đầy đủ") }, false);
            check("nhập: phần cũ mới có tham chiếu thì được điền chữ, giữ tham chiếu cũ, không cần ghi đè", c5.Replaced == 1 && st.Get(new DateOnly(2026, 12, 23), "Tin Mừng") is { } g && g.Ref == "Lc 1,57-66" && g.Text == "Chữ đầy đủ");
            check("nhập vào kho: mở lại từ file vẫn còn đủ", new ReadingStore(Path.Combine(root, "orders")).For(new DateOnly(2026, 12, 20)).Count == 3);
            bool badPart = false; try { st.Import(new[] { new Reading("2026-12-20", "Phần lạ", "x", "y") }, false); } catch (ArgumentException) { badPart = true; }
            check("nhập vào kho: tên phần lạ bị từ chối cả lần nhập, không ghi dở", badPart && new ReadingStore(Path.Combine(root, "orders")).For(new DateOnly(2026, 12, 20)).Count == 3);
        }
        finally { try { Directory.Delete(root, true); } catch { /* thư mục tạm */ } }
    }
}
