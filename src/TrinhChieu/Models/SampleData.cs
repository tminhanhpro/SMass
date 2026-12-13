namespace TrinhChieu.Models;

public sealed record SlideItem(string Label, string Text, string? Image = null);
public sealed record SongCard(string Title, string FirstLine, string Part, string LastSung);

/// <summary>Dữ liệu mẫu cho Giai đoạn 1 (chưa có cơ sở dữ liệu thật).</summary>
public static class SampleData
{
    public static readonly string[] Order = { "Nhập lễ", "Bộ lễ", "Đáp ca", "Alleluia", "Dâng lễ", "Hiệp lễ", "Kết lễ" };
    public static readonly string[] Seasons = { "Mùa Vọng", "Giáng Sinh", "Mùa Chay", "Phục Sinh", "Thường Niên" };
    public static readonly string[] Parts =
    {
        "Nhập lễ", "Bộ lễ", "Đáp ca", "Alleluia", "Dâng lễ", "Hiệp lễ", "Kết lễ", "Khác",
        "Lễ cưới", "An táng", "Chầu Thánh Thể", "Kinh đọc", "Thông báo"
    };

    public static SlideItem[] Slides(string item)
    {
        if (item == "Đáp ca")
            return new[]
            {
                new SlideItem("Tựa bài", "[Tựa bài đáp ca]"),
                new SlideItem("Điệp khúc", "[Lời điệp khúc]"),
                new SlideItem("Câu 1", "[Lời câu 1 của bài đáp ca]"),
                new SlideItem("Điệp khúc", "[Lời điệp khúc]"),
                new SlideItem("Câu 2", "[Lời câu 2 của bài đáp ca]"),
                new SlideItem("Điệp khúc", "[Lời điệp khúc]"),
            };
        return new[]
        {
            new SlideItem("Tựa bài", $"[Tựa bài {item.ToLowerInvariant()}]"),
            new SlideItem("Câu 1", $"[Lời câu 1 của bài {item.ToLowerInvariant()}]"),
            new SlideItem("Câu 2", $"[Lời câu 2 của bài {item.ToLowerInvariant()}]"),
        };
    }

    public static SongCard[] Cards(string part) =>
        Enumerable.Range(1, 6).Select(i => new SongCard($"[Tên bài {i}]", "[Câu đầu]", part, "[ngày]")).ToArray();
}
