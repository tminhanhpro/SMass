using System.Text.Json;

namespace TrinhChieu.Services;

public sealed class AppSettings
{
    public string Lang { get; set; } = "vi";         // Phần 1 đa ngôn ngữ: vi | en
    public string Mode { get; set; } = "Toi";        // Toi | Sang | Windows
    public string Theme { get; set; } = "Tim";       // Auto | Tim | Hong | TrangVang | XanhLa | Do | XanhDuong | Den
    public string FontSize { get; set; } = "Vua";    // Vua | Lon | RatLon
    public string RefrainKey { get; set; } = "D";    // phím về điệp khúc (một chữ A-Z, không trùng phím khác)
    public string LastBackup { get; set; } = "";     // 3.9: giờ sao lưu gần nhất (UTC, định dạng "o"), rỗng = chưa sao lưu
    public string BackupTo { get; set; } = "";
    public double ThumbZoom { get; set; } = 1;       // 12.15b: cỡ hình thu nhỏ của dải trang (0,6 đến 2)
    public bool AutoCheckUpdate { get; set; } = true;   // 10.2: tự kiểm tra bản mới khi mở app (chỉ báo, không tải, không cài)
    public string LastUpdateCheck { get; set; } = "";   // 10.2: giờ kiểm gần nhất (UTC, "o")
    public string SkippedVersion { get; set; } = "";    // 10.2: thẻ bản người dùng chọn "Bỏ qua bản này" (ví dụ v0.3.60)
    public bool VideoPlayOnNext { get; set; } = true;     // 12.7d: slide video do app tạo phát khi bấm Tới (tắt nếu PowerPoint báo lỗi)
    public string DonateNote { get; set; } = "";         // 10.3: dòng chữ dưới mã QR đóng góp (tên chủ tài khoản, ngân hàng), tối đa 120 ký tự
    public List<string>? OutputOn { get; set; }   // màn hình được bật làm màn chiếu (khoá "x,y,WxH"); null = chưa chỉnh ở Cài đặt, app hỏi như trước
    public List<CustomDayEntry> CustomDays { get; set; } = new();   // 13.6e: lễ riêng của giáo xứ       // 3.9: ổ hoặc thư mục sao lưu đã chọn lần trước
}

/// <summary>13.6e: một lễ riêng của giáo xứ trong settings.json (tháng, ngày cố định, tên, bậc, màu áo lễ).</summary>
public sealed class CustomDayEntry
{
    public int Month { get; set; }
    public int Day { get; set; }
    public string Name { get; set; } = "";
    public string Rank { get; set; } = "Lễ kính";
    public string Color { get; set; } = "Trắng";
}

public static class SettingsStore
{
    static string FilePath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "TrinhChieu", "settings.json");

    public static AppSettings Load()
    {
        try { if (File.Exists(FilePath)) return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath)) ?? new AppSettings(); }
        catch (Exception ex) { Logger.Error("Không đọc được cài đặt, dùng mặc định", ex); }
        return new AppSettings();
    }

    public static void Save(AppSettings s)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(s, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch (Exception ex) { Logger.Error("Không lưu được cài đặt", ex); }
    }
}
