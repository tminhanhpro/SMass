using System.Text.Json;

namespace TrinhChieu.Services;

public sealed class AppSettings
{
    public string Mode { get; set; } = "Toi";        // Toi | Sang | Windows
    public string Theme { get; set; } = "Tim";       // Auto | Tim | Hong | TrangVang | XanhLa | Do | XanhDuong | Den
    public string FontSize { get; set; } = "Vua";    // Vua | Lon | RatLon
    public string RefrainKey { get; set; } = "D";    // phím về điệp khúc (một chữ A-Z, không trùng phím khác)
    public string LastBackup { get; set; } = "";     // 3.9: giờ sao lưu gần nhất (UTC, định dạng "o"), rỗng = chưa sao lưu
    public string BackupTo { get; set; } = "";       // 3.9: ổ hoặc thư mục sao lưu đã chọn lần trước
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
