namespace TrinhChieu.Services;

/// <summary>Mọi dữ liệu người dùng nằm trong thư mục "Data" cạnh SMass.exe (bản cài lẫn bản chạy thẳng).
/// Chỉ khi thư mục đó không ghi được (đĩa khoá, Program Files) mới dùng %AppData%\TrinhChieu như cũ.</summary>
public static class AppPaths
{
    public static string AppDir { get; } = FindAppDir();

    static string OldData => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "TrinhChieu");

    public static string Data { get; } = Prepare(Path.Combine(AppDir, "Data"), OldData);

    static string FindAppDir()
    {
        string? exe = Environment.ProcessPath;
        // chạy bằng "dotnet SMass.dll" (lúc phát triển) thì lấy thư mục chứa dll
        if (exe == null || Path.GetFileNameWithoutExtension(exe).Equals("dotnet", StringComparison.OrdinalIgnoreCase))
            return AppContext.BaseDirectory;
        return Path.GetDirectoryName(exe) ?? AppContext.BaseDirectory;
    }

    /// <summary>Lần mở đầu: chép (không xoá) dữ liệu bản cũ sang chỗ mới. Chép dở hoặc lỗi thì lần này vẫn dùng chỗ cũ.</summary>
    internal static string Prepare(string data, string old)
    {
        try
        {
            Directory.CreateDirectory(data);
            string probe = Path.Combine(data, ".thu-ghi");
            File.WriteAllText(probe, "");
            File.Delete(probe);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return old; }

        string done = Path.Combine(data, ".da-chuyen");
        if (File.Exists(done)) return data;
        try
        {
            if (Directory.Exists(old))
                foreach (string from in Directory.EnumerateFiles(old, "*", SearchOption.AllDirectories))
                {
                    string to = Path.Combine(data, Path.GetRelativePath(old, from));
                    if (File.Exists(to)) continue;
                    Directory.CreateDirectory(Path.GetDirectoryName(to)!);
                    File.Copy(from, to + ".tmp", true);
                    File.Move(to + ".tmp", to);
                }
            File.WriteAllText(done, "");
            return data;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return old; }
    }
}
