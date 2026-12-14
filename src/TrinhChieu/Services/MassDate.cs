using System.Globalization;

namespace TrinhChieu.Services;

/// <summary>12.10: ngày lễ của một thứ tự lễ, lưu dạng "yyyy-MM-dd".</summary>
public static class MassDate
{
    public static DateOnly? Parse(string? text) =>
        DateOnly.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d : null;

    public static string Store(DateOnly d) => d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    /// <summary>Tên lễ gợi ý: tên ngày phụng vụ kèm ngày.</summary>
    public static string OrderName(DateOnly d) => LiturgyCalendar.Describe(d).Label + " " + d.ToString("dd-MM-yyyy", CultureInfo.InvariantCulture);

    /// <summary>Các bài cần ghi "đã hát": chỉ khi ngày lễ đã tới (soạn trước cho tuần sau thì chưa ghi). Bài soạn chữ, ô tắt, ô trống không tính.</summary>
    public static (DateOnly Day, long[] Songs)? Sung(ServiceOrder o, DateOnly today) =>
        Parse(o.Date) is { } d && d <= today
            ? (d, o.Slots.Where(s => !s.Off && !s.Empty && s.SongId > 0).Select(s => s.SongId).Distinct().ToArray())
            : null;

    public static void SelfTest(Action<string, bool> check)
    {
        var d = new DateOnly(2026, 12, 20);
        check("ngày lễ: lưu, đọc lại và đặt tên lễ", Parse(Store(d)) == d && Parse("") == null && Parse("20/12") == null
            && OrderName(d) == "Chúa nhật IV Mùa Vọng 20-12-2026");
        var o = new ServiceOrder { Date = Store(d), Slots = new()
        {
            new OrderSlot { Title = "A", SongId = 1 }, new OrderSlot { Title = "B", SongId = 2, Off = true },
            new OrderSlot { Title = "Chữ", SongId = 0 }, new OrderSlot(),
        } };
        check("đã hát: chưa tới ngày thì chưa ghi; tới ngày chỉ ghi bài thư viện đang bật",
            Sung(o, d.AddDays(-1)) == null && Sung(o, d) is { } s && s.Day == d && s.Songs.SequenceEqual(new long[] { 1 }));
    }
}
