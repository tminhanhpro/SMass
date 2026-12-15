using System.Security.Cryptography;
using System.Text;

namespace TrinhChieu.Services;

/// <summary>Sao lưu file bài trước khi sửa. Mỗi file giữ tối đa 3 bản gần nhất (kế hoạch mục 2.4).</summary>
public static class BackupService
{
    public const int Keep = 3;

    static string Root => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "TrinhChieu", "backups");

    /// <summary>Thư mục sao lưu riêng của một file (theo tên + mã rút gọn của đường dẫn đầy đủ).</summary>
    public static string FolderFor(string path)
    {
        string full = Path.GetFullPath(path);
        string hash = Convert.ToHexString(SHA1.HashData(Encoding.UTF8.GetBytes(full.ToLowerInvariant())))[..8];
        string name = Path.GetFileNameWithoutExtension(full);
        foreach (char c in Path.GetInvalidFileNameChars()) name = name.Replace(c, '_');
        return Path.Combine(Root, $"{name}-{hash}");
    }

    /// <summary>Các bản sao lưu của file, mới nhất đứng đầu.</summary>
    public static IReadOnlyList<string> List(string path)
    {
        string dir = FolderFor(path);
        if (!Directory.Exists(dir)) return Array.Empty<string>();
        return Directory.GetFiles(dir).OrderByDescending(f => Path.GetFileName(f), StringComparer.Ordinal).ToList();
    }

    /// <summary>Khôi phục một bản sao lưu đè lên file gốc. Bản hiện tại được sao lưu trước nên khôi phục nhầm vẫn quay lại được.</summary>
    public static void Restore(string path, string backupFile)
    {
        // Chép bản được chọn ra chỗ tạm trước, vì việc sao lưu bản hiện tại có thể xoá bớt bản cũ nhất (có thể chính là bản đang chọn)
        string tmp = Path.Combine(Path.GetTempPath(), "SMass-restore-" + Guid.NewGuid().ToString("N") + Path.GetExtension(path));
        File.Copy(backupFile, tmp, true);
        try
        {
            Backup(path);
            File.Copy(tmp, path, true);              // đang mở trong PowerPoint thì dòng này ném IOException
            File.SetLastWriteTime(path, DateTime.Now);
            Logger.Info($"Đã khôi phục {path} từ {backupFile}");
        }
        finally { try { File.Delete(tmp); } catch { } }
    }

    /// <summary>Mô tả ngắn một bản sao lưu để hiện trong danh sách: ngày giờ và dung lượng.</summary>
    public static string Describe(string backupFile)
    {
        string name = Path.GetFileName(backupFile);
        long kb = new FileInfo(backupFile).Length / 1024;
        if (name.Length > 15 && DateTime.TryParseExact(name[..15], "yyyyMMdd-HHmmss",
                System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var dt))
            return $"{dt:dd/MM/yyyy HH:mm:ss} · {kb} KB";
        return $"{name} · {kb} KB";
    }

    /// <summary>Chép file ra chỗ khác mà không cần PowerPoint nhả file (FileShare.ReadWrite|Delete). Dùng để đọc bản mới nhất khi file đang mở trong PowerPoint.</summary>
    public static void CopyShared(string src, string dest)
    {
        using var input = new FileStream(src, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var output = new FileStream(dest, FileMode.Create, FileAccess.Write);
        input.CopyTo(output);
    }

    /// <summary>Chép file gốc vào thư mục sao lưu. Trả về đường dẫn bản sao lưu (hoặc bản mới nhất nếu file không đổi). Lỗi thì ném ngoại lệ.</summary>
    public static string Backup(string path)
    {
        var src = new FileInfo(path);
        if (!src.Exists) throw new FileNotFoundException(Loc.T("Không thấy file để sao lưu"), path);

        var newest = List(path).FirstOrDefault();
        if (newest != null)
        {
            var n = new FileInfo(newest);
            if (n.Length == src.Length && Math.Abs((n.LastWriteTimeUtc - src.LastWriteTimeUtc).TotalSeconds) < 2)
                return newest;   // file chưa đổi từ lần sao lưu trước, không cần chép thêm
        }

        string dir = FolderFor(path);
        Directory.CreateDirectory(dir);
        string dest = Path.Combine(dir, $"{DateTime.Now:yyyyMMdd-HHmmss}-{src.Name}");
        // FileShare.ReadWrite|Delete: vẫn chép được khi PowerPoint đang mở file
        using (var input = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
        using (var output = new FileStream(dest, FileMode.CreateNew, FileAccess.Write))
            input.CopyTo(output);
        File.SetLastWriteTimeUtc(dest, src.LastWriteTimeUtc);

        foreach (var old in List(path).Skip(Keep))
        {
            try { File.Delete(old); } catch (Exception ex) { Logger.Error("Không xoá được bản sao lưu cũ " + old, ex); }
        }
        Logger.Info($"Đã sao lưu {path} -> {dest}");
        return dest;
    }
}
