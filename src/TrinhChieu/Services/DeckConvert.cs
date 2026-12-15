namespace TrinhChieu.Services;

/// <summary>File .ppt/.pps cũ (nhị phân) và .ppsx không sửa chữ được. Chuyển một lần sang .pptx cùng tên cạnh file gốc (file gốc giữ nguyên);
/// đã có sẵn .pptx cùng tên thì dùng luôn. Cạnh file gốc không ghi được thì chuyển vào %AppData%\TrinhChieu\converted.
/// Dùng ở màn chiếu (xem trước, sửa) và ở hộp xem trước trong Thư viện.</summary>
public static class DeckConvert
{
    public static bool Needs(string path) =>
        !string.IsNullOrEmpty(path) && (DeckKind.IsLegacy(path) || path.EndsWith(".ppsx", StringComparison.OrdinalIgnoreCase));

    /// <summary>Trả về đường dẫn .pptx dùng được để sửa. Không chuyển được thì trả lại đường dẫn cũ (vẫn xem và chiếu được). say(thông báo, số giây) để báo người dùng.</summary>
    public static async Task<string> EnsurePptxAsync(string path, Action<string, int>? say = null)
    {
        if (!Needs(path) || !File.Exists(path)) return path;
        string name = Path.GetFileNameWithoutExtension(path);
        string beside = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(path)) ?? "", name + ".pptx");
        string fallbackDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "TrinhChieu", "converted",
            Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(Path.GetFullPath(path).ToLowerInvariant())))[..8]);
        string fallback = Path.Combine(fallbackDir, name + ".pptx");
        if (File.Exists(beside)) return beside;
        if (File.Exists(fallback)) return fallback;

        say?.Invoke(Loc.TF("File {0} cũ: đang chuyển sang .pptx để sửa được, vài giây...", Path.GetExtension(path).ToLowerInvariant()), 8);
        var r = await PowerPointService.Instance.ConvertToPptxAsync(path, beside);
        if (r.Ok && File.Exists(beside))
        {
            say?.Invoke(Loc.TF("Đã chuyển thành {0} (cạnh file cũ, file cũ giữ nguyên). Từ nay bài này sửa được", Path.GetFileName(beside)), 8);
            return beside;
        }
        try
        {
            Directory.CreateDirectory(fallbackDir);
            r = await PowerPointService.Instance.ConvertToPptxAsync(path, fallback);
            if (r.Ok && File.Exists(fallback))
            {
                say?.Invoke(Loc.T("Đã chuyển thành bản .pptx để sửa, lưu trong %AppData%\\TrinhChieu\\converted"), 8);
                return fallback;
            }
        }
        catch (Exception ex) { Logger.Error("Chuyển .ppt sang .pptx (thư mục dự phòng) lỗi: " + path, ex); }
        Logger.Error("Chuyển .ppt sang .pptx lỗi: " + path + " · " + r.Message);
        say?.Invoke(Loc.T("Chưa chuyển được sang .pptx nên bài này chỉ xem và chiếu được: ") + r.Message, 10);
        return path;
    }
}
