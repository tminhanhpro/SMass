namespace TrinhChieu.Services;

/// <summary>12.4c: phân loại file bài theo đuôi, để mọi chỗ đọc chữ, kiểm font, kiểm cỡ chữ đối xử giống nhau.
/// .pptx và .ppsx (trình chiếu mở thẳng) đều là gói Open XML đọc được bằng ZipArchive; .ppt và .pps là định dạng nhị phân cũ, chưa đọc được lời.</summary>
public static class DeckKind
{
    public static bool IsOpenXml(string? path) =>
        !string.IsNullOrEmpty(path) && (path.EndsWith(".pptx", StringComparison.OrdinalIgnoreCase)
            || path.EndsWith(".ppsx", StringComparison.OrdinalIgnoreCase));

    public static bool IsLegacy(string? path) =>
        !string.IsNullOrEmpty(path) && (path.EndsWith(".ppt", StringComparison.OrdinalIgnoreCase)
            || path.EndsWith(".pps", StringComparison.OrdinalIgnoreCase));
}
