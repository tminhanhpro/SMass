using Avalonia.Input;

namespace TrinhChieu.Services;

/// <summary>Bước 2.10b: phím về điệp khúc đổi được, và không cho trùng phím đã có trong bảng phím của app hoặc phím chiếu của PowerPoint.</summary>
public static class RefrainKeys
{
    // Phím đã dùng: bảng phím khi GO (kế hoạch 2.7) và các phím slideshow riêng của PowerPoint.
    static readonly Dictionary<Key, string> Reserved = new()
    {
        [Key.N] = "Tới (PowerPoint: N)",
        [Key.P] = "Lui (PowerPoint: P)",
        [Key.B] = "Màn đen (PowerPoint: B)",
        [Key.W] = "Màn trắng (PowerPoint: W)",
        [Key.E] = "Xóa nét vẽ (PowerPoint: E)",
        [Key.A] = "Hiện/ẩn mũi tên (PowerPoint: A)",
        [Key.S] = "Dừng/chạy lại tự động (PowerPoint: S)",
        [Key.H] = "Tới slide ẩn kế tiếp (PowerPoint: H)",
        [Key.T] = "Đặt thời gian chuyển slide (PowerPoint: T)",
        [Key.O] = "Dùng thời gian gốc (PowerPoint: O)",
        [Key.M] = "Dùng chuột để chuyển slide (PowerPoint: M)",
    };

    /// <summary>Phím chữ cho phép chọn: toàn bộ chữ A–Z trừ các phím đã dùng ở trên.</summary>
    public static IReadOnlyList<Key> Choices { get; } =
        Enumerable.Range((int)Key.A, 26).Select(i => (Key)i).Where(k => !Reserved.ContainsKey(k)).ToList();

    public static event Action? Changed;

    /// <summary>Phím về điệp khúc đang dùng. Giá trị hỏng hoặc bị trùng (sửa tay file settings.json) thì về D.</summary>
    public static Key Refrain
    {
        get
        {
            if (Enum.TryParse<Key>(ThemeService.Settings.RefrainKey, out var k) && Choices.Contains(k)) return k;
            return Key.D;
        }
    }

    /// <summary>Trả về lý do nếu phím không dùng được (đã có tác dụng khác), null nếu dùng được.</summary>
    public static string? Conflict(Key k)
    {
        if (Reserved.TryGetValue(k, out var why)) return Loc.T(why);
        if (!Choices.Contains(k)) return Loc.T("Chỉ dùng được phím chữ A–Z");
        return null;
    }

    public static bool SetRefrain(Key k)
    {
        if (Conflict(k) != null) return false;
        ThemeService.Settings.RefrainKey = k.ToString();
        SettingsStore.Save(ThemeService.Settings);
        Changed?.Invoke();
        return true;
    }
}
