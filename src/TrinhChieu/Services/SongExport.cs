using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace TrinhChieu.Services;

/// <summary>12.4: chép mỗi bài một file, mỗi phần lễ một thư mục con. Không đè file đã có.</summary>
public static class SongExport
{
    public sealed record Result(int Copied, int Missing, int Failed);

    public static string Safe(string name)
    {
        // danh sách ký tự cấm của Windows, dùng chung mọi hệ điều hành
        var s = new string(name.Select(c => c < 32 || "<>:\"/\\|?*".Contains(c) ? '-' : c).ToArray()).Trim(' ', '.');
        if (s.Length > 100) s = s[..100].TrimEnd(' ', '.');
        return s.Length == 0 ? "Không tên" : s;
    }

    public static Result Run(IEnumerable<(string Title, string Folder, string Source)> songs, string target)
    {
        int copied = 0, missing = 0, failed = 0;
        foreach (var (title, folder, source) in songs)
        {
            if (!File.Exists(source)) { missing++; continue; }
            try
            {
                var dir = Path.Combine(target, Safe(folder));
                Directory.CreateDirectory(dir);
                var ext = Path.GetExtension(source);
                var path = Path.Combine(dir, Safe(title) + ext);
                for (int n = 2; File.Exists(path); n++) path = Path.Combine(dir, $"{Safe(title)} ({n}){ext}");
                File.Copy(source, path);
                copied++;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { failed++; }
        }
        return new Result(copied, missing, failed);
    }
}
