namespace TrinhChieu.Services;

/// <summary>Bước 3.2: gom các file .ppt, .pptx từ danh sách file và thư mục người dùng chọn hoặc kéo thả.
/// Đi vào mọi thư mục con; bỏ file ẩn, file hệ thống, file tạm của PowerPoint (tên bắt đầu bằng "~$"); mỗi đường dẫn chỉ lấy một lần.</summary>
public static class ImportScanner
{
    public sealed record Result(List<string> Files, int SkippedOther, int Missing);

    public static bool IsDeckFile(string path)
    {
        string name = Path.GetFileName(path);
        if (name.StartsWith("~$", StringComparison.Ordinal)) return false;
        string ext = Path.GetExtension(name);
        return ext.Equals(".pptx", StringComparison.OrdinalIgnoreCase) || ext.Equals(".ppt", StringComparison.OrdinalIgnoreCase)
            || ext.Equals(".pps", StringComparison.OrdinalIgnoreCase) || ext.Equals(".ppsx", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>SkippedOther: số file được chọn thẳng mà không phải .ppt/.pptx. Missing: đường dẫn không còn tồn tại.</summary>
    public static Result Collect(IEnumerable<string> inputs)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var files = new List<string>();
        int other = 0, missing = 0;
        var opt = new EnumerationOptions
        {
            RecurseSubdirectories = true,
            IgnoreInaccessible = true,
            AttributesToSkip = FileAttributes.Hidden | FileAttributes.System,
        };
        foreach (var raw in inputs)
        {
            if (string.IsNullOrWhiteSpace(raw)) continue;
            try
            {
                string path = Path.GetFullPath(raw);
                if (Directory.Exists(path))
                {
                    foreach (var f in Directory.EnumerateFiles(path, "*", opt))
                        if (IsDeckFile(f) && seen.Add(f)) files.Add(f);
                }
                else if (File.Exists(path))
                {
                    if (IsDeckFile(path)) { if (seen.Add(path)) files.Add(path); }
                    else other++;
                }
                else missing++;
            }
            catch (Exception ex)
            {
                Logger.Error("Không đọc được đường dẫn khi nhập: " + raw, ex);
                missing++;
            }
        }
        files.Sort(StringComparer.OrdinalIgnoreCase);
        return new Result(files, other, missing);
    }
}
