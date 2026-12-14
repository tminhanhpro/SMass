using System.Text.Json;

namespace TrinhChieu.Services;

/// <summary>12.6: chữ gõ thẳng vào một phần lễ, không lưu vào thư viện. Mỗi lần soạn ghi một file .pptx MỚI trong orders\chu
/// (nên lễ đã lưu trước đó không bị đổi theo), kèm file .nguon giữ chữ gốc để soạn lại. Cả thư mục nằm trong gói sao lưu.</summary>
public static class TextSlides
{
    public sealed record Source(string Template, string Title, string Text);

    /// <summary>12.9: trang mở đầu lễ, chữ to, mỗi đoạn một slide, không tự cắt dòng.</summary>
    public const string Screen = "Màn hình chính";

    public static IReadOnlyList<string> TemplateNames => LyricSplitter.Templates.Select(t => t.Name).Append(Screen).ToList();

    /// <summary>Mẫu chia slide hợp với phần lễ.</summary>
    public static string TemplateFor(string part) =>
        part == Screen || LyricSplitter.Templates.Any(t => t.Name == part) ? part
        : OrderStore.KindOf(part) == OrderStore.KindText ? "Kinh đọc"   // 12.1b: Kinh trước lễ, Tin kính... chia như Kinh đọc (6 dòng một slide)
        : "Bài hát";

    public static List<LyricSplitter.Slide> Split(string text, string template, string title)
    {
        if (template == Screen)
            return LyricSplitter.Blocks(text).Select(b => new LyricSplitter.Slide("Tựa bài", b, false)).ToList();
        var t = LyricSplitter.Templates.FirstOrDefault(x => x.Name == template) ?? LyricSplitter.Templates.First(x => x.Name == "Bài hát");
        return LyricSplitter.Split(text, t, title).Slides;
    }

    /// <summary>Tên hiện ở ô lễ: tên người dùng gõ, không có thì dòng chữ đầu tiên (cắt ở 60 ký tự).</summary>
    public static string NameOf(Source s)
    {
        string n = s.Title.Trim();
        if (n.Length == 0) n = s.Text.Split('\n').Select(l => l.Trim()).FirstOrDefault(l => l.Length > 0) ?? "Chữ soạn";
        return n.Length > 60 ? n[..60].TrimEnd() + "…" : n;
    }

    public static string Create(string dir, Source source, IReadOnlyList<LyricSplitter.Slide> slides)
    {
        Directory.CreateDirectory(dir);
        string path = Path.Combine(dir, $"chu-{DateTime.Now:yyyyMMdd-HHmmss}-{Guid.NewGuid().ToString("N")[..6]}.pptx");
        PptxWriter.Write(path, slides);
        File.WriteAllText(path + ".nguon", JsonSerializer.Serialize(source));
        return path;
    }

    /// <summary>Chữ gốc của một file do app soạn; null nếu không phải file soạn chữ.</summary>
    public static Source? Read(string pptx)
    {
        try { return File.Exists(pptx + ".nguon") ? JsonSerializer.Deserialize<Source>(File.ReadAllText(pptx + ".nguon")) : null; }
        catch (Exception ex) { Logger.Error("Không đọc được chữ gốc của " + pptx, ex); return null; }
    }

    /// <summary>File .pptx đã bị sửa sau lúc soạn (PowerPoint, sửa trên xem trước): soạn lại sẽ không có các sửa đó.</summary>
    public static bool EditedSince(string pptx) =>
        File.Exists(pptx) && File.Exists(pptx + ".nguon")
        && File.GetLastWriteTimeUtc(pptx) > File.GetLastWriteTimeUtc(pptx + ".nguon").AddSeconds(5);
}
