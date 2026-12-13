namespace TrinhChieu.Services;

/// <param name="Index">Vị trí slide (từ 0) trong bản mới.</param>
/// <param name="Exact">true = tìm lại đúng slide cũ; false = slide cũ đã bị xoá nên lấy slide gần nhất còn lại.</param>
public sealed record SlideSpot(int Index, bool Exact);

/// <summary>Bước 2.6: sau khi sửa file, tìm lại slide đang xem. Dựa vào SlideID nên chèn, xoá, kéo slide khác không làm lạc.</summary>
public static class SlideLocator
{
    public static SlideSpot Find(int[] oldIds, int oldIndex, int[] newIds, int newCount)
    {
        int last = Math.Max(0, newCount - 1);
        int fallback = Math.Clamp(oldIndex, 0, last);

        // Không có mã slide (hiếm) thì đành giữ nguyên số thứ tự
        if (oldIds.Length == 0 || newIds.Length == 0 || oldIndex < 0 || oldIndex >= oldIds.Length)
            return new(fallback, true);

        int same = Array.IndexOf(newIds, oldIds[oldIndex]);
        if (same >= 0) return new(same, true);

        // Slide đã bị xoá: tìm slide còn lại gần nhất trong thứ tự cũ (cùng khoảng cách thì lấy slide đứng trước)
        for (int d = 1; d < oldIds.Length; d++)
        {
            int before = oldIndex - d;
            if (before >= 0)
            {
                int i = Array.IndexOf(newIds, oldIds[before]);
                if (i >= 0) return new(i, false);
            }
            int after = oldIndex + d;
            if (after < oldIds.Length)
            {
                int i = Array.IndexOf(newIds, oldIds[after]);
                if (i >= 0) return new(i, false);
            }
        }
        return new(fallback, false);
    }
}
