using System.Text.Json;
using System.Text.RegularExpressions;

namespace TrinhChieu.Services;

/// <summary>12.12: giao diện chiếu cho slide app tự ghi (lời dán, kinh, màn hình chính, soạn chữ).
/// Màu ghi dạng RRGGBB. Lưu ở orders\giao-dien\slide.style (nằm trong gói sao lưu).</summary>
public sealed record SlideStyle(string Background = "0B1020", string Text = "FFFFFF", string Refrain = "FFE08A",
    string Font = "Arial", bool Bold = false, bool Justify = false, bool Fade = false,
    bool FixedSize = false, int FixedPt = 40, int MinPt = 24, int LineSpacing = 100, string Margin = "Vừa",
    bool Italic = false, string BgImage = "")
{
    public const long MaxImageBytes = 12L * 1024 * 1024;

    /// <summary>12.12d: đường dẫn ảnh nền hợp lệ (png, jpg, jpeg; còn trên đĩa; tối đa 12 MB), không thì null và slide dùng màu nền.</summary>
    public string? BackgroundImagePath()
    {
        try
        {
            if (string.IsNullOrWhiteSpace(BgImage)) return null;
            string ext = Path.GetExtension(BgImage).ToLowerInvariant();
            if (ext is not (".png" or ".jpg" or ".jpeg")) return null;
            var fi = new FileInfo(BgImage);
            return fi.Exists && fi.Length > 0 && fi.Length <= MaxImageBytes ? fi.FullName : null;
        }
        catch { return null; }
    }

    /// <summary>12.12c: độ rộng lề của khung chữ.</summary>
    public static readonly string[] Margins = { "Mỏng", "Vừa", "Rộng" };

    /// <summary>12.12c: khung chữ (đơn vị EMU: trái, trên, rộng, cao) theo lề. "Vừa" giống bản trước nên slide cũ không đổi.</summary>
    public (int X, int Y, int W, int H) Box() => Margin switch
    {
        "Mỏng" => (304800, 228600, 11582400, 6400800),
        "Rộng" => (1219200, 914400, 9753600, 5029200),
        _ => (609600, 457200, 10972800, 5943600),
    };

    public static readonly (string Name, string Background, string Text, string Refrain)[] Presets =
    {
        ("Đêm (mặc định)", "0B1020", "FFFFFF", "FFE08A"),
        ("Đen", "000000", "FFFFFF", "FFD400"),
        ("Giấy trắng", "FFFFFF", "111111", "A3001B"),
        ("Giấy kem", "F6EFD9", "2A2118", "8C2F00"),
        ("Tím Mùa Vọng", "2E1A47", "FFFFFF", "FFD98A"),
        ("Xanh lá", "0F2E1F", "FFFFFF", "D9F99D"),
    };

    public static readonly string[] Fonts = { "Arial", "Times New Roman", "Tahoma", "Calibri", "Be Vietnam Pro" };

    static string FilePath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "TrinhChieu", "orders", "giao-dien", "slide.style");

    /// <summary>Nhận "#aabbcc" hoặc "AABBCC"; sai thì null.</summary>
    public static string? Color(string? s)
    {
        s = (s ?? "").Trim().TrimStart('#');
        return Regex.IsMatch(s, "^[0-9a-fA-F]{6}$") ? s.ToUpperInvariant() : null;
    }

    /// <summary>Giá trị hỏng (sửa tay file) thì về mặc định.</summary>
    public SlideStyle Clean()
    {
        var d = new SlideStyle();
        return this with
        {
            Background = Color(Background) ?? d.Background,
            Text = Color(Text) ?? d.Text,
            Refrain = Color(Refrain) ?? d.Refrain,
            Font = string.IsNullOrWhiteSpace(Font) ? d.Font : Font.Trim(),
            FixedPt = Math.Clamp(FixedPt, 24, 120),
            MinPt = Math.Clamp(MinPt, 20, 60),
            LineSpacing = Math.Clamp(LineSpacing, 80, 200),
            Margin = Margins.Contains(Margin) ? Margin : d.Margin,
            BgImage = (BgImage ?? "").Trim(),
        };
    }

    public static SlideStyle Load(string? file = null)
    {
        file ??= FilePath;
        try { if (File.Exists(file)) return (JsonSerializer.Deserialize<SlideStyle>(File.ReadAllText(file)) ?? new()).Clean(); }
        catch (Exception ex) { Logger.Error("Không đọc được giao diện chiếu, dùng mặc định", ex); }
        return new();
    }

    public static void SelfTest(Action<string, bool> check)
    {
        var d = new SlideStyle();
        var bad = (d with { FixedPt = 500, MinPt = 1, LineSpacing = 5, Margin = "Lạ" }).Clean();
        check("giao diện chiếu: giá trị hỏng (cỡ, giãn dòng, lề) được kẹp về khoảng cho phép",
            bad.FixedPt == 120 && bad.MinPt == 20 && bad.LineSpacing == 80 && bad.Margin == "Vừa" && d.Clean() == d);
        string text = "Lạy Chúa, xin thương xót chúng con\nXin nhận lời chúng con cầu nguyện";
        int auto = PptxWriter.FontSize(text, false, d), fixedPt = PptxWriter.FontSize(text, false, d with { FixedSize = true, FixedPt = 44 });
        check("cỡ chữ: mặc định giống bản cũ, cố định thì đúng số đã chọn", auto == PptxWriter.FontSize(text, false) && fixedPt == 44);
        string longText = string.Join("\n", Enumerable.Repeat("Đây là một dòng lời khá dài để thử xem chữ có phải thu nhỏ lại hay không", 6));
        int normal = PptxWriter.FontSize(longText, false, d), wide = PptxWriter.FontSize(longText, false, d with { Margin = "Rộng" }),
            thin = PptxWriter.FontSize(longText, false, d with { Margin = "Mỏng" }), loose = PptxWriter.FontSize(longText, false, d with { LineSpacing = 160 });
        check("cỡ chữ tự vừa: lề rộng hoặc giãn dòng thì chữ nhỏ đi, lề mỏng thì chữ không nhỏ hơn", wide <= normal && loose <= normal && thin >= normal && (wide < normal || loose < normal));
        check("cỡ chữ tự vừa không nhỏ hơn cỡ tối thiểu đã chọn", PptxWriter.FontSize(longText, false, d with { MinPt = 40 }) >= 40);
        // 12.12d: chữ nghiêng và ảnh nền
        string dir = Path.Combine(Path.GetTempPath(), "SMass", "styletest-" + Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(dir);
            string png = Path.Combine(dir, "nen.png"), big = Path.Combine(dir, "to.png"), txt = Path.Combine(dir, "nen.txt");
            File.WriteAllBytes(png, Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNkYPhfDwAChwGA60e6kgAAAABJRU5ErkJggg=="));
            File.WriteAllBytes(txt, new byte[] { 1, 2, 3 });
            using (var fs = new FileStream(big, FileMode.Create)) fs.SetLength(MaxImageBytes + 1);
            check("ảnh nền: nhận png còn trên đĩa; từ chối file không phải ảnh, quá 12 MB, không còn, để trống",
                (d with { BgImage = png }).BackgroundImagePath() != null && (d with { BgImage = txt }).BackgroundImagePath() == null
                && (d with { BgImage = big }).BackgroundImagePath() == null && (d with { BgImage = Path.Combine(dir, "khong-co.png") }).BackgroundImagePath() == null
                && d.BackgroundImagePath() == null);
            var slides = new List<LyricSplitter.Slide> { new("Câu 1", "Dòng một\nDòng hai", false), new("ĐK", "ĐK. Alleluia", true) };
            string withImg = Path.Combine(dir, "a.pptx"), plain = Path.Combine(dir, "b.pptx"), ital = Path.Combine(dir, "c.pptx");
            PptxWriter.Write(withImg, slides, true, d with { BgImage = png });
            PptxWriter.Write(plain, slides, true, d with { BgImage = Path.Combine(dir, "khong-co.png") });
            PptxWriter.Write(ital, slides, true, d with { Italic = true });
            string Read(string f, string entry)
            {
                using var z = System.IO.Compression.ZipFile.OpenRead(f);
                var e = z.GetEntry(entry); if (e == null) return "";
                using var r = new StreamReader(e.Open()); return r.ReadToEnd();
            }
            bool HasEntry(string f, string entry) { using var z = System.IO.Compression.ZipFile.OpenRead(f); return z.GetEntry(entry) != null; }
            check("ảnh nền: ghi ảnh vào gói, nền lấy từ bản mẫu, slide không tự đặt nền riêng; ảnh mất thì dùng màu nền như cũ",
                HasEntry(withImg, "ppt/media/bg.png") && Read(withImg, "ppt/slideMasters/slideMaster1.xml").Contains("blipFill")
                && !Read(withImg, "ppt/slides/slide1.xml").Contains("<p:bg>") && Read(withImg, "[Content_Types].xml").Contains("image/png")
                && !HasEntry(plain, "ppt/media/bg.png") && Read(plain, "ppt/slides/slide1.xml").Contains("<p:bg>"));
            check("chữ nghiêng: có i=\"1\" khi bật, không có khi tắt", Read(ital, "ppt/slides/slide1.xml").Contains("i=\"1\"") && !Read(plain, "ppt/slides/slide1.xml").Contains("i=\"1\""));
        }
        finally { try { Directory.Delete(dir, true); } catch { /* thư mục tạm */ } }
    }

    public void Save(string? file = null)
    {
        file ??= FilePath;
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, JsonSerializer.Serialize(Clean()));
    }
}
