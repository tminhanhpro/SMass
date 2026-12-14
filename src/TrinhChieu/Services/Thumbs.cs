using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace TrinhChieu.Services;

/// <summary>Ảnh xem trước của file bài hát, lưu đệm để lần sau mở ngay.</summary>
public static class Thumbs
{
    static readonly SemaphoreSlim Gate = new(1, 1);   // PowerPoint chỉ xử lý từng file

    static string Dir(string path) => Path.Combine(Path.GetTempPath(), "SMass-thumbs",
        $"{Convert.ToHexString(System.Security.Cryptography.SHA1.HashData(System.Text.Encoding.UTF8.GetBytes(path)))}-{File.GetLastWriteTimeUtc(path).Ticks}");

    static string[] Cached(string dir) => Directory.Exists(dir)
        ? Directory.GetFiles(dir, "*.png").OrderBy(x => x, StringComparer.Ordinal).ToArray() : Array.Empty<string>();

    /// <summary>Ảnh mọi trang (cần PowerPoint). Đọc được cả .ppt, .pps cũ.</summary>
    public static async Task<string[]> SlidesAsync(string path)
    {
        if (!File.Exists(path)) return Array.Empty<string>();
        var dir = Dir(path);
        await Gate.WaitAsync();
        try
        {
            var done = Path.Combine(dir, "ok");
            if (File.Exists(done)) return Cached(dir);
            Directory.CreateDirectory(dir);
            var r = await PowerPointService.Instance.ExportSlidesAsync(path, dir, 640);
            if (!r.Ok) return Array.Empty<string>();
            File.WriteAllText(done, "");
            return r.Images;
        }
        finally { Gate.Release(); }
    }

    /// <summary>Ảnh trang đầu: lấy ảnh có sẵn trong .pptx, không có thì nhờ PowerPoint.</summary>
    public static async Task<string?> FirstAsync(string path)
    {
        try
        {
            if (!File.Exists(path)) return null;
            if (DeckKind.IsOpenXml(path))
            {
                var file = Dir(path) + ".jpg";
                if (File.Exists(file)) return file;
                using var zip = ZipFile.OpenRead(path);
                var e = zip.GetEntry("docProps/thumbnail.jpeg");
                if (e != null) { Directory.CreateDirectory(Path.GetDirectoryName(file)!); e.ExtractToFile(file, true); return file; }
            }
            return (await SlidesAsync(path)).FirstOrDefault();
        }
        catch (Exception ex) { Logger.Error("Tạo ảnh thu nhỏ lỗi: " + path, ex); return null; }
    }
}
