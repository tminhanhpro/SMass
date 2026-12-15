using System.Text;
using System.Text.RegularExpressions;

namespace TrinhChieu.Services;

/// <summary>Bước 3.8: dán lời bài hát, app tự chia thành các slide theo mẫu. Dòng trống là sang slide mới.
/// Đoạn bắt đầu bằng "ĐK", "Đ.K", "ĐK:" hoặc "Điệp khúc" là điệp khúc (giữ nguyên chữ ĐK trong slide để bước 2.10 tự nhận khi mở file).</summary>
public static class LyricSplitter
{
    /// <param name="Name">Tên mẫu hiện trên nút.</param>
    /// <param name="Part">Phần lễ gán cho bài khi lưu vào thư viện (một trong SampleData.Parts), rỗng nếu không gán.</param>
    /// <param name="TitleSlide">Đoạn đầu tiên là tựa bài, thành slide riêng.</param>
    /// <param name="RepeatRefrain">Chèn lại điệp khúc sau mỗi câu (như mẫu Đáp ca: ĐK, câu 1, ĐK, câu 2, ĐK).</param>
    /// <param name="MaxLines">Một slide tối đa bấy nhiêu dòng; đoạn dài hơn tự chia đều.</param>
    public sealed record Template(string Name, string Part, bool TitleSlide, bool RepeatRefrain, int MaxLines);

    public static readonly Template[] Templates =
    {
        new("Đáp ca", "Đáp ca", true, true, 4),
        new("Alleluia", "Alleluia", true, true, 4),
        new("Bài hát", "", true, false, 4),
        new("Kinh đọc", "Kinh đọc", false, false, 6),
        new("Thông báo", "Thông báo", false, false, 8),
    };

    public sealed record Slide(string Label, string Text, bool Refrain);

    public sealed record Result(List<Slide> Slides, string Title, List<string> Notes);

    static readonly Regex RefrainHead = new(@"^\s*(Đ\.?\s?K|Điệp\s+khúc)\b\s*[:.\-–]?", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    public static bool IsRefrainText(string text)
    {
        string first = text.Split('\n').FirstOrDefault(l => l.Trim().Length > 0) ?? "";
        return RefrainHead.IsMatch(first);
    }

    /// <summary>Đoạn văn: các dòng liên tiếp có chữ, ngăn cách bằng một hay nhiều dòng trống. Bỏ khoảng trắng thừa đầu cuối dòng, đổi mọi kiểu xuống dòng.</summary>
    public static List<string> Blocks(string? raw)
    {
        var res = new List<string>();
        if (string.IsNullOrWhiteSpace(raw)) return res;
        var cur = new List<string>();
        foreach (var line0 in raw.Replace("\r\n", "\n").Replace('\r', '\n').Replace('\u2028', '\n').Replace('\u2029', '\n').Split('\n'))
        {
            string line = string.Join(' ', line0.Replace('\t', ' ').Replace('\u00A0', ' ').Split(' ', StringSplitOptions.RemoveEmptyEntries));
            if (line.Length == 0)
            {
                if (cur.Count > 0) { res.Add(string.Join("\n", cur)); cur.Clear(); }
            }
            else cur.Add(line);
        }
        if (cur.Count > 0) res.Add(string.Join("\n", cur));
        return res;
    }

    /// <summary>Chia một đoạn dài thành các phần gần bằng nhau, mỗi phần không quá max dòng (ví dụ 9 dòng, max 4 -> 3+3+3).</summary>
    public static List<string> Chunk(string block, int max)
    {
        var lines = block.Split('\n');
        if (max < 1) max = 1;
        if (lines.Length <= max) return new List<string> { block };
        int parts = (lines.Length + max - 1) / max;
        int per = (lines.Length + parts - 1) / parts;
        var res = new List<string>();
        for (int i = 0; i < lines.Length; i += per)
            res.Add(string.Join("\n", lines.Skip(i).Take(per)));
        return res;
    }

    public static Result Split(string? raw, Template t, string? titleOverride = null)
    {
        var notes = new List<string>();
        var blocks = Blocks(raw);
        var slides = new List<Slide>();
        string title = (titleOverride ?? "").Trim();
        if (blocks.Count == 0) return new Result(slides, title, notes);

        int start = 0;
        if (t.TitleSlide)
        {
            string first = blocks[0];
            if (IsRefrainText(first))
                notes.Add(Loc.T("Đoạn đầu là điệp khúc nên chưa có tựa bài; app không tạo slide tựa. Muốn có tựa, thêm một đoạn tựa lên đầu."));
            else
            {
                slides.Add(new Slide("Tựa bài", first, false));
                if (title.Length == 0) title = first.Split('\n')[0].Trim();
                start = 1;
            }
        }

        var refrain = new List<string>();   // các phần của điệp khúc (một điệp khúc dài có thể thành nhiều slide)
        var body = new List<(string Text, bool Refrain, int Verse)>();
        int verse = 0;
        for (int i = start; i < blocks.Count; i++)
        {
            bool dk = IsRefrainText(blocks[i]);
            if (dk)
            {
                var parts = Chunk(blocks[i], t.MaxLines);
                if (refrain.Count == 0) refrain.AddRange(parts);
                else notes.Add(Loc.T("Có nhiều hơn một đoạn điệp khúc; đoạn đầu được dùng để chèn lại, các đoạn sau giữ nguyên chỗ."));
                foreach (var p in parts) body.Add((p, true, 0));
            }
            else
            {
                verse++;
                foreach (var p in Chunk(blocks[i], t.MaxLines)) body.Add((p, false, verse));
            }
        }

        bool repeat = t.RepeatRefrain && refrain.Count > 0;
        if (t.RepeatRefrain && refrain.Count == 0 && verse > 0)
            notes.Add(Loc.T("Không thấy đoạn điệp khúc (bắt đầu bằng ĐK hoặc Điệp khúc) nên không chèn lại điệp khúc sau mỗi câu."));

        int shownRefrain = 0;
        for (int i = 0; i < body.Count; i++)
        {
            var (text, dk, v) = body[i];
            if (dk)
            {
                // Điệp khúc đầu tiên đã có trong văn bản; chèn lại chỉ sau các câu (không tự thêm trùng liền nhau)
                slides.Add(new Slide("Điệp khúc", text, true));
                shownRefrain++;
                continue;
            }
            int sameVerse = body.Count(x => !x.Refrain && x.Verse == v);
            int idx = body.Take(i + 1).Count(x => !x.Refrain && x.Verse == v);
            string word = t.TitleSlide ? "Câu" : "Đoạn";
            string label = sameVerse > 1 ? $"{word} {v} · {idx}/{sameVerse}" : $"{word} {v}";
            slides.Add(new Slide(label, text, false));
            bool lastOfVerse = idx == sameVerse;
            bool nextIsRefrain = i + 1 < body.Count && body[i + 1].Refrain;
            if (repeat && lastOfVerse && !nextIsRefrain)
                foreach (var r in refrain) slides.Add(new Slide("Điệp khúc", r, true));
        }

        if (slides.Count > 200) notes.Add(Loc.TF("Có {0} slide, hơi nhiều: kiểm tra lại các dòng trống trong lời dán.", slides.Count));
        return new Result(slides, title, notes);
    }
}
